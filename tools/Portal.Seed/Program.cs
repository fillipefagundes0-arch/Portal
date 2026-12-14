using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InstrumentPortal.Application;
using InstrumentPortal.Shared;
using Neo4j.Driver;

const string batch="portal-demo-1000-v1";
var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
var settings=File.ReadAllLines(Path.Combine(root,".env.local")).Where(l=>l.Contains('=')&&!l.StartsWith('#')).Select(l=>l.Split('=',2)).ToDictionary(p=>p[0],p=>p[1]);
await using var driver=GraphDatabase.Driver("bolt://127.0.0.1:7687",AuthTokens.Basic("neo4j",settings["NEO4J_PASSWORD"]));
await driver.VerifyConnectivityAsync();
await using var session=driver.AsyncSession(o=>o.WithDatabase("neo4j"));
var before=(await(await session.RunAsync("MATCH (i:PortalInstrument) RETURN count(i) AS total")).SingleAsync())["total"].As<long>();
Console.WriteLine("Generating 1000 demonstration instruments; existing registrations will be preserved.");
var added=await session.ExecuteWriteAsync(async tx=>{
 await(await tx.RunAsync("MERGE (l:GraphLock {key:'simple-portal'}) SET l.version=coalesce(l.version,0)+1")).ConsumeAsync();
 var loaded=(await(await tx.RunAsync("MATCH (i:PortalInstrument {seedBatch:$batch}) RETURN count(i) AS total",new{batch})).SingleAsync())["total"].As<long>();
 if(loaded==1000)return 0;
 if(loaded!=0)throw new InvalidOperationException("Dataset is incomplete. No existing record was modified.");
 var occupied=(await(await tx.RunAsync("MATCH (u:PortalUnit) RETURN u.code AS code")).ToListAsync()).Select(r=>r["code"].As<string>()).ToHashSet();
 var codes=Enumerable.Range(301,699).Select(n=>$"U-{n:000}").Where(c=>!occupied.Contains(c)).Take(10).ToList();
 if(codes.Count!=10)throw new InvalidOperationException("Ten unused unit codes are required.");
 var records=new List<PortalRecord>();
 string[] types=["PI","PIT","LI","LIT","TI","TIT","FI","FIT","PZI","LZI","TZI","FZI","PDI","VI","SI","AI"];
 for(var unitIndex=0;unitIndex<10;unitIndex++){
  var number=codes[unitIndex][2..];
  for(var sequence=1;sequence<=100;sequence++){
   var type=types[(unitIndex*100+sequence-1)%types.Length];
   var tag=$"{type}_{number}{sequence:000}";
   var equipment=$"C-{number}{(sequence-1)/10+1:00}";
   var instrument=new PortalRecord{Id=StableId(batch+tag),Tag=tag,Name=$"Instrumento {type} — DEMONSTRAÇÃO",Unit=codes[unitIndex],Equipment=equipment,Alarms=AlarmPresets.Generate(tag)};
   for(var alarmIndex=0;alarmIndex<instrument.Alarms.Count;alarmIndex++){
    var alarm=instrument.Alarms[alarmIndex];
    alarm.Enabled=alarmIndex is 0 or 3;
    if(!alarm.Enabled)continue;
    alarm.Actions.Add(new(){Code="ALARME_"+equipment.Replace('-','_'),Description=$"Sinalizar alarme em {equipment} — DEMONSTRAÇÃO"});
    if(alarmIndex==0)alarm.Actions.Add(new(){Code="PARAR_"+equipment.Replace('-','_'),Description=$"Parar {equipment} — DEMONSTRAÇÃO"});
    if(sequence%2==0)alarm.Actions.Add(new(){Code="FECHAR_XV_"+equipment[2..],Description=$"Fechar válvula de bloqueio de {equipment} — DEMONSTRAÇÃO"});
   }
   SimplePortalService.Validate(instrument);
   if(AlarmPresets.SuggestedUnit(instrument.Tag)!=instrument.Unit)throw new InvalidOperationException("Unit/tag mismatch.");
   instrument.Version=1;records.Add(instrument);
  }
 }
 if(records.Count!=1000||records.Select(r=>r.Tag).Distinct().Count()!=1000)throw new InvalidOperationException("Dataset must contain 1000 distinct instrument tags.");
 var tags=records.Select(r=>r.Tag).ToArray();
 var conflicts=await(await tx.RunAsync("MATCH (i:PortalInstrument) WHERE i.tag IN $tags RETURN i.tag AS tag LIMIT 1",new{tags})).ToListAsync();
 if(conflicts.Count>0)throw new InvalidOperationException("Existing tag conflict. No data was changed.");
 var units=codes.Select(code=>new PortalUnit{Code=code,Name=$"Unidade {code[2..]} — DEMONSTRAÇÃO",Version=1}).Select(u=>new{code=u.Code,payload=PortalJson.Serialize(u)}).ToArray();
 await(await tx.RunAsync("UNWIND $rows AS row CREATE (:PortalUnit {code:row.code,payload:row.payload,seedBatch:$batch})",new{rows=units,batch})).ConsumeAsync();
 var instruments=records.Select(r=>new{id=r.Id.ToString(),tag=r.Tag,name=r.Name,unit=r.Unit,equipment=r.Equipment,payload=PortalJson.Serialize(r)}).ToArray();
 await(await tx.RunAsync("UNWIND $rows AS row MATCH (u:PortalUnit {code:row.unit}) CREATE (i:PortalInstrument {id:row.id,tag:row.tag,name:row.name,unit:row.unit,equipment:row.equipment,payload:row.payload,seedBatch:$batch}) CREATE (i)-[:BELONGS_TO]->(u)",new{rows=instruments,batch})).ConsumeAsync();
 var causes=records.SelectMany(r=>r.Alarms.Where(a=>a.Enabled).Select(a=>new{id=r.Id+":"+a.Code,instrument=r.Id.ToString(),code=a.Code,name=a.Description})).ToArray();
 await(await tx.RunAsync("UNWIND $rows AS row MATCH (i:PortalInstrument {id:row.instrument}) CREATE (c:PortalCause {id:row.id,code:row.code,name:row.name,seedBatch:$batch}) CREATE (i)-[:HAS_CAUSE]->(c)",new{rows=causes,batch})).ConsumeAsync();
 var effects=records.SelectMany(r=>r.Connections).DistinctBy(r=>r.EffectCode).Select(e=>new{code=e.EffectCode,name=e.EffectDescription}).ToArray();
 var effectConflicts=await(await tx.RunAsync("MATCH (e:PortalEffect) WHERE e.code IN $codes RETURN e.code AS code LIMIT 1",new{codes=effects.Select(e=>e.code).ToArray()})).ToListAsync();
 if(effectConflicts.Count>0)throw new InvalidOperationException("Existing action conflict. Transaction rolled back.");
 await(await tx.RunAsync("UNWIND $rows AS row CREATE (:PortalEffect {code:row.code,name:row.name,seedBatch:$batch})",new{rows=effects,batch})).ConsumeAsync();
 var links=records.SelectMany(r=>r.Connections.Select(c=>new{cause=r.Id+":"+c.CauseCode,effect=c.EffectCode})).ToArray();
 await(await tx.RunAsync("UNWIND $rows AS row MATCH (c:PortalCause {id:row.cause}),(e:PortalEffect {code:row.effect}) CREATE (c)-[:CAUSES]->(e)",new{rows=links})).ConsumeAsync();
 var audit=records.Select(r=>new{id=StableId(batch+"audit"+r.Tag).ToString(),entity=r.Id.ToString(),at=DateTimeOffset.UtcNow.ToString("O"),payload=PortalJson.Serialize(new AuditRecord(StableId(batch+"audit"+r.Tag),DateTimeOffset.UtcNow,"seed-local","Carga de demonstração",r.Id,"",PortalJson.Serialize(r),"1000 instrumentos fictícios solicitados pelo usuário"))}).ToArray();
 await(await tx.RunAsync("UNWIND $rows AS row CREATE (:AuditEvent {id:row.id,entityId:row.entity,at:row.at,payload:row.payload,seedBatch:$batch})",new{rows=audit,batch})).ConsumeAsync();
 return records.Count;
},o=>o.WithTimeout(TimeSpan.FromMinutes(2)));

