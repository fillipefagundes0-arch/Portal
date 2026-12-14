using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public sealed class FileService(IGraphRepository repository,IFileStorageService storage,EngineeringService engineering,IImageInspector images) {
 public const long MaximumLength=20*1024*1024;
 static readonly Dictionary<string,string> Allowed=new(StringComparer.OrdinalIgnoreCase) { [".jpg"]="image/jpeg",[".jpeg"]="image/jpeg",[".png"]="image/png",[".pdf"]="application/pdf",[".docx"]="application/vnd.openxmlformats-officedocument.wordprocessingml.document",[".xlsx"]="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",[".txt"]="text/plain",[".csv"]="text/csv" };
 public async Task<EngineeringNode> Upload(Guid ownerId,string fileName,long length,Stream source,string description,string reason,CurrentUser actor,CancellationToken ct=default) {
  EngineeringRules.Require(actor,PortalRole.Engineer);
  var extension=Path.GetExtension(fileName);
  if(!Allowed.TryGetValue(extension,out var contentType) || length is <=0 or >MaximumLength) throw new ValidationException("Formato inválido ou arquivo maior que 20 MB.");
  var prefix=new byte[8];var count=await source.ReadAsync(prefix,ct);
  if(contentType=="image/png" && (count<8 || !prefix.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))) throw new ValidationException("Conteúdo PNG inválido.");
  if(contentType=="image/jpeg" && (count<3 || prefix[0]!=255 || prefix[1]!=216 || prefix[2]!=255)) throw new ValidationException("Conteúdo JPEG inválido.");
  if(extension.Equals(".pdf",StringComparison.OrdinalIgnoreCase) && (count<5 || System.Text.Encoding.ASCII.GetString(prefix,0,5)!="%PDF-")) throw new ValidationException("Conteúdo PDF inválido.");
  // Preserve the prefix inspected above without requiring a seekable upload stream.
  await using var combined=new MemoryStream();await combined.WriteAsync(prefix.AsMemory(0,count),ct);
  var buffer=new byte[81920];int read;
  while((read=await source.ReadAsync(buffer,ct))>0) {if(combined.Length+read>MaximumLength) throw new ValidationException("Arquivo maior que 20 MB.");await combined.WriteAsync(buffer.AsMemory(0,read),ct);}
  if(combined.Length!=length || combined.Length>MaximumLength) throw new ValidationException("Tamanho do arquivo inválido.");combined.Position=0;
  var dimensions=contentType.StartsWith("image/")?images.Dimensions(combined):(0,0);combined.Position=0;
  var key=await storage.Store(combined,MaximumLength,ct);
  try {
   return await repository.Write(async tx=>{
    var owner=await tx.Get(ownerId)??throw new KeyNotFoundException("Cadastro de destino não encontrado.");
    var node=new EngineeringNode {Kind=contentType.StartsWith("image/")?NodeKind.Photo:NodeKind.Document,Code=Guid.NewGuid().ToString("N").ToUpperInvariant(),Name=Path.GetFileName(fileName),OwnerId=owner.Id,Description=description,UnitId=owner.UnitId,EquipmentId=owner.Kind==NodeKind.Equipment?owner.Id:owner.EquipmentId,File=new(){StorageKey=key,OriginalName=Path.GetFileName(fileName),ContentType=contentType,Length=length,UploadedAt=DateTimeOffset.UtcNow,UploadedBy=actor.Login,ImageWidth=dimensions.Item1,ImageHeight=dimensions.Item2}};
    return await engineering.SaveInTransaction(tx,new(node,reason),actor,true);
   },ct);
  } catch {await storage.Delete(key,CancellationToken.None);throw;}
 }
 public Task<EngineeringNode> Update(Guid id,SaveNodeRequest request,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  var original=await tx.Get(id)??throw new KeyNotFoundException();
  if(original.Kind is not (NodeKind.Photo or NodeKind.Document) || request.Node.Id!=id || original.Kind!=request.Node.Kind || original.OwnerId!=request.Node.OwnerId) throw new ValidationException("Arquivo inválido.");
  var primary=request.Node.File.IsPrimary;var documentRevision=request.Node.File.DocumentRevision;
  request.Node.File=original.File;request.Node.File.IsPrimary=primary;request.Node.File.DocumentRevision=documentRevision;
  if(request.Node.File.IsPrimary && original.Kind==NodeKind.Photo) {
   var photos=await tx.List(new(NodeKind.Photo,OwnerId:original.OwnerId,PageSize:200));
   foreach(var photo in photos.Items.Where(p=>p.Id!=id && p.File.IsPrimary)) {photo.File.IsPrimary=false;photo.Version++;await tx.Save(photo);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Foto principal substituída",photo.Id,"true","false",request.Reason));}
  }
  return await engineering.SaveInTransaction(tx,request,actor,true);
 },ct);
 public Task Delete(Guid id,string reason,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor,PortalRole.Engineer);
  if(string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Informe a justificativa da exclusão.");
  var node=await tx.Get(id)??throw new KeyNotFoundException();
  if(node.Kind is not (NodeKind.Photo or NodeKind.Document)) throw new ValidationException("Cadastro não é um arquivo.");
  // Keep original bytes for audited recovery/retention; downloads exclude soft-deleted nodes.
  var before=PortalJson.Serialize(node);node.Deleted=true;node.Version++;await tx.Save(node);
  await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Exclusão controlada de arquivo",node.Id,before,PortalJson.Serialize(node),reason));return true;
 },ct);
 public async Task<(Stream Stream,EngineeringNode Node)> Open(Guid id,CancellationToken ct=default) {
  var node=await engineering.Get(id,ct);if(node.Kind is not (NodeKind.Photo or NodeKind.Document)) throw new KeyNotFoundException();
  return(await storage.Open(node.File.StorageKey,ct),node);
 }
}
