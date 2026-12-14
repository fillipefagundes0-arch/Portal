using System.Security.Cryptography;
using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Infrastructure;
using InstrumentPortal.Shared;
using Microsoft.Data.Sqlite;
using Neo4j.Driver;

if(args.Length!=2)throw new ArgumentException("Uso: Portal.MigrateSqlite <diretorio-dados-Neo4j> <novo-diretorio-SQLite>. Configure NEO4J_PASSWORD por ambiente.");
var sourceFiles=Path.GetFullPath(Path.Combine(args[0],"files"));var destination=Path.GetFullPath(args[1]);
if(Directory.Exists(destination))throw new IOException("O destino já existe. Use uma pasta nova; nada será sobrescrito.");
var password=Environment.GetEnvironmentVariable("NEO4J_PASSWORD")??throw new InvalidOperationException("Configure NEO4J_PASSWORD.");
await using var driver=GraphDatabase.Driver(Environment.GetEnvironmentVariable("NEO4J_URI")??"bolt://127.0.0.1:7687",AuthTokens.Basic("neo4j",password));
await using var session=driver.AsyncSession(o=>o.WithDefaultAccessMode(AccessMode.Read));
var rows=await session.ExecuteReadAsync(async tx=>{
 var payloads=await(await tx.RunAsync("MATCH (n) WHERE n.payload IS NOT NULL RETURN labels(n) AS labels,n.payload AS payload")).ToListAsync();
 var options=await(await tx.RunAsync("MATCH (o:PortalActionOption) RETURN o.kind AS kind,o.name AS name")).ToListAsync();
 var effects=await(await tx.RunAsync("MATCH (e:PortalEffect) RETURN e.code AS code,e.name AS name,coalesce(e.equipment,'') AS equipment,coalesce(e.actionType,'') AS actionType,coalesce(e.operation,'') AS operation")).ToListAsync();
 return (Payloads:payloads.Select(r=>new SnapshotRow(r["labels"].As<List<string>>(),r["payload"].As<string>())).ToList(),Options:options.Select(r=>new ActionOption(r["kind"].As<string>(),r["name"].As<string>())).ToList(),Effects:effects.Select(r=>new SimpleMatrixEffect(r["code"].As<string>(),r["name"].As<string>(),r["equipment"].As<string>(),r["actionType"].As<string>(),r["operation"].As<string>())).ToList());
});
Directory.CreateDirectory(destination);Directory.CreateDirectory(Path.Combine(destination,"files"));
var database=new SqlitePortalDatabase(Path.Combine(destination,"portal.db"));await database.Initialize();
var counts=new Dictionary<string,int>();var attachments=new List<PortalAttachment>();var units=new List<PortalUnit>();
await database.Write(async tx=>{
 foreach(var row in rows.Payloads) {
  string? kind=null;string id="",lookup="";object? entity=null;
  if(row.Labels.Contains("PortalInstrument")){var value=PortalJson.Deserialize<PortalRecord>(row.Payload);kind="record";id=value.Id.ToString();lookup=AlarmPresets.NormalizeTag(value.Tag);entity=value;}
  else if(row.Labels.Contains("PortalUnit")){var value=PortalJson.Deserialize<PortalUnit>(row.Payload);kind="unit";id=lookup=value.Code;entity=value;units.Add(value);}
  else if(row.Labels.Contains("PortalEquipment")){var value=PortalJson.Deserialize<PortalEquipment>(row.Payload);kind="equipment";id=lookup=value.Code;entity=value;}
  else if(row.Labels.Contains("User")){var value=PortalJson.Deserialize<UserAccount>(row.Payload);kind="user";id=value.Id.ToString();lookup=value.Login.ToLowerInvariant();entity=value;}
  else if(row.Labels.Contains("PortalAttachment")){var value=PortalJson.Deserialize<PortalAttachment>(row.Payload);kind="attachment";id=lookup=value.Key;entity=value;attachments.Add(value);}
  else if(row.Labels.Contains("AuditEvent")){var value=PortalJson.Deserialize<AuditRecord>(row.Payload);kind="audit";id=value.Id.ToString();entity=value;}
  if(kind is null)continue;
  await tx.Put(kind,id,entity!,lookup);counts[kind]=counts.GetValueOrDefault(kind)+1;
 }
 foreach(var option in rows.Options){var key=option.Kind+":"+option.Name.ToLowerInvariant();await tx.Put("option",key,option,key);}
 foreach(var effect in rows.Effects)await tx.Put("effect",effect.Code,effect);
 counts["effect"]=rows.Effects.Count;
 counts["option"]=rows.Options.Count;return true;
});
foreach(var file in attachments) {
 if(!Guid.TryParseExact(file.Key,"N",out _))throw new InvalidDataException("Chave de anexo inválida no banco de origem.");
 var source=Path.Combine(sourceFiles,file.Key);var target=Path.Combine(destination,"files",file.Key);
 if(new FileInfo(source).Length!=file.Length)throw new InvalidDataException("Comprimento divergente no anexo "+file.Key);
 File.Copy(source,target,overwrite:false);
 await using var original=File.OpenRead(source);await using var copied=File.OpenRead(target);
 if(!SHA256.HashData(original).SequenceEqual(SHA256.HashData(copied)))throw new InvalidDataException("Cópia divergente de anexo.");
}
var legacy=new SimplePortalStore(driver);var local=new SqliteSimplePortalStore(database);var compared=0;
foreach(var unit in units) {
 var search=new MatrixSearch(Unit:unit.Code);var old=await legacy.Matrix(search,default);var current=await local.Matrix(search,default);
 static string Canonical(SimpleMatrix matrix)=>PortalJson.Serialize(new {Causes=matrix.Causes.OrderBy(c=>c.Id),Effects=matrix.Effects.OrderBy(e=>e.Code),Cells=matrix.Cells.OrderBy(c=>c.CauseId).ThenBy(c=>c.EffectCode)});
 if(Canonical(old)!=Canonical(current)) {
  await File.WriteAllTextAsync(Path.Combine(destination,"matriz-divergente.json"),PortalJson.Serialize(new{Unit=unit.Code,Source=old,Imported=current}));
  throw new InvalidDataException("A matriz importada diverge da origem: "+unit.Code+". Diagnóstico em matriz-divergente.json.");
 }
 compared++;
}
var report=new{MigratedAt=DateTimeOffset.UtcNow,Source="Neo4j (somente leitura)",Destination="SQLite",Counts=counts,VerifiedAttachmentFiles=attachments.Count,ComparedUnitMatrices=compared,SessionsImported=0};
// Preserve payloads not used by the current UI as a separate historical snapshot.
await File.WriteAllTextAsync(Path.Combine(destination,"origem-neo4j.json"),PortalJson.Serialize(rows.Payloads));
await File.WriteAllTextAsync(Path.Combine(destination,"migracao.json"),PortalJson.Serialize(report));
SqliteConnection.ClearAllPools();
Console.WriteLine(PortalJson.Serialize(report));
record SnapshotRow(List<string> Labels,string Payload);
