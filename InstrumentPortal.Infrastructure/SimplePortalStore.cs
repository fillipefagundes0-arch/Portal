using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
using Neo4j.Driver;
namespace InstrumentPortal.Infrastructure;

public sealed class SimplePortalStore(IDriver driver,string database="neo4j"):ISimplePortalStore {
 const string Scope="($q='' OR toLower(i.tag) CONTAINS $q OR toLower(i.name) CONTAINS $q OR toLower(i.unit) CONTAINS $q OR toLower(i.equipment) CONTAINS $q)";
 static PortalRecord Record(INode n)=>PortalJson.Deserialize<PortalRecord>(n["payload"].As<string>());
 async Task<T> Read<T>(Func<IAsyncQueryRunner,Task<T>> action,CancellationToken ct) {
  ct.ThrowIfCancellationRequested();await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  return await session.ExecuteReadAsync(tx=>action(tx),o=>o.WithTimeout(TimeSpan.FromSeconds(15)));
 }
 public Task<PortalSearchResult> Search(string query,int page,CancellationToken ct)=>Read(async tx=>{
  var args=new{q=query.ToLowerInvariant(),skip=(page-1)*20};
  var count=await(await tx.RunAsync($"MATCH (i:PortalInstrument) WHERE {Scope} RETURN count(i) AS total",args)).SingleAsync();
  var rows=await(await tx.RunAsync($"MATCH (i:PortalInstrument) WHERE {Scope} RETURN i ORDER BY i.tag SKIP $skip LIMIT 20",args)).ToListAsync(ct);
  return new PortalSearchResult(rows.Select(r=>Record(r["i"].As<INode>())).ToList(),count["total"].As<long>(),page);
 },ct);
 public Task<PortalRecord> Get(Guid id,CancellationToken ct)=>Read(async tx=>{
  var rows=await(await tx.RunAsync("MATCH (i:PortalInstrument {id:$id}) RETURN i",new{id=id.ToString()})).ToListAsync(ct);
  return rows.Count==0?throw new KeyNotFoundException("Cadastro não encontrado."):Record(rows[0]["i"].As<INode>());
 },ct);
 public Task<List<PortalUnit>> Units(CancellationToken ct)=>Read(async tx=>{
  var rows=await(await tx.RunAsync("MATCH (u:PortalUnit) RETURN u ORDER BY u.code LIMIT 1001")).ToListAsync(ct);
  if(rows.Count>1000)throw new ValidationException("A lista excede 1000 unidades.");
  return rows.Select(r=>PortalJson.Deserialize<PortalUnit>(r["u"].As<INode>()["payload"].As<string>())).ToList();
 },ct);
 public async Task<PortalUnit> SaveUnit(PortalUnit unit,CancellationToken ct) {
  await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  return await session.ExecuteWriteAsync(async tx=>{
   await(await tx.RunAsync("MERGE (l:GraphLock {key:'simple-portal'}) SET l.version=coalesce(l.version,0)+1")).ConsumeAsync();
   var rows=await(await tx.RunAsync("MATCH (u:PortalUnit {code:$code}) RETURN u.payload AS payload",new{code=unit.Code})).ToListAsync(ct);
   var previous=rows.Count==0?null:PortalJson.Deserialize<PortalUnit>(rows[0]["payload"].As<string>());
   if((previous?.Version??0)!=unit.Version)throw new ConflictException("Unidade já cadastrada ou alterada. Atualize a lista para editar.");
   var saved=PortalJson.Clone(unit);saved.Version++;
   await(await tx.RunAsync("MERGE (u:PortalUnit {code:$code}) SET u.payload=$payload",new{code=saved.Code,payload=PortalJson.Serialize(saved)})).ConsumeAsync();return saved;
  },o=>o.WithTimeout(TimeSpan.FromSeconds(15)));
 }
 public Task<List<PortalEquipment>> Equipment(CancellationToken ct)=>Read(async tx=>{
  var rows=await(await tx.RunAsync("MATCH (e:PortalEquipment) RETURN e.payload AS payload ORDER BY e.code LIMIT 1001")).ToListAsync(ct);
  if(rows.Count>1000)throw new ValidationException("A lista excede 1000 equipamentos.");
  return rows.Select(r=>PortalJson.Deserialize<PortalEquipment>(r["payload"].As<string>())).ToList();
 },ct);
 public async Task<PortalEquipment> SaveEquipment(PortalEquipment equipment,CancellationToken ct){
  await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  return await session.ExecuteWriteAsync(async tx=>{
   await(await tx.RunAsync("MERGE (l:GraphLock {key:'simple-portal'}) SET l.version=coalesce(l.version,0)+1")).ConsumeAsync();
   var rows=await(await tx.RunAsync("MATCH (e:PortalEquipment {code:$code}) RETURN e.payload AS payload",new{code=equipment.Code})).ToListAsync(ct);
   var previous=rows.Count==0?null:PortalJson.Deserialize<PortalEquipment>(rows[0]["payload"].As<string>());
   if((previous?.Version??0)!=equipment.Version)throw new ConflictException("Equipamento já cadastrado ou alterado. Atualize a lista para editar.");
   var unit=await(await tx.RunAsync("MATCH (u:PortalUnit {code:$code}) RETURN count(u) AS total",new{code=equipment.Unit})).SingleAsync();
   if(unit["total"].As<long>()!=1)throw new ValidationException("Selecione uma unidade cadastrada.");
   var used=await(await tx.RunAsync("MATCH (i:PortalInstrument {equipment:$code}) WHERE i.unit<>$unit RETURN count(i) AS total",new{code=equipment.Code,unit=equipment.Unit})).SingleAsync();
   if(used["total"].As<long>()>0)throw new ValidationException("Existem instrumentos de outra unidade usando este código. Ajuste os instrumentos antes de cadastrar ou mover o equipamento.");
   var count=await(await tx.RunAsync("MATCH (e:PortalEquipment) RETURN count(e) AS total")).SingleAsync();
   if(previous is null&&count["total"].As<long>()>=1000)throw new ValidationException("O catálogo atingiu 1000 equipamentos.");
   var saved=PortalJson.Clone(equipment);saved.Version++;
   await(await tx.RunAsync("MERGE (e:PortalEquipment {code:$code}) SET e.unit=$unit,e.payload=$payload",new{code=saved.Code,unit=saved.Unit,payload=PortalJson.Serialize(saved)})).ConsumeAsync();return saved;
  },o=>o.WithTimeout(TimeSpan.FromSeconds(15)));
 }
 public Task<ActionCatalog> ActionCatalog(CancellationToken ct)=>Read(async tx=>{
  var rows=await(await tx.RunAsync("MATCH (o:PortalActionOption) RETURN o.kind AS kind,o.name AS name ORDER BY o.name LIMIT 1001")).ToListAsync(ct);
  if(rows.Count>1000)throw new ValidationException("O catálogo excede 1000 opções.");
  var defaults=InstrumentPortal.Shared.ActionCatalog.Defaults();
  return new ActionCatalog(defaults.Types.Concat(rows.Where(r=>r["kind"].As<string>()=="type").Select(r=>r["name"].As<string>())).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),defaults.Actions.Concat(rows.Where(r=>r["kind"].As<string>()=="action").Select(r=>r["name"].As<string>())).Distinct(StringComparer.OrdinalIgnoreCase).ToList()){DocumentTypes=rows.Where(r=>r["kind"].As<string>()=="document-type").Select(r=>r["name"].As<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList()};
 },ct);
 public async Task<ActionOption> AddActionOption(ActionOption option,CancellationToken ct){
  await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  return await session.ExecuteWriteAsync(async tx=>{
   await(await tx.RunAsync("MERGE (l:GraphLock {key:'simple-portal'}) SET l.version=coalesce(l.version,0)+1")).ConsumeAsync();
   var defaults=InstrumentPortal.Shared.ActionCatalog.Defaults();
   if((option.Kind=="type"?defaults.Types:option.Kind=="action"?defaults.Actions:defaults.DocumentTypes).Contains(option.Name,StringComparer.OrdinalIgnoreCase))throw new ConflictException("Esta opção já está cadastrada.");
   var key=option.Name.ToLowerInvariant();
   var found=await(await tx.RunAsync("MATCH (o:PortalActionOption {kind:$kind,key:$key}) RETURN count(o) AS total",new{kind=option.Kind,key})).SingleAsync();
   if(found["total"].As<long>()>0)throw new ConflictException("Esta opção já está cadastrada.");
   var total=await(await tx.RunAsync("MATCH (o:PortalActionOption) RETURN count(o) AS total")).SingleAsync();
   if(total["total"].As<long>()>=1000)throw new ValidationException("O catálogo atingiu o limite de 1000 opções.");
   await(await tx.RunAsync("CREATE (:PortalActionOption {kind:$kind,key:$key,name:$name})",new{kind=option.Kind,key,name=option.Name})).ConsumeAsync();
   return option;
  },o=>o.WithTimeout(TimeSpan.FromSeconds(15)));
 }
 public async Task<PortalRecord> Save(PortalRecord record,string actor,CancellationToken ct) {
  await using var session=driver.AsyncSession(o=>o.WithDatabase(database));
  return await session.ExecuteWriteAsync(async tx=>{
   ct.ThrowIfCancellationRequested();
   await(await tx.RunAsync("MERGE (l:GraphLock {key:'simple-portal'}) SET l.version=coalesce(l.version,0)+1")).ConsumeAsync();
   var existing=await(await tx.RunAsync("MATCH (i:PortalInstrument) WHERE i.id=$id OR replace(i.tag,'-','_')=$tag OR i.tag=$compactTag RETURN i",new{id=record.Id.ToString(),tag=record.Tag,compactTag=record.Tag.Replace("_","")})).ToListAsync(ct);
   var previous=existing.Select(r=>Record(r["i"].As<INode>())).SingleOrDefault(r=>r.Id==record.Id);
   if(existing.Any(r=>r["i"].As<INode>()["id"].As<string>()!=record.Id.ToString()))throw new ValidationException("Esta TAG já está cadastrada. Abra o cadastro pela busca para editar.");
   if((previous?.Version??0)!=record.Version)throw new ConflictException("O cadastro foi alterado. Abra novamente antes de salvar.");
   foreach(var effect in record.Connections.DistinctBy(r=>r.EffectCode)) {
    var conflicts=await(await tx.RunAsync("MATCH (other:PortalInstrument)-[:HAS_CAUSE]->(:PortalCause)-[:CAUSES]->(e:PortalEffect {code:$code}) WHERE other.id<>$id AND e.name<>$name RETURN count(e) AS total",new{code=effect.EffectCode,id=record.Id.ToString(),name=effect.EffectDescription})).SingleAsync();
    if(conflicts["total"].As<long>()>0)throw new ValidationException($"A ação {effect.Equipment} {effect.ActionType} {effect.Operation} já possui outra descrição. Use a descrição existente para esse equipamento, tipo e ação.");
   }
   var unitExists=await(await tx.RunAsync("MATCH (u:PortalUnit {code:$code}) RETURN count(u) AS total",new{code=record.Unit})).SingleAsync();
   if(unitExists["total"].As<long>()!=1)throw new ValidationException("Selecione uma unidade cadastrada. Cadastre a unidade antes de salvar o instrumento.");
   if(record.Equipment.Length>0){
    var wrongUnit=await(await tx.RunAsync("MATCH (e:PortalEquipment {code:$code}) WHERE e.unit<>$unit RETURN count(e) AS total",new{code=record.Equipment,unit=record.Unit})).SingleAsync();
    if(wrongUnit["total"].As<long>()>0)throw new ValidationException("O equipamento selecionado pertence a outra unidade.");
   }
   var saved=PortalJson.Clone(record);saved.Version++;
   if(previous is not null)AlarmPresets.Migrate(previous);
   foreach(var alarm in saved.Alarms){var prior=previous?.Alarms.FirstOrDefault(a=>a.Id==alarm.Id)??previous?.Alarms.FirstOrDefault(a=>a.Code==alarm.Code);alarm.GraphId=prior is null?saved.Id+":"+alarm.Id:prior.GraphId.Length>0?prior.GraphId:saved.Id+":"+prior.Code;}
   var causeIds=saved.Alarms.Where(a=>a.Enabled).Select(a=>a.GraphId).ToArray();
   await(await tx.RunAsync("MATCH (i:PortalInstrument {id:$id})-[:HAS_CAUSE]->(c:PortalCause) WHERE NOT c.id IN $keep DETACH DELETE c",new{id=saved.Id.ToString(),keep=causeIds})).ConsumeAsync();
   await(await tx.RunAsync("MERGE (i:PortalInstrument {id:$id}) SET i.tag=$tag,i.name=$name,i.unit=$unit,i.equipment=$equipment,i.location=$location,i.payload=$payload",new{id=saved.Id.ToString(),tag=saved.Tag,name=saved.Name,unit=saved.Unit,equipment=saved.Equipment,location=saved.LocationCode,payload=PortalJson.Serialize(saved)})).ConsumeAsync();
   await(await tx.RunAsync("MATCH (i:PortalInstrument {id:$id})-[r:BELONGS_TO]->(u:PortalUnit) WHERE u.code<>$unit DELETE r",new{id=saved.Id.ToString(),unit=saved.Unit})).ConsumeAsync();
   await(await tx.RunAsync("MATCH (i:PortalInstrument {id:$id}), (u:PortalUnit {code:$code}) MERGE (i)-[:BELONGS_TO]->(u)",new{id=saved.Id.ToString(),code=saved.Unit})).ConsumeAsync();
   foreach(var cause in saved.Alarms.Where(a=>a.Enabled)) {
    var causeId=cause.GraphId;
    await(await tx.RunAsync("MATCH (i:PortalInstrument {id:$instrument}) MERGE (c:PortalCause {id:$id}) SET c.code=$code,c.name=$name MERGE (i)-[:HAS_CAUSE]->(c)",new{instrument=saved.Id.ToString(),id=causeId,code=cause.Code,name=cause.Description})).ConsumeAsync();
    await(await tx.RunAsync("MATCH (c:PortalCause {id:$id})-[r:CAUSES]->(e:PortalEffect) WHERE NOT e.code IN $keep DELETE r",new{id=causeId,keep=cause.Actions.Select(e=>e.Identity).ToArray()})).ConsumeAsync();
    foreach(var effect in cause.Actions)await(await tx.RunAsync("MATCH (c:PortalCause {id:$cause}) MERGE (e:PortalEffect {code:$code}) SET e.name=$name,e.equipment=$equipment,e.actionType=$actionType,e.operation=$operation MERGE (c)-[:CAUSES]->(e)",new{cause=causeId,code=effect.Identity,name=effect.Description,equipment=effect.Code,actionType=effect.ActionType,operation=effect.Operation})).ConsumeAsync();
   }
   var priorEffects=previous?.Connections.Select(e=>e.EffectCode).Distinct().ToArray()??[];
   await(await tx.RunAsync("MATCH (e:PortalEffect) WHERE e.code IN $prior AND NOT ()-[:CAUSES]->(e) DELETE e",new{prior=priorEffects})).ConsumeAsync();
   await(await tx.RunAsync("CREATE (:AuditEvent {id:$id,entityId:$entity,at:$at,payload:$payload})",new{id=Guid.NewGuid().ToString(),entity=saved.Id.ToString(),at=DateTimeOffset.UtcNow.ToString("O"),payload=PortalJson.Serialize(new AuditRecord(Guid.NewGuid(),DateTimeOffset.UtcNow,actor,"Salvar cadastro",saved.Id,previous is null?"":PortalJson.Serialize(previous),PortalJson.Serialize(saved),"Cadastro de causa e efeito"))})).ConsumeAsync();
   return saved;
  },o=>o.WithTimeout(TimeSpan.FromSeconds(30)));
 }
 public Task<SimpleMatrix> Matrix(MatrixSearch search,CancellationToken ct)=>Read(async tx=>{
  var rows=await(await tx.RunAsync($"MATCH (i:PortalInstrument)-[:HAS_CAUSE]->(c:PortalCause) WHERE ($unit='' OR toLower(i.unit) CONTAINS $unit) AND ($equipment='' OR toLower(i.equipment) CONTAINS $equipment) AND ($tag='' OR toLower(i.tag) CONTAINS $tag) OPTIONAL MATCH (c)-[:CAUSES]->(e:PortalEffect) RETURN i.tag AS tag,i.unit AS unit,i.equipment AS equipment,c.id AS id,c.code AS code,c.name AS name,e.code AS effect,e.name AS action,coalesce(e.equipment,'') AS affected,coalesce(e.actionType,'') AS actionType,coalesce(e.operation,'') AS operation ORDER BY code,effect LIMIT 20001",new{unit=search.Unit.ToLowerInvariant(),equipment=search.Equipment.ToLowerInvariant(),tag=search.Tag.ToLowerInvariant()})).ToListAsync(ct);
  if(rows.Count>20000)throw new ValidationException("A consulta possui mais de 20000 relações. Filtre por unidade, equipamento ou TAG.");
  if(rows.Select(r=>r["id"].As<string>()).Distinct().Count()>1000 || rows.Where(r=>r["effect"] is not null).Select(r=>r["effect"].As<string>()).Distinct().Count()>1000)throw new ValidationException("Filtre a consulta para até 1000 causas e 1000 ações.");
  return new SimpleMatrix(rows.DistinctBy(r=>r["id"].As<string>()).Select(r=>new SimpleMatrixCause(r["id"].As<string>(),r["code"].As<string>(),r["name"].As<string>(),r["tag"].As<string>(),r["unit"].As<string>(),r["equipment"].As<string>())).ToList(),rows.Where(r=>r["effect"] is not null).DistinctBy(r=>r["effect"].As<string>()).Select(r=>new SimpleMatrixEffect(r["effect"].As<string>(),r["action"].As<string>(),r["affected"].As<string>(),r["actionType"].As<string>(),r["operation"].As<string>())).ToList(),rows.Where(r=>r["effect"] is not null).Select(r=>new SimpleMatrixCell(r["id"].As<string>(),r["effect"].As<string>())).ToList());
 },ct);
}

