using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public sealed class DependencyService(IGraphRepository repository) {
 public Task<GraphView> Expand(Guid root,string mode="both",int depth=3,int limit=150,int page=1,CancellationToken ct=default) {
  if(depth is <1 or >8 || limit is <10 or >500 || page is <1 or >20 || mode is not ("both" or "causes" or "consequences")) throw new ValidationException("Limites de expansÃ£o invÃ¡lidos (profundidade 1â€“8, nÃ³s 10â€“500).");
  return repository.Read(tx=>Expand(tx,[root],mode,depth,limit,page),ct);
 }
 public static async Task<GraphView> Expand(IGraphTransaction tx,IReadOnlyCollection<Guid> roots,string mode,int depth,int limit,int page=1,HashSet<string>? allowed=null) {
  var nodes=(await tx.GetMany(roots)).ToDictionary(n=>n.Id);
  if(nodes.Count==0) throw new KeyNotFoundException("Elemento nÃ£o encontrado.");
  var links=new Dictionary<Guid,GraphLink>();var frontier=nodes.Keys.ToList();var truncated=false;
  for(var level=0;level<depth && frontier.Count>0;level++) {
   var maximumLinks=Math.Min(5000,limit*10);
   var incoming=await tx.Links(frontier,"both",maximumLinks);
   if(incoming.Count==maximumLinks) truncated=true;
   if(allowed is not null) incoming=incoming.Where(l=>allowed.Contains(l.Type)).ToList();
   if(mode!="both") incoming=incoming.Where(l=>l.Type!="RESET_BY" && (mode=="causes"?frontier.Contains(LogicalTarget(l)):frontier.Contains(LogicalSource(l)))).ToList();
   // Page selects a stable first expansion. Subsequent levels expand only admitted nodes.
   if(level==0 && page>1) incoming=incoming.OrderBy(l=>l.Id).Skip((page-1)*limit).Take(limit).ToList();
   var candidates=incoming.SelectMany(l=>new[]{l.SourceId,l.TargetId}).Distinct().Where(id=>!nodes.ContainsKey(id)).ToList();
   var room=limit-nodes.Count;
   if(candidates.Count>room) { candidates=candidates.Take(Math.Max(room,0)).ToList();truncated=true; }
   var next=await tx.GetMany(candidates);
   foreach(var node in next) nodes[node.Id]=node;
   foreach(var link in incoming.Where(l=>nodes.ContainsKey(l.SourceId)&&nodes.ContainsKey(l.TargetId))) links[link.Id]=link;
   frontier=next.Select(n=>n.Id).ToList();
   if(truncated) break;
  }
  if(!truncated && frontier.Count>0) {
   var boundary=await tx.Links(frontier,"both",Math.Min(5000,limit*10));
   if(allowed is not null)boundary=boundary.Where(l=>allowed.Contains(l.Type)).ToList();
   if(mode!="both")boundary=boundary.Where(l=>l.Type!="RESET_BY"&&(mode=="causes"?frontier.Contains(LogicalTarget(l)):frontier.Contains(LogicalSource(l)))).ToList();
   truncated=boundary.Any(l=>!nodes.ContainsKey(l.SourceId)||!nodes.ContainsKey(l.TargetId));
  }
  return new(nodes.Values.ToList(),links.Values.ToList(),truncated,depth);
 }
 public Task<MatrixView> Matrix(MatrixFilter filter,MatrixSettings? settings=null,CancellationToken ct=default) => repository.Read(async tx=>{
  if(filter.MatrixId is {} matrixId) {
   var matrix=await tx.Get(matrixId)??throw new KeyNotFoundException("Matriz não encontrada.");
   if(matrix.Kind!=NodeKind.Matrix)throw new ValidationException("Selecione uma matriz cadastrada.");
   settings=matrix.Matrix;
  }
  return await Matrix(tx,filter,settings??new());
 },ct);
 public static async Task<MatrixView> Matrix(IGraphTransaction tx,MatrixFilter filter,MatrixSettings settings) {
  EngineeringService.ValidateFilter(filter.Scope);
  var roots=new List<EngineeringNode>();
  foreach(var kind in new[]{NodeKind.AlarmCondition,NodeKind.LogicCondition,NodeKind.Interlock,NodeKind.Effect}) {
   var found=await tx.List(filter.Scope with { Kind=kind,Page=1,PageSize=200,Query="" });
   if(found.Total>200) throw new ValidationException("Selecione um escopo menor. A matriz admite atÃ© 200 causas e 200 efeitos.");
   roots.AddRange(found.Items);
  }
  if(roots.Count==0) return new([],[],[],settings,DateTimeOffset.UtcNow);
  if(roots.Count>400) throw new ValidationException("Selecione um escopo menor para gerar a matriz.");
  var graph=await Expand(tx,roots.Select(n=>n.Id).ToList(),"both",8,500,allowed:["CAUSES","INPUT_TO","OUTPUT_TO","ENABLED_BY","RESET_BY"]);
  if(graph.Truncated) throw new ValidationException("O escopo excedeu 500 nÃ³s. Restrinja os filtros antes de exportar ou revisar.");
  var causes=graph.Nodes.Where(n=>EngineeringRules.ConditionKinds.Contains(n.Kind) && (filter.ConditionType is null || n.Condition.Type==filter.ConditionType) && (filter.Query=="" || $"{n.Code} {n.Name}".Contains(filter.Query,StringComparison.OrdinalIgnoreCase))).OrderBy(n=>n.Code).ToList();
  var effects=graph.Nodes.Where(n=>n.Kind==NodeKind.Effect && (filter.EffectType=="" || n.Effect.Type==filter.EffectType)).OrderBy(n=>n.Code).ToList();
  if(causes.Count>200 || effects.Count>200) throw new ValidationException("A matriz admite atÃ© 200 causas e 200 efeitos por escopo.");
  var cells=new List<MatrixCell>();var byId=graph.Nodes.ToDictionary(n=>n.Id);
  var causalLinks=graph.Links.Where(l=>l.Type is "CAUSES" or "INPUT_TO" or "OUTPUT_TO" or "ENABLED_BY").ToList();
  HashSet<Guid> Reach(Guid root,bool reverse) {
   var found=new HashSet<Guid>{root};var queue=new Queue<Guid>();queue.Enqueue(root);
   while(queue.TryDequeue(out var id)) foreach(var link in causalLinks.Where(l=>(reverse?LogicalTarget(l):LogicalSource(l))==id)) {
    var next=reverse?LogicalSource(link):LogicalTarget(link);if(found.Add(next))queue.Enqueue(next);
   }
   return found;
  }
  var effectAncestors=effects.ToDictionary(e=>e.Id,e=>Reach(e.Id,true));
  foreach(var cause in causes) {
   var reachable=Reach(cause.Id,false);
   foreach(var effect in effects.Where(e=>reachable.Contains(e.Id))) {
    // Intersect forward and reverse reachability to retain every causal path, not just the first BFS path.
    var relevant=causalLinks.Where(l=>reachable.Contains(LogicalSource(l)) && effectAncestors[effect.Id].Contains(LogicalTarget(l))).ToList();
    var composite=relevant.Any(l=>l.Type!="CAUSES" || !string.IsNullOrWhiteSpace(l.Actuation));
    var gateIds=relevant.SelectMany(l=>new[]{l.SourceId,l.TargetId}).Distinct().Where(id=>byId[id].Kind==NodeKind.LogicGate);
    var expression=string.Join("; ",gateIds.Select(id=>DescribeLogic(byId[id],byId)).Concat(relevant.Where(l=>!string.IsNullOrWhiteSpace(l.Actuation)).Select(l=>l.Actuation)).Distinct());
    cells.Add(new(cause.Id,effect.Id,composite?settings.CompositeSymbol:settings.DirectSymbol,expression,relevant.Select(l=>l.Id).ToList()));
   }
  }
  var scopeIds=new[]{filter.Scope.PlantId,filter.Scope.UnitId,filter.Scope.EquipmentId,filter.Scope.SystemId}.Concat(causes.Select(c=>c.InstrumentId)).Where(id=>id.HasValue).Select(id=>id!.Value).ToList();
  return new(causes,effects,cells,PortalJson.Clone(settings),DateTimeOffset.UtcNow) { Relations=graph.Links,LogicNodes=graph.Nodes.Where(n=>n.Kind==NodeKind.LogicGate).ToList(),ScopeNodes=await tx.GetMany(scopeIds) };
 }
 static Guid LogicalSource(GraphLink link)=>link.Type=="ENABLED_BY"?link.TargetId:link.SourceId;
 static Guid LogicalTarget(GraphLink link)=>link.Type=="ENABLED_BY"?link.SourceId:link.TargetId;
 public static string DescribeLogic(EngineeringNode gate,IReadOnlyDictionary<Guid,EngineeringNode> nodes,int depth=0) {
  if(depth>32) return "[limite de profundidade]";
  string Describe(Guid id)=>nodes.TryGetValue(id,out var n)?n.Kind==NodeKind.LogicGate?$"({DescribeLogic(n,nodes,depth+1)})":n.Code:"[referÃªncia ausente]";
  var inputs=gate.Logic.Inputs.Select(Describe).ToList();
  var text=gate.Logic.Operator switch {
   LogicOperator.Not=>"NOT "+inputs.FirstOrDefault(),
   LogicOperator.And=>string.Join(" AND ",inputs),
   LogicOperator.Or=>string.Join(" OR ",inputs),
   LogicOperator.OneOfTwo=>"1oo2("+string.Join(", ",inputs)+")",
   LogicOperator.TwoOfThree=>"2oo3("+string.Join(", ",inputs)+")",
   _=>$"{gate.Logic.RequiredVotes}oo{inputs.Count}("+string.Join(", ",inputs)+")"
  };
  if(gate.Logic.EnableConditionId is {} enabled) text+="; habilitado por "+Describe(enabled);
  if(gate.Logic.DelaySeconds is {} delay) text+=$"; atraso {delay}s";
  if(gate.Logic.Latch) text+="; com latch";
  if(gate.Logic.ResetConditionId is {} reset) text+="; reset por "+Describe(reset);
  return text;
 }
}
