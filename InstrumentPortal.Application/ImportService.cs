using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public sealed class ImportService(IGraphRepository repository,EngineeringService engineering) {
 public Task<ImportPreview> Validate(ImportPreview preview,CancellationToken ct=default)=>repository.Read(tx=>Validate(tx,preview),ct);
 static async Task<ImportPreview> Validate(IGraphTransaction tx,ImportPreview preview) {
  if(preview.Rows.Count is <1 or >2000) throw new ValidationException("A importação deve conter de 1 a 2000 linhas.");
  var rows=PortalJson.Clone(preview.Rows);var nodes=rows.Where(r=>r.Node is not null).Select(r=>r.Node!).ToList();
  async Task<EngineeringNode> Resolve(NodeKind kind,string code) {
   var found=nodes.Where(n=>n.Kind==kind && n.Code.Equals(code.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
   found.AddRange((await tx.List(new(kind,code,PageSize:200))).Items.Where(n=>n.Code.Equals(code.Trim(),StringComparison.OrdinalIgnoreCase)));
   if(found.Count!=1) throw new ValidationException($"Referência {kind} '{code}' inexistente ou ambígua.");return found[0];
  }
  foreach(var row in rows) {
   try {
    if(row.Errors.Count>0) continue;
    if(row.Node is {} node) {
     if(node.Kind is not (NodeKind.Plant or NodeKind.Unit or NodeKind.System or NodeKind.Equipment or NodeKind.Instrument or NodeKind.AlarmCondition or NodeKind.Effect or NodeKind.Matrix)) throw new ValidationException("Tipo não permitido para importação.");
     foreach(var (field,kind) in new[]{("PlantCode",NodeKind.Plant),("UnitCode",NodeKind.Unit),("SystemCode",NodeKind.System),("EquipmentCode",NodeKind.Equipment),("ParentCode",NodeKind.Equipment),("InstrumentCode",NodeKind.Instrument)}) {
      if(row.References.TryGetValue(field,out var code) && !string.IsNullOrWhiteSpace(code)) {
       var related=await Resolve(kind,code);typeof(EngineeringNode).GetProperty(field.Replace("Code","Id"))!.SetValue(node,related.Id);
      }
     }
     EngineeringRules.ValidateNode(node,"Importação");
     if(nodes.Count(n=>n.Kind==node.Kind && n.Code==node.Code)>1 || (await tx.List(new(node.Kind,node.Code,PageSize:200))).Items.Any(n=>n.Code==node.Code)) throw new ValidationException("TAG/código duplicado. A importação cria novos registros; edite existentes pela ficha.");
     if(node.Kind==NodeKind.Equipment) {
      var seen=new HashSet<Guid>{node.Id};var parent=node.ParentId;
      for(var level=0;parent.HasValue;level++) {
       if(level>=64 || !seen.Add(parent.Value)) throw new ValidationException("Ciclo na hierarquia de equipamentos.");
       parent=(nodes.FirstOrDefault(n=>n.Id==parent.Value)??await tx.Get(parent.Value)??throw new ValidationException("Equipamento pai não encontrado.")).ParentId;
      }
     }
    } else if(row.Link is {} link) {
     if(!row.References.TryGetValue("SourceKind",out var sourceKind) || !Enum.TryParse<NodeKind>(sourceKind,out var sk) || !row.References.TryGetValue("TargetKind",out var targetKind) || !Enum.TryParse<NodeKind>(targetKind,out var tk)) throw new ValidationException("Informe SourceKind e TargetKind.");
     var source=await Resolve(sk,row.References.GetValueOrDefault("SourceCode")??"");var target=await Resolve(tk,row.References.GetValueOrDefault("TargetCode")??"");link.SourceId=source.Id;link.TargetId=target.Id;
     EngineeringRules.ValidateLink(link,source,target);
     if(link.Type is not ("CAUSES" or "OUTPUT_TO" or "USES_CONDITION")) throw new ValidationException("Importe relações CAUSES, OUTPUT_TO ou USES_CONDITION. As demais são geradas pelos cadastros.");
    } else throw new ValidationException("Linha vazia.");
   } catch(Exception ex) when(ex is ValidationException or ArgumentException) {row.Errors.Add(ex.Message);}
  }
  return new(rows,rows.All(r=>r.Errors.Count==0));
 }
 public Task<int> Commit(ImportCommit request,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor,PortalRole.Engineer);
  if(string.IsNullOrWhiteSpace(request.Reason)) throw new ValidationException("Informe a justificativa da importação.");
  var preview=await Validate(tx,new(request.Rows,true));
  if(!preview.Valid) throw new ValidationException("A importação contém erros. Gere uma nova prévia antes de confirmar.");
  var pending=preview.Rows.Where(r=>r.Node is not null).ToList();var staged=pending.Select(r=>r.Node!.Id).ToHashSet();var saved=new HashSet<Guid>();
  while(pending.Count>0) {
   var ready=pending.Where(r=>new[]{r.Node!.PlantId,r.Node.UnitId,r.Node.SystemId,r.Node.EquipmentId,r.Node.ParentId,r.Node.InstrumentId}.All(id=>!id.HasValue || !staged.Contains(id.Value) || saved.Contains(id.Value))).ToList();
   if(ready.Count==0) throw new ValidationException("Dependências cíclicas ou ambíguas na importação.");
   foreach(var row in ready) {await engineering.SaveInTransaction(tx,new(row.Node!,request.Reason),actor);saved.Add(row.Node!.Id);pending.Remove(row);}
  }
  foreach(var row in preview.Rows.Where(r=>r.Link is not null)) await engineering.SaveLinkInTransaction(tx,new(row.Link!,request.Reason),actor);
  return preview.Rows.Count;
 },ct);
}
