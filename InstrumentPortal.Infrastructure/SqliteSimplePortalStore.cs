using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;

namespace InstrumentPortal.Infrastructure;

public sealed class SqliteSimplePortalStore(SqlitePortalDatabase database):ISimplePortalStore {
 static bool Contains(string value,string query)=>value.Contains(query,StringComparison.OrdinalIgnoreCase);
 static void Limit(int count,int max,string message){if(count>max)throw new ValidationException(message);}

 public Task<PortalSearchResult> Search(string query,int page,CancellationToken ct)=>database.Read(async tx=>{
  var records=(await tx.List<PortalRecord>("record")).Where(r=>Contains(r.Tag,query)||Contains(r.Name,query)||Contains(r.Unit,query)||Contains(r.Equipment,query)).OrderBy(r=>r.Tag,StringComparer.Ordinal).ToList();
  return new PortalSearchResult(records.Skip((page-1)*20).Take(20).ToList(),records.Count,page);
 },ct);
 public Task<PortalRecord> Get(Guid id,CancellationToken ct)=>database.Read(async tx=>await tx.Get<PortalRecord>("record",id.ToString())??throw new KeyNotFoundException("Cadastro não encontrado."),ct);
 public Task<List<PortalUnit>> Units(CancellationToken ct)=>database.Read(async tx=>{
  var units=await tx.List<PortalUnit>("unit");Limit(units.Count,1000,"A lista excede 1000 unidades.");return units.OrderBy(u=>u.Code,StringComparer.Ordinal).ToList();
 },ct);
 public Task<PortalUnit> SaveUnit(PortalUnit unit,CancellationToken ct)=>database.Write(async tx=>{
  var previous=await tx.Get<PortalUnit>("unit",unit.Code);
  if((previous?.Version??0)!=unit.Version)throw new ConflictException("Unidade já cadastrada ou alterada. Atualize a lista para editar.");
  var saved=PortalJson.Clone(unit);saved.Version++;
  await tx.Put("unit",saved.Code,saved,saved.Code);return saved;
 },ct);
 public Task<List<PortalEquipment>> Equipment(CancellationToken ct)=>database.Read(async tx=>{
  var equipment=await tx.List<PortalEquipment>("equipment");Limit(equipment.Count,1000,"A lista excede 1000 equipamentos.");return equipment.OrderBy(e=>e.Code,StringComparer.Ordinal).ToList();
 },ct);
 public Task<PortalEquipment> SaveEquipment(PortalEquipment equipment,CancellationToken ct)=>database.Write(async tx=>{
  var previous=await tx.Get<PortalEquipment>("equipment",equipment.Code);
  if((previous?.Version??0)!=equipment.Version)throw new ConflictException("Equipamento já cadastrado ou alterado. Atualize a lista para editar.");
  if(await tx.Get<PortalUnit>("unit",equipment.Unit) is null)throw new ValidationException("Selecione uma unidade cadastrada.");
  if((await tx.List<PortalRecord>("record")).Any(r=>r.Equipment==equipment.Code&&r.Unit!=equipment.Unit))throw new ValidationException("Existem instrumentos de outra unidade usando este código. Ajuste os instrumentos antes de cadastrar ou mover o equipamento.");
  if(previous is null&&(await tx.List<PortalEquipment>("equipment")).Count>=1000)throw new ValidationException("O catálogo atingiu 1000 equipamentos.");
  var saved=PortalJson.Clone(equipment);saved.Version++;
  await tx.Put("equipment",saved.Code,saved,saved.Code);return saved;
 },ct);
 public Task<ActionCatalog> ActionCatalog(CancellationToken ct)=>database.Read(async tx=>{
  var options=await tx.List<ActionOption>("option");Limit(options.Count,1000,"O catálogo excede 1000 opções.");
  var defaults=InstrumentPortal.Shared.ActionCatalog.Defaults();
  List<string> Names(string kind)=>options.Where(o=>o.Kind==kind).Select(o=>o.Name).OrderBy(n=>n,StringComparer.Ordinal).ToList();
  return new ActionCatalog(defaults.Types.Concat(Names("type")).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),defaults.Actions.Concat(Names("action")).Distinct(StringComparer.OrdinalIgnoreCase).ToList()){DocumentTypes=Names("document-type").Distinct(StringComparer.OrdinalIgnoreCase).ToList()};
 },ct);
 public Task<ActionOption> AddActionOption(ActionOption option,CancellationToken ct)=>database.Write(async tx=>{
  var options=await tx.List<ActionOption>("option");var defaults=InstrumentPortal.Shared.ActionCatalog.Defaults();
  var initial=option.Kind=="type"?defaults.Types:option.Kind=="action"?defaults.Actions:defaults.DocumentTypes;
  if(initial.Contains(option.Name,StringComparer.OrdinalIgnoreCase)||options.Any(o=>o.Kind==option.Kind&&o.Name.Equals(option.Name,StringComparison.OrdinalIgnoreCase)))throw new ConflictException("Esta opção já está cadastrada.");
  if(options.Count>=1000)throw new ValidationException("O catálogo atingiu o limite de 1000 opções.");
  var key=option.Kind+":"+option.Name.ToLowerInvariant();await tx.Put("option",key,option,key);return option;
 },ct);

 public Task<PortalRecord> Save(PortalRecord record,string actor,CancellationToken ct)=>database.Write(async tx=>{
  var all=await tx.List<PortalRecord>("record");var previous=all.SingleOrDefault(r=>r.Id==record.Id);
  if(all.Any(r=>r.Id!=record.Id&&AlarmPresets.NormalizeTag(r.Tag)==record.Tag))throw new ValidationException("Esta TAG já está cadastrada. Abra o cadastro pela busca para editar.");
  if((previous?.Version??0)!=record.Version)throw new ConflictException("O cadastro foi alterado. Abra novamente antes de salvar.");
  foreach(var effect in record.Connections.DistinctBy(e=>e.EffectCode)) {
   if(all.Where(r=>r.Id!=record.Id).SelectMany(r=>r.Connections).Any(e=>e.EffectCode==effect.EffectCode&&e.EffectDescription!=effect.EffectDescription))throw new ValidationException($"A ação {effect.Equipment} {effect.ActionType} {effect.Operation} já possui outra descrição. Use a descrição existente para esse equipamento, tipo e ação.");
  }
  if(await tx.Get<PortalUnit>("unit",record.Unit) is null)throw new ValidationException("Selecione uma unidade cadastrada. Cadastre a unidade antes de salvar o instrumento.");
  if(record.Equipment.Length>0&&await tx.Get<PortalEquipment>("equipment",record.Equipment) is {} equipment&&equipment.Unit!=record.Unit)throw new ValidationException("O equipamento selecionado pertence a outra unidade.");
  var saved=PortalJson.Clone(record);saved.Version++;
  if(previous is not null)AlarmPresets.Migrate(previous);
  foreach(var alarm in saved.Alarms) {
   var prior=previous?.Alarms.FirstOrDefault(a=>a.Id==alarm.Id)??previous?.Alarms.FirstOrDefault(a=>a.Code==alarm.Code);
   alarm.GraphId=prior is null?saved.Id+":"+alarm.Id:prior.GraphId.Length>0?prior.GraphId:saved.Id+":"+prior.Code;
  }
  await tx.Put("record",saved.Id.ToString(),saved,saved.Tag);
  foreach(var action in saved.Alarms.Where(a=>a.Enabled).SelectMany(a=>a.Actions).DistinctBy(a=>a.Identity))await tx.Put("effect",action.Identity,new SimpleMatrixEffect(action.Identity,action.Description,action.Code,action.ActionType,action.Operation));
  var audit=new AuditRecord(Guid.NewGuid(),DateTimeOffset.UtcNow,actor,"Salvar cadastro",saved.Id,previous is null?"":PortalJson.Serialize(previous),PortalJson.Serialize(saved),"Cadastro de causa e efeito");
  await tx.Put("audit",audit.Id.ToString(),audit);return saved;
 },ct);

 public Task<SimpleMatrix> Matrix(MatrixSearch search,CancellationToken ct)=>database.Read(async tx=>{
  var causes=new List<SimpleMatrixCause>();var effects=new Dictionary<string,SimpleMatrixEffect>(StringComparer.Ordinal);var cells=new List<SimpleMatrixCell>();var relationRows=0;
  var metadata=(await tx.List<SimpleMatrixEffect>("effect")).ToDictionary(e=>e.Code,StringComparer.Ordinal);
  foreach(var record in (await tx.List<PortalRecord>("record")).Where(r=>Contains(r.Unit,search.Unit)&&Contains(r.Equipment,search.Equipment)&&Contains(r.Tag,search.Tag))) {
   ct.ThrowIfCancellationRequested();AlarmPresets.Migrate(record);
   foreach(var alarm in record.Alarms.Where(a=>a.Enabled)) {
    relationRows+=Math.Max(1,alarm.Actions.Count);
    if(relationRows>20000)throw new ValidationException("A consulta possui mais de 20000 relações. Filtre por unidade, equipamento ou TAG.");
    var id=alarm.GraphId.Length>0?alarm.GraphId:record.Id+":"+alarm.Code;
    causes.Add(new(id,alarm.Code,alarm.Description,record.Tag,record.Unit,record.Equipment));
    foreach(var action in alarm.Actions) {
     effects.TryAdd(action.Identity,metadata.GetValueOrDefault(action.Identity)??new(action.Identity,action.Description,action.Code,action.ActionType,action.Operation));cells.Add(new(id,action.Identity));
    }
   }
  }
  if(causes.Count>1000||effects.Count>1000)throw new ValidationException("Filtre a consulta para até 1000 causas e 1000 ações.");
  return new SimpleMatrix(causes.OrderBy(c=>c.Code,StringComparer.Ordinal).ThenBy(c=>c.Id,StringComparer.Ordinal).ToList(),effects.Values.OrderBy(e=>e.Code,StringComparer.Ordinal).ToList(),cells.Distinct().ToList());
 },ct);
}
