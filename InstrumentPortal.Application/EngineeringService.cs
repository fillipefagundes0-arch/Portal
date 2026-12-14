using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;

namespace InstrumentPortal.Application;

public sealed class EngineeringService(IGraphRepository repository) {
 public Task<PageResult<EngineeringNode>> List(NodeFilter filter,CancellationToken ct=default) {
  ValidateFilter(filter);
  return repository.Read(tx=>tx.List(filter),ct);
 }
 public Task<EngineeringNode> Get(Guid id,CancellationToken ct=default) => repository.Read(async tx=>await tx.Get(id)??throw new KeyNotFoundException("Cadastro não encontrado."),ct);
 public Task<EngineeringNode> Save(SaveNodeRequest request,CurrentUser actor,CancellationToken ct=default) => repository.Write(tx=>SaveInTransaction(tx,request,actor),ct);

 public async Task<EngineeringNode> SaveInTransaction(IGraphTransaction tx,SaveNodeRequest request,CurrentUser actor,bool fileOperation=false) {
  EngineeringRules.Require(actor,PortalRole.Engineer);
  var node=request.Node;
  if(!fileOperation && node.Kind is NodeKind.Photo or NodeKind.Document) throw new ValidationException("Use o módulo de arquivos para enviar e editar documentos.");
  EngineeringRules.ValidateNode(node,request.Reason);
  var before=await tx.Get(node.Id);
  if(before is not null && (before.Version!=node.Version || before.Kind!=node.Kind)) throw new ConflictException("O cadastro mudou. Recarregue a ficha antes de salvar.");
  if(before is null && node.Version!=0) throw new ConflictException("A entidade original não está disponível.");
  var duplicate=await tx.List(new(node.Kind,node.Code,PageSize:200));
  if(duplicate.Items.Any(n=>n.Code==node.Code && n.Id!=node.Id)) throw new ValidationException("Já existe um cadastro desse tipo com a mesma TAG/código.");
  await ValidateReferences(tx,node);
  if(node.Kind==NodeKind.Equipment && node.ParentId is {} parent && await tx.Path(node.Id,parent,"HAS_CHILD")) throw new ValidationException("A hierarquia de equipamentos não pode conter ciclos.");
  if(node.Kind==NodeKind.Equipment) {
   var seen=new HashSet<Guid>{node.Id};var ancestor=node.ParentId;
   while(ancestor.HasValue) {
    if(seen.Count>=64 || !seen.Add(ancestor.Value)) throw new ValidationException("Hierarquia cíclica ou com mais de 64 níveis.");
    ancestor=(await tx.Get(ancestor.Value)??throw new ValidationException("Equipamento pai não encontrado.")).ParentId;
   }
  }
  if(node.Kind==NodeKind.LogicGate) {
   foreach(var inputId in node.Logic.Inputs) {
    var input=await tx.Get(inputId)??throw new ValidationException("Entrada lógica não encontrada.");
    if(inputId==node.Id || (!EngineeringRules.ConditionKinds.Contains(input.Kind) && input.Kind!=NodeKind.LogicGate)) throw new ValidationException("Entrada lógica incompatível.");
    if(await tx.Path(node.Id,inputId,"INPUT_TO")) throw new ValidationException("A lógica não pode conter ciclos.");
   }
  }
  if(!fileOperation) node.File=new();
  node.Version=(before?.Version??0)+1;node.UpdatedAt=DateTimeOffset.UtcNow;node.UpdatedBy=actor.Login;node.Deleted=false;
  await tx.Save(node);
  await tx.ClearManagedLinks(node.Id);
  foreach(var link in ManagedLinks(node)) {
   var source=await tx.Get(link.SourceId)??throw new ValidationException("Origem não encontrada.");
   var target=await tx.Get(link.TargetId)??throw new ValidationException("Destino não encontrado.");
   EngineeringRules.ValidateLink(link,source,target);
   await tx.SaveLink(link);
  }
  await tx.Audit(new(Guid.NewGuid(),node.UpdatedAt,actor.Login,before is null?"Cadastro":"Alteração",node.Id,before is null?"":PortalJson.Serialize(before),PortalJson.Serialize(node),request.Reason));
  if(before is not null && node.Kind==NodeKind.Instrument && (before.UnitId!=node.UnitId || before.EquipmentId!=node.EquipmentId || before.SystemId!=node.SystemId || before.PlantId!=node.PlantId)) {
   var children=await tx.List(new(OwnerId:node.Id,PageSize:200));
   if(children.Total>2000) throw new ValidationException("Reatribuição exige um plano de movimentação para mais de 2000 registros associados.");
   for(var page=1;(page-1)*200<children.Total;page++) {
    var batch=page==1?children:await tx.List(new(OwnerId:node.Id,PageSize:200,Page:page));
    foreach(var child in batch.Items) {
     var previous=PortalJson.Serialize(child);child.UnitId=node.UnitId;child.EquipmentId=node.EquipmentId;child.SystemId=node.SystemId;child.PlantId=node.PlantId;child.Version++;child.UpdatedAt=node.UpdatedAt;child.UpdatedBy=actor.Login;
     await tx.Save(child);await tx.Audit(new(Guid.NewGuid(),node.UpdatedAt,actor.Login,"Reatribuição pelo instrumento",child.Id,previous,PortalJson.Serialize(child),request.Reason));
    }
   }
  }
  return node;
 }

