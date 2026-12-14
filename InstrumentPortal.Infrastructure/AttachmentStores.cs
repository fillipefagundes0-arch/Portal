using InstrumentPortal.Shared;
using Neo4j.Driver;

namespace InstrumentPortal.Infrastructure;

public interface IAttachmentStore {
 Task Save(PortalAttachment file,string actor,CancellationToken ct);
 Task<PortalAttachment?> Get(string key,CancellationToken ct);
}
public sealed class SqliteAttachmentStore(SqlitePortalDatabase database):IAttachmentStore {
 public Task Save(PortalAttachment file,string actor,CancellationToken ct)=>database.Write(async tx=>{await tx.Put("attachment",file.Key,file,file.Key);return true;},ct);
 public Task<PortalAttachment?> Get(string key,CancellationToken ct)=>database.Read(tx=>tx.Get<PortalAttachment>("attachment",key),ct);
}
public sealed class Neo4jAttachmentStore(IDriver driver,string database="neo4j"):IAttachmentStore {
 public async Task Save(PortalAttachment file,string actor,CancellationToken ct) {
  ct.ThrowIfCancellationRequested();await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  await session.ExecuteWriteAsync(async tx=>await(await tx.RunAsync("CREATE (:PortalAttachment {key:$key,payload:$payload,uploadedBy:$actor,at:$at})",new{key=file.Key,payload=PortalJson.Serialize(file),actor,at=DateTimeOffset.UtcNow.ToString("O")})).ConsumeAsync());
 }
 public async Task<PortalAttachment?> Get(string key,CancellationToken ct) {
  await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  var rows=await session.ExecuteReadAsync(async tx=>await(await tx.RunAsync("MATCH (f:PortalAttachment {key:$key}) RETURN f.payload AS payload",new{key})).ToListAsync(ct));
  return rows.Count==1?PortalJson.Deserialize<PortalAttachment>(rows[0]["payload"].As<string>()):null;
 }
}
