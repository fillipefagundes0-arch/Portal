using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public sealed class RevisionService(IGraphRepository repository) {
 public Task<List<RevisionDto>> List(Guid matrixId,CancellationToken ct=default)=>repository.Read(tx=>tx.Revisions(matrixId),ct);
 public Task<RevisionDto> Get(Guid matrixId,Guid revisionId,CancellationToken ct=default)=>repository.Read(async tx=>(await tx.Revisions(matrixId,500)).SingleOrDefault(r=>r.Id==revisionId)??throw new KeyNotFoundException("Revisão não encontrada."),ct);
 public Task<RevisionDto> Create(Guid matrixId,string reason,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor,PortalRole.Engineer);
  if(string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Informe a justificativa.");
  var matrix=await tx.Get(matrixId)??throw new KeyNotFoundException();
  if(matrix.Kind!=NodeKind.Matrix) throw new ValidationException("O cadastro não é uma matriz.");
  var revisions=await tx.Revisions(matrixId,500);
  if(revisions.Any(r=>r.State is RevisionState.Draft or RevisionState.InReview)) throw new ConflictException("Já há uma revisão em elaboração para esta matriz.");
  var snapshot=await DependencyService.Matrix(tx,new(new(PlantId:matrix.PlantId,UnitId:matrix.UnitId,EquipmentId:matrix.EquipmentId,SystemId:matrix.SystemId)),matrix.Matrix);
  snapshot.ScopeNodes.Add(PortalJson.Clone(matrix));
  var revision=new RevisionDto {MatrixId=matrixId,Number=revisions.Select(r=>r.Number).DefaultIfEmpty(0).Max()+1,State=RevisionState.Draft,CreatedAt=DateTimeOffset.UtcNow,CreatedBy=actor.Login,Reason=reason,Snapshot=snapshot};
  await tx.SaveRevision(revision);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Nova revisão",revision.Id,"",PortalJson.Serialize(revision),reason));return revision;
 },ct);
 public Task<RevisionDto> Transition(Guid matrixId,Guid revisionId,RevisionAction request,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  var revision=(await tx.Revisions(matrixId,500)).SingleOrDefault(r=>r.Id==revisionId)??throw new KeyNotFoundException();
  if(string.IsNullOrWhiteSpace(request.Reason)) throw new ValidationException("Informe a justificativa da decisão.");
  var before=PortalJson.Serialize(revision);
  switch(request.Action) {
   case "submit" when revision.State==RevisionState.Draft:
    EngineeringRules.Require(actor,PortalRole.Engineer);revision.State=RevisionState.InReview;break;
   case "review" when revision.State==RevisionState.InReview:
    EngineeringRules.Require(actor,PortalRole.Reviewer);
    if(actor.Login==revision.CreatedBy) throw new AccessDeniedException("O autor não pode revisar sua própria revisão.");
    revision.ReviewedBy=actor.Login;break;
   case "approve" when revision.State==RevisionState.InReview:
    EngineeringRules.Require(actor,PortalRole.Approver);
    if(revision.ReviewedBy=="" || actor.Login==revision.CreatedBy || actor.Login==revision.ReviewedBy) throw new AccessDeniedException("A aprovação exige revisão prévia e três responsáveis distintos.");
    revision.State=RevisionState.Approved;revision.ApprovedBy=actor.Login;break;
   case "reject" when revision.State==RevisionState.InReview:
    EngineeringRules.Require(actor,PortalRole.Reviewer,PortalRole.Approver);revision.State=RevisionState.Draft;revision.ReviewedBy="";break;
   case "obsolete" when revision.State==RevisionState.Approved:
    EngineeringRules.Require(actor,PortalRole.Approver);revision.State=RevisionState.Obsolete;break;
   default:throw new ConflictException("Transição não permitida para o estado atual.");
  }
  await tx.SaveRevision(revision);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Revisão: "+request.Action,revision.Id,before,PortalJson.Serialize(revision),request.Reason));return revision;
 },ct);
 public async Task<List<RevisionDifference>> Compare(Guid matrixId,Guid a,Guid b,CancellationToken ct=default) {
  var first=await Get(matrixId,a,ct);var second=await Get(matrixId,b,ct);var changes=new List<RevisionDifference>();
  var left=first.Snapshot.Causes.Concat(first.Snapshot.Effects).Concat(first.Snapshot.LogicNodes).ToDictionary(n=>n.Id);
  var right=second.Snapshot.Causes.Concat(second.Snapshot.Effects).Concat(second.Snapshot.LogicNodes).ToDictionary(n=>n.Id);
  foreach(var id in left.Keys.Union(right.Keys)) {
   var before=left.TryGetValue(id,out var oldNode)?PortalJson.Serialize(oldNode):"";var after=right.TryGetValue(id,out var newNode)?PortalJson.Serialize(newNode):"";
   if(before!=after) changes.Add(new("Dados técnicos",(newNode??oldNode)!.Code,before,after));
  }
  var beforeRelations=PortalJson.Serialize(first.Snapshot.Relations);var afterRelations=PortalJson.Serialize(second.Snapshot.Relations);
  if(beforeRelations!=afterRelations) changes.Add(new("Relacionamentos","Grafo",beforeRelations,afterRelations));
  return changes;
 }
}