var store=new InstrumentPortal.Infrastructure.SimplePortalStore(driver);
var savedUnits=(await store.Units(default)).Where(u=>u.Name.EndsWith("— DEMONSTRAÇÃO")).ToList();
var count=(await(await session.RunAsync("MATCH (i:PortalInstrument {seedBatch:$batch}) RETURN count(i) AS total",new{batch})).SingleAsync())["total"].As<long>();
if(count!=1000)throw new InvalidOperationException("Final count did not match 1000.");
var allRecords=new List<PortalRecord>();
foreach(var unit in savedUnits){
 var first=await store.Search(unit.Code,1,default);
 for(var page=1;page<=Math.Ceiling(first.Total/20d);page++)allRecords.AddRange((page==1?first:await store.Search(unit.Code,page,default)).Items.Where(r=>r.Name.EndsWith("— DEMONSTRAÇÃO")));
}
foreach(var record in allRecords){SimplePortalService.Validate(record);if(AlarmPresets.SuggestedUnit(record.Tag)!=record.Unit)throw new InvalidOperationException("Invalid saved unit.");}
if(allRecords.Count!=1000)throw new InvalidOperationException("Search pagination did not return 1000 instruments.");
var matrices=new List<object>();
foreach(var unit in savedUnits){var matrix=await store.Matrix(new(Unit:unit.Code),default);if(matrix.Causes.Count!=200)throw new InvalidOperationException("Unexpected unit matrix size.");matrices.Add(new{unit=unit.Code,causes=matrix.Causes.Count,effects=matrix.Effects.Count,relations=matrix.Cells.Count});}
var after=(await(await session.RunAsync("MATCH (i:PortalInstrument) RETURN count(i) AS total")).SingleAsync())["total"].As<long>();
var report=new{dataset=batch,added,totalInstruments=after,previousInstruments=before,units=savedUnits.Select(u=>u.Code),instruments=count,alarmDefinitions=allRecords.Sum(r=>r.Alarms.Count),enabledAlarms=allRecords.Sum(r=>r.Alarms.Count(a=>a.Enabled)),relations=allRecords.Sum(r=>r.Connections.Count),equipmentCount=allRecords.Select(r=>r.Equipment).Distinct().Count(),matrices,createdAt=DateTimeOffset.UtcNow};
var directory=Path.Combine(root,"artifacts","seed");Directory.CreateDirectory(directory);
await File.WriteAllTextAsync(Path.Combine(directory,"demo-1000-report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
static Guid StableId(string text)=>new(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0,16));
