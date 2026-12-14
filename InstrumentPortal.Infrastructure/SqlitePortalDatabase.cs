using InstrumentPortal.Shared;
using Microsoft.Data.Sqlite;

namespace InstrumentPortal.Infrastructure;

// A single local database coordinates records, access, audit and attachment metadata.
public sealed class SqlitePortalDatabase(string path) {
 public string FilePath {get;}=Path.GetFullPath(path);
 string ConnectionString=>new SqliteConnectionStringBuilder{DataSource=FilePath,ForeignKeys=true,DefaultTimeout=30,Pooling=true}.ToString();

 public async Task Initialize(CancellationToken ct=default) {
  Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
  await using var connection=new SqliteConnection(ConnectionString);
  await connection.OpenAsync(ct);
  await using var command=connection.CreateCommand();
  command.CommandText="PRAGMA query_only=OFF";await command.ExecuteNonQueryAsync(ct);
  command.CommandText="PRAGMA user_version";
  if(Convert.ToInt64(await command.ExecuteScalarAsync(ct))>1)throw new InvalidOperationException("O banco pertence a uma versão mais nova do portal. Use o executável correspondente.");
  command.CommandText="""
   PRAGMA journal_mode=WAL;
   CREATE TABLE IF NOT EXISTS portal_objects (
     kind TEXT NOT NULL, id TEXT NOT NULL, lookup TEXT NOT NULL DEFAULT '',
     payload TEXT NOT NULL CHECK(json_valid(payload)), PRIMARY KEY(kind,id)
   );
   CREATE UNIQUE INDEX IF NOT EXISTS portal_unique_lookup ON portal_objects(kind,lookup)
     WHERE kind IN ('user','record','unit','equipment','option','attachment');
   PRAGMA user_version=1;
   """;
  await command.ExecuteNonQueryAsync(ct);
 }

 public Task<T> Read<T>(Func<LocalTransaction,Task<T>> action,CancellationToken ct=default)=>Execute(action,false,ct);
 public Task<T> Write<T>(Func<LocalTransaction,Task<T>> action,CancellationToken ct=default)=>Execute(action,true,ct);
 async Task<T> Execute<T>(Func<LocalTransaction,Task<T>> action,bool write,CancellationToken ct) {
  await using var connection=new SqliteConnection(ConnectionString);
  await connection.OpenAsync(ct);
  await using(var queryOnly=connection.CreateCommand()){queryOnly.CommandText=write?"PRAGMA query_only=OFF":"PRAGMA query_only=ON";await queryOnly.ExecuteNonQueryAsync(ct);}
  // BEGIN IMMEDIATE obtains the writer lock before checking versions and uniqueness.
  using var transaction=connection.BeginTransaction(deferred:!write);
  var result=await action(new LocalTransaction(connection,transaction,ct));
  ct.ThrowIfCancellationRequested();
  await transaction.CommitAsync(ct);
  return result;
 }
 public async Task<bool> Healthy(CancellationToken ct=default) {
  try {return await Read(async tx=>await tx.Scalar("SELECT 1")==1L,ct);}
  catch(SqliteException){return false;}
 }

 public sealed class LocalTransaction(SqliteConnection connection,SqliteTransaction transaction,CancellationToken ct) {
  SqliteCommand Command(string sql,params (string Name,object? Value)[] parameters) {
   ct.ThrowIfCancellationRequested();
   var command=connection.CreateCommand();command.Transaction=transaction;command.CommandText=sql;
   foreach(var (name,value) in parameters)command.Parameters.AddWithValue(name,value??DBNull.Value);
   return command;
  }
  public async Task<long> Scalar(string sql,params (string Name,object? Value)[] parameters) {
   await using var command=Command(sql,parameters);return Convert.ToInt64(await command.ExecuteScalarAsync(ct));
  }
  public async Task<T?> Get<T>(string kind,string id) {
   await using var command=Command("SELECT payload FROM portal_objects WHERE kind=$kind AND id=$id",("$kind",kind),("$id",id));
   return await command.ExecuteScalarAsync(ct) is string json?PortalJson.Deserialize<T>(json):default;
  }
  public async Task<List<T>> List<T>(string kind) {
   await using var command=Command("SELECT payload FROM portal_objects WHERE kind=$kind ORDER BY id",("$kind",kind));
   await using var reader=await command.ExecuteReaderAsync(ct);var result=new List<T>();
   while(await reader.ReadAsync(ct))result.Add(PortalJson.Deserialize<T>(reader.GetString(0)));
   return result;
  }
  public async Task Put<T>(string kind,string id,T value,string lookup="") {
   await using var command=Command("""
    INSERT INTO portal_objects(kind,id,lookup,payload) VALUES($kind,$id,$lookup,$payload)
    ON CONFLICT(kind,id) DO UPDATE SET lookup=excluded.lookup,payload=excluded.payload
    """,("$kind",kind),("$id",id),("$lookup",lookup),("$payload",PortalJson.Serialize(value)));
   await command.ExecuteNonQueryAsync(ct);
  }
  public async Task Delete(string kind,string id) {
   await using var command=Command("DELETE FROM portal_objects WHERE kind=$kind AND id=$id",("$kind",kind),("$id",id));
   await command.ExecuteNonQueryAsync(ct);
  }
 }
}