 static async Task ValidateReferences(IGraphTransaction tx,EngineeringNode node) {
  var references=new (Guid? Id,NodeKind Kind)[]{(node.PlantId,NodeKind.Plant),(node.UnitId,NodeKind.Unit),(node.SystemId,NodeKind.System),(node.SubsystemId,NodeKind.Subsystem),(node.EquipmentId,NodeKind.Equipment),(node.ParentId,NodeKind.Equipment),(node.InstrumentId,NodeKind.Instrument),(node.InstrumentTypeId,NodeKind.InstrumentType)};
  foreach(var (id,kind) in references) if(id.HasValue && (await tx.Get(id.Value))?.Kind!=kind) throw new ValidationException($"Referência inválida: {kind}.");
  if(node.InstrumentId is {} instrumentId) {
   var instrument=(await tx.Get(instrumentId))!;
   node.UnitId=instrument.UnitId;node.EquipmentId=instrument.EquipmentId;node.SystemId=instrument.SystemId;node.PlantId=instrument.PlantId;
  } else if(node.UnitId is {} unitId) node.PlantId=(await tx.Get(unitId))!.PlantId;
  if(node.OwnerId.HasValue && await tx.Get(node.OwnerId.Value) is null) throw new ValidationException("Cadastro associado ao arquivo não encontrado.");
  foreach(var marker in node.Markers) if((await tx.Get(marker.InstrumentId))?.Kind!=NodeKind.Instrument) throw new ValidationException("Instrumento da anotação não encontrado.");
 }

 static IEnumerable<GraphLink> ManagedLinks(EngineeringNode n) {
  GraphLink Link(Guid a,Guid b,string type,int order=0)=>new(){SourceId=a,TargetId=b,Type=type,ManagedBy=n.Id,Order=order,Version=n.Version};
  if(n.Kind==NodeKind.Unit && n.PlantId is {} plant) yield return Link(plant,n.Id,"CONTAINS_UNIT");
  if(n.Kind==NodeKind.Equipment) {
   if(n.UnitId is {} unit) yield return Link(unit,n.Id,"CONTAINS_EQUIPMENT");
   if(n.ParentId is {} parent) yield return Link(parent,n.Id,"HAS_CHILD");
  }
  if(n.Kind==NodeKind.Instrument && n.EquipmentId is {} equipment) yield return Link(equipment,n.Id,"HAS_INSTRUMENT");
  if(n.Kind is NodeKind.Instrument or NodeKind.System or NodeKind.Effect or NodeKind.Matrix && n.UnitId is {} u) yield return Link(n.Id,u,"IN_UNIT");
  if(n.Kind is NodeKind.Equipment or NodeKind.Instrument or NodeKind.Subsystem or NodeKind.Matrix && n.SystemId is {} s) yield return Link(n.Id,s,"IN_SYSTEM");
  if(n.Kind==NodeKind.Instrument && n.SubsystemId is {} sub) yield return Link(n.Id,sub,"IN_SUBSYSTEM");
  if(n.Kind==NodeKind.Instrument && n.InstrumentTypeId is {} type) yield return Link(n.Id,type,"OF_TYPE");
  if(EngineeringRules.ConditionKinds.Contains(n.Kind) && n.InstrumentId is {} i) yield return Link(i,n.Id,"HAS_CONDITION");
  if(n.Kind==NodeKind.Signal && n.InstrumentId is {} ins) yield return Link(ins,n.Id,"HAS_SIGNAL");
  if(n.Kind==NodeKind.Effect && n.EquipmentId is {} target) yield return Link(n.Id,target,"ACTS_ON");
  if(n.Kind==NodeKind.LogicGate) {
   for(var index=0;index<n.Logic.Inputs.Count;index++) yield return Link(n.Logic.Inputs[index],n.Id,"INPUT_TO",index);
   if(n.Logic.EnableConditionId is {} enable) yield return Link(n.Id,enable,"ENABLED_BY");
   if(n.Logic.ResetConditionId is {} reset) yield return Link(n.Id,reset,"RESET_BY");
  }
  if(n.Kind==NodeKind.Photo && n.OwnerId is {} photoOwner) yield return Link(photoOwner,n.Id,"HAS_PHOTO");
  if(n.Kind==NodeKind.Document && n.OwnerId is {} docOwner) yield return Link(docOwner,n.Id,"REFERENCED_BY");
 }

