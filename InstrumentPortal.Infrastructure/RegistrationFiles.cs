using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Infrastructure;

// Uploads are retained independently of form saves; removing a reference never deletes bytes.
public sealed class RegistrationFiles(IAttachmentStore attachments,IFileStorageService storage,IImageInspector images) {
 public async Task<PortalAttachment> Upload(string name,bool photo,Stream source,CurrentUser actor,CancellationToken ct) {
  EngineeringRules.Require(actor,PortalRole.Engineer);
  name=Path.GetFileName(name);if(name.Length is <1 or >200)throw new ValidationException("Nome de arquivo inválido.");
  var ext=Path.GetExtension(name).ToLowerInvariant();
  var mime=ext switch {".png"=>"image/png",".jpg" or ".jpeg"=>"image/jpeg",".pdf"=>"application/pdf",".txt"=>"text/plain",".csv"=>"text/csv",".docx"=>"application/vnd.openxmlformats-officedocument.wordprocessingml.document",".xlsx"=>"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",_=>throw new ValidationException("Use PNG, JPEG, PDF, TXT, CSV, DOCX ou XLSX.")};
  if(photo&&!mime.StartsWith("image/"))throw new ValidationException("Fotografias devem ser PNG ou JPEG.");
  await using var buffer=new MemoryStream();var chunk=new byte[81920];int count;
  while((count=await source.ReadAsync(chunk,ct))>0){if(buffer.Length+count>FileService.MaximumLength)throw new ValidationException("Arquivo maior que 20 MB.");await buffer.WriteAsync(chunk.AsMemory(0,count),ct);}
  if(buffer.Length==0)throw new ValidationException("Arquivo vazio.");buffer.Position=0;
  if(mime.StartsWith("image/")){images.Dimensions(buffer);buffer.Position=0;}
  if(ext==".pdf"&&!buffer.ToArray().AsSpan().StartsWith("%PDF-"u8))throw new ValidationException("PDF inválido.");
  var key=await storage.Store(buffer,FileService.MaximumLength,ct);
  var file=new PortalAttachment{Key=key,Name=name,ContentType=mime,Length=buffer.Length};
  await attachments.Save(file,actor.Login,ct);
  return file;
 }
 public async Task<(Stream Stream,PortalAttachment File)> Open(string key,CancellationToken ct){
  var file=await attachments.Get(key,ct)??throw new KeyNotFoundException("Arquivo não encontrado.");
  return(await storage.Open(file.Key,ct),file);
 }
 public async Task Validate(PortalRecord record,CancellationToken ct){
  foreach(var file in record.Documents.Where(d=>d.File is not null).Select(d=>d.File!).Concat(record.Planning.Photos)){
   var result=await Open(file.Key,ct);await result.Stream.DisposeAsync();
   if(result.File.Name!=file.Name||result.File.ContentType!=file.ContentType||result.File.Length!=file.Length)throw new ValidationException("Metadados de arquivo inválidos.");
  }
  if(record.Planning.Photos.Any(p=>!p.ContentType.StartsWith("image/")))throw new ValidationException("Fotografia inválida.");
 }
}
