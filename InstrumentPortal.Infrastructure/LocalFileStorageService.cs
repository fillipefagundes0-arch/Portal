using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Application;
namespace InstrumentPortal.Infrastructure;

public sealed class LocalFileStorageService(string root) : IFileStorageService {
 readonly string directory=Path.GetFullPath(root);
 public async Task<string> Store(Stream source,long maxBytes,CancellationToken cancellationToken) {
  Directory.CreateDirectory(directory);var key=Guid.NewGuid().ToString("N");var path=PathFor(key);
  try {
   await using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
   var buffer=new byte[81920];long written=0;int read;
   while((read=await source.ReadAsync(buffer,cancellationToken))>0) {written+=read;if(written>maxBytes) throw new ValidationException("Arquivo maior que 20 MB.");await output.WriteAsync(buffer.AsMemory(0,read),cancellationToken);}
   return key;
  } catch {File.Delete(path);throw;}
 }
 string PathFor(string key) {if(!Guid.TryParseExact(key,"N",out _)) throw new ValidationException("Identificador de arquivo inválido.");return Path.Combine(directory,key);}
 public Task<Stream> Open(string key,CancellationToken cancellationToken) {cancellationToken.ThrowIfCancellationRequested();return Task.FromResult<Stream>(new FileStream(PathFor(key),FileMode.Open,FileAccess.Read,FileShare.Read,81920,true));}
 public Task Delete(string key,CancellationToken cancellationToken) {cancellationToken.ThrowIfCancellationRequested();File.Delete(PathFor(key));return Task.CompletedTask;}
}