 public Task<GraphLink> SaveLink(SaveLinkRequest request,CurrentUser actor,CancellationToken ct=default) => repository.Write(tx=>SaveLinkInTransaction(tx,request,actor),ct);
 public async Task<GraphLink> SaveLinkInTransaction(IGraphTransaction tx,SaveLinkRequest request,CurrentUser actor) {
  EngineeringRules.Require(actor,PortalRole.Engineer);
  var link=request.Link;
  if(string.IsNullOrWhiteSpace(request.Reason)) throw new ValidationException("Informe a justificativa.");
  if(link.ManagedBy.HasValue || link.Type is not ("CAUSES" or "OUTPUT_TO" or "USES_CONDITION")) throw new ValidationException("Edite esse relacionamento pela ficha do cadastro correspondente.");
  var source=await tx.Get(link.SourceId)??throw new ValidationException("Origem não encontrada.");
  var target=await tx.Get(link.TargetId)??throw new ValidationException("Destino não encontrado.");
  EngineeringRules.ValidateLink(link,source,target);
  var existing=await tx.Links([source.Id]);
  var before=await tx.Link(link.Id);
  if(before is null && link.Version!=0) throw new ConflictException("Relacionamento original não encontrado.");
  if(before is not null && (before.ManagedBy.HasValue || before.Version!=link.Version || before.SourceId!=link.SourceId || before.TargetId!=link.TargetId || before.Type!=link.Type)) throw new ConflictException("Relacionamento alterado. Recarregue antes de salvar.");
  if(existing.Any(x=>x.Id!=link.Id && x.SourceId==link.SourceId && x.TargetId==link.TargetId && x.Type==link.Type)) throw new ValidationException("Relacionamento já cadastrado.");
  link.Version=(before?.Version??0)+1;
  await tx.SaveLink(link);
  await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Relacionamento",link.Id,before is null?"":PortalJson.Serialize(before),PortalJson.Serialize(link),request.Reason));
  return link;
 }
 public Task DeleteLink(Guid id,Guid sourceId,long version,string reason,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor,PortalRole.Engineer);
  if(string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Informe a justificativa.");
  var link=(await tx.Links([sourceId])).FirstOrDefault(l=>l.Id==id)??throw new KeyNotFoundException();
  if(link.ManagedBy.HasValue || link.Version!=version) throw new ConflictException("Relacionamento gerenciado ou desatualizado.");
  await tx.DeleteLink(id);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Remoção de relacionamento",id,PortalJson.Serialize(link),"",reason));return true;
 },ct);

 public Task<List<GraphLink>> Links(Guid id,CancellationToken ct=default)=>repository.Read(tx=>tx.Links([id]),ct);
 public Task<List<AuditRecord>> History(Guid? id,int page=1,int size=30,CancellationToken ct=default) {
  if(page<1 || size<1 || size>100) throw new ValidationException("Paginação inválida.");
  return repository.Read(tx=>tx.History(id,page,size),ct);
 }
 public Task<DashboardDto> Dashboard(Guid? unitId,Guid? systemId,CancellationToken ct=default)=>repository.Read(async tx=>new DashboardDto(await tx.Counts(unitId,systemId),await tx.Missing(NodeKind.Photo,unitId,systemId),await tx.Missing(NodeKind.Document,unitId,systemId),(await tx.Revisions(null,500)).Count(r=>r.State==RevisionState.InReview),await tx.History(null,1,10)),ct);
 public static void ValidateFilter(NodeFilter f) { if(f.Page<1 || f.PageSize is <1 or >200 || f.Query.Length>200) throw new ValidationException("Filtros ou paginação inválidos."); }
}
