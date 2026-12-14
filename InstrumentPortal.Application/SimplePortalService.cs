using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public interface ISimplePortalStore {
 Task<PortalSearchResult> Search(string query,int page,CancellationToken ct);
 Task<PortalRecord> Get(Guid id,CancellationToken ct);
 Task<PortalRecord> Save(PortalRecord record,string actor,CancellationToken ct);
 Task<SimpleMatrix> Matrix(MatrixSearch search,CancellationToken ct);
 Task<List<PortalUnit>> Units(CancellationToken ct);
 Task<PortalUnit> SaveUnit(PortalUnit unit,CancellationToken ct);
 Task<ActionCatalog> ActionCatalog(CancellationToken ct);
 Task<ActionOption> AddActionOption(ActionOption option,CancellationToken ct);
 Task<List<PortalEquipment>> Equipment(CancellationToken ct);
 Task<PortalEquipment> SaveEquipment(PortalEquipment equipment,CancellationToken ct);
}
public sealed class SimplePortalService(ISimplePortalStore store) {
 public Task<PortalSearchResult> Search(string? query,int page=1,CancellationToken ct=default) {
  if(page<1 || (query?.Length??0)>200)throw new ValidationException("Busca inválida.");
  return store.Search(query?.Trim()??"",page,ct);
 }
 public Task<PortalRecord> Get(Guid id,CancellationToken ct=default)=>store.Get(id,ct);
 public async Task<SimpleMatrix> Matrix(MatrixSearch search,CancellationToken ct=default) {
  var filter=search with {Unit=search.Unit?.Trim()??"",Equipment=search.Equipment?.Trim()??"",Tag=AlarmPresets.NormalizeTag(search.Tag),CauseQuery=search.CauseQuery?.Trim()??"",EffectQuery=search.EffectQuery?.Trim()??""};
  if(filter.Unit.Length==0&&filter.Equipment.Length==0&&filter.Tag.Length==0)throw new ValidationException("Preencha unidade, equipamento ou TAG para consultar causa e efeito.");
  if(new[]{filter.Unit,filter.Equipment,filter.Tag,filter.CauseQuery,filter.EffectQuery}.Any(value=>value.Length>200))throw new ValidationException("Use até 200 caracteres por filtro.");
  return MatrixProjection.Filter(await store.Matrix(filter,ct),filter);
 }
 public async Task<PortalRecord> Save(PortalRecord record,CurrentUser actor,CancellationToken ct=default) {
  EngineeringRules.Require(actor,PortalRole.Engineer);
  Validate(record);
  if(record.Alarms.Any(a=>a.Enabled&&a.Actions.Any(e=>e.ActionType.Length>0||e.Operation.Length>0))){
   var catalog=await store.ActionCatalog(ct);
   foreach(var action in record.Alarms.Where(a=>a.Enabled).SelectMany(a=>a.Actions)){
    if(action.ActionType.Length==0&&action.Operation.Length==0)continue;
    action.ActionType=catalog.Types.FirstOrDefault(n=>n.Equals(action.ActionType,StringComparison.OrdinalIgnoreCase))??throw new ValidationException("Cadastre o tipo de ação antes de utilizá-lo.");
    if(!action.IsAlarm)action.Operation=catalog.Actions.FirstOrDefault(n=>n.Equals(action.Operation,StringComparison.OrdinalIgnoreCase))??throw new ValidationException("Cadastre a ação antes de utilizá-la.");
   }
   Validate(record);
  }
  if(record.DocumentType.Length>0){var documents=await store.ActionCatalog(ct);record.DocumentType=documents.DocumentTypes.FirstOrDefault(n=>n.Equals(record.DocumentType,StringComparison.OrdinalIgnoreCase))??throw new ValidationException("Cadastre o tipo de documento antes de utilizá-lo.");}
  var documentCatalog=await store.ActionCatalog(ct);
  if(record.Documents.Any(d=>d.ImportedLegacy)){
   if(record.Version==0)throw new ValidationException("Documento anterior sem cadastro de origem.");
   var previous=await store.Get(record.Id,ct);
   foreach(var doc in record.Documents.Where(d=>d.ImportedLegacy))if(!previous.Documents.Any(d=>d.Id==doc.Id&&d.ImportedLegacy)&&!(doc.Id==record.Id&&(previous.DocumentNumber.Length>0||previous.DocumentType.Length>0)))throw new ValidationException("Documento anterior sem cadastro de origem.");
  }
  foreach(var doc in record.Documents)if(doc.Type.Length>0&&!documentCatalog.DocumentTypes.Contains(doc.Type,StringComparer.OrdinalIgnoreCase))throw new ValidationException("Cadastre o tipo de documento antes de utilizá-lo.");
  return await store.Save(record,actor.Login,ct);
 }
 public Task<ActionCatalog> ActionCatalog(CancellationToken ct=default)=>store.ActionCatalog(ct);
 public Task<ActionOption> AddActionOption(ActionOption option,CurrentUser actor,CancellationToken ct=default){
  EngineeringRules.Require(actor,PortalRole.Engineer);
  var kind=(option.Kind??"").Trim();var name=(option.Name??"").Trim();
  if(kind is not ("type" or "action" or "document-type")||name.Length is <1 or >100||name.Any(char.IsControl))throw new ValidationException("Selecione o cadastro e informe um nome de até 100 caracteres.");
  return store.AddActionOption(new(kind,name),ct);
 }
 public Task<List<PortalUnit>> Units(CancellationToken ct=default)=>store.Units(ct);
 public Task<List<PortalEquipment>> Equipment(CancellationToken ct=default)=>store.Equipment(ct);
 public Task<PortalEquipment> SaveEquipment(PortalEquipment equipment,CurrentUser actor,CancellationToken ct=default){
  EngineeringRules.Require(actor,PortalRole.Engineer);
  equipment.Code=(equipment.Code??"").Trim().ToUpperInvariant();equipment.Name=(equipment.Name??"").Trim();equipment.Unit=(equipment.Unit??"").Trim().ToUpperInvariant();
  if(!System.Text.RegularExpressions.Regex.IsMatch(equipment.Code,"^[A-Z0-9][A-Z0-9_./-]{0,99}$")||equipment.Name.Length is <1 or >200||equipment.Version<0)throw new ValidationException("Informe código (até 100 letras, números, sublinhado, ponto, barra ou hífen) e nome do equipamento (até 200 caracteres).");
  if(!System.Text.RegularExpressions.Regex.IsMatch(equipment.Unit,"^U-[0-9]{3}$"))throw new ValidationException("Selecione a unidade do equipamento.");
  return store.SaveEquipment(equipment,ct);
 }
 public Task<PortalUnit> SaveUnit(PortalUnit unit,CurrentUser actor,CancellationToken ct=default) {
  EngineeringRules.Require(actor,PortalRole.Engineer);
  var match=System.Text.RegularExpressions.Regex.Match((unit.Code??"").Trim().ToUpperInvariant(),"^(?:U[-_]?)?([0-9]{3})$");
  if(!match.Success)throw new ValidationException("Use o código de unidade U-211, com três dígitos.");
  unit.Code="U-"+match.Groups[1].Value;unit.Name=(unit.Name??"").Trim();
  if(unit.Name.Length is <1 or >200 || unit.Version<0)throw new ValidationException("Informe o nome da unidade (até 200 caracteres).");
  return store.SaveUnit(unit,ct);
 }
 public static void Validate(PortalRecord record) {
  static string Required(string? value,string label,int max=200) {
   if(string.IsNullOrWhiteSpace(value))throw new ValidationException($"Preencha {label}.");
   value=value.Trim();if(value.Length>max)throw new ValidationException($"{label}: máximo de {max} caracteres.");return value;
  }
  if(record.Id==Guid.Empty || record.Version<0)throw new ValidationException("Identificador inválido.");
  record.Tag=AlarmPresets.NormalizeTag(Required(record.Tag,"a TAG",100));
  if(!AlarmPresets.ValidTag(record.Tag))throw new ValidationException("Use a TAG com letras, sublinhado e número: PI_211001.");record.Name=Required(record.Name,"a descrição do instrumento",300);
  record.Unit=Required(record.Unit,"a unidade",100).ToUpperInvariant();record.Equipment=(record.Equipment??"").Trim().ToUpperInvariant();
  if(record.Equipment.Length>100)throw new ValidationException("Equipamento: máximo de 100 caracteres.");
  record.LocationCode=(record.LocationCode??"").Trim();
  if(record.LocationCode.Length>500)throw new ValidationException("Localização: máximo de 500 caracteres.");
  record.DocumentNumber=(record.DocumentNumber??"").Trim();record.DocumentType=(record.DocumentType??"").Trim();
  if(record.DocumentNumber.Length>200||record.DocumentType.Length>100)throw new ValidationException("Documento: até 200 caracteres para o número e 100 para o tipo.");
  if(record.Documents is null||record.Planning is null||record.Planning.Photos is null||record.Documents.Count>100||record.Planning.Photos.Count>30)throw new ValidationException("Use até 100 documentos e 30 fotografias.");
  if(record.Documents.Any(d=>d.Id==Guid.Empty)||record.Documents.Select(d=>d.Id).Distinct().Count()!=record.Documents.Count)throw new ValidationException("Identificador de documento inválido.");
  foreach(var d in record.Documents){if(d.ImportedLegacy){d.Number=d.Number.Trim();d.Type=d.Type.Trim();if(d.Number.Length>200||d.Type.Length>100)throw new ValidationException("Documento anterior excede o limite de caracteres.");}else{d.Number=Required(d.Number,"o número do documento",200);d.Type=Required(d.Type,"o tipo do documento",100);}if(d.Revision.Length>100||d.Description.Length>1000)throw new ValidationException("Revisão: até 100 caracteres. Descrição: até 1000.");}
  var planning=record.Planning;
  if(new[]{planning.Scaffold,planning.Shutdown,planning.OperationalRelease}.Any(v=>v is not ("Não avaliado" or "Sim" or "Não")))throw new ValidationException("Avaliação de planejamento inválida.");
  if(new[]{planning.AccessNotes,planning.MaintenanceNotes}.Any(v=>v.Length>2000)||planning.Specialty.Length>200||planning.EstimatedTime.Length>100)throw new ValidationException("Informações de planejamento excedem o limite de caracteres.");
  record.Impediment=(record.Impediment??"").Trim();
  if(record.Impediment.Length>1000)throw new ValidationException("Impedimento: máximo de 1000 caracteres.");
  if(record.Alarms is null || record.Connections is null)throw new ValidationException("Alarmes inválidos.");
  if(record.Alarms.Count==0&&record.Connections.GroupBy(r=>r.CauseCode).Any(g=>g.Select(r=>r.CauseDescription).Distinct().Count()>1))throw new ValidationException("Use a mesma descrição para cada alarme.");
  AlarmPresets.Migrate(record);
  if(record.Alarms.Any(a=>a.Id==Guid.Empty)||record.Alarms.Select(a=>a.Id).Distinct().Count()!=record.Alarms.Count)throw new ValidationException("Identificadores de alarme inválidos.");
  if(record.Alarms.Count>50 || record.Alarms.Any(a=>a.Actions is null || a.Actions.Count>50))throw new ValidationException("Use até 50 alarmes e até 50 ações por alarme.");
  foreach(var alarm in record.Alarms) {
   if(alarm.SetPointValue.Length>0){
    if(!System.Text.RegularExpressions.Regex.IsMatch(alarm.SetPointValue,@"^[+-]?(?:\d+(?:[.,]\d+)?|[.,]\d+)$")||alarm.EngineeringUnit.Length>50)throw new ValidationException($"SET-POINT de {alarm.Code}: informe valor numérico e unidade de até 50 caracteres.");
    var existing=System.Text.RegularExpressions.Regex.Match(alarm.SetPoint,@"^([+-]?(?:\d+(?:[.,]\d+)?|[.,]\d+))\s*(.*)$");
    if(!existing.Success||existing.Groups[1].Value!=alarm.SetPointValue||existing.Groups[2].Value!=alarm.EngineeringUnit)alarm.SetPoint=alarm.SetPointValue+(alarm.EngineeringUnit.Length>0?" "+alarm.EngineeringUnit:"");
   }
   alarm.SetPoint=(alarm.SetPoint??"").Trim();
   if(alarm.SetPoint.Length>100)throw new ValidationException($"SET-POINT de {alarm.Code}: máximo de 100 caracteres.");
   if(!alarm.Enabled)continue;
   alarm.SetPoint=Required(alarm.SetPoint,$"o SET-POINT do alarme {alarm.Code}",100);
   alarm.Code=AlarmPresets.NormalizeTag(Required(alarm.Code,"o código do alarme",100));
   if(!AlarmPresets.ValidTag(alarm.Code))throw new ValidationException("Use o código do alarme com sublinhado, como PAHH_211001.");alarm.Description=Required(alarm.Description,"a descrição do alarme",300);
   foreach(var action in alarm.Actions){
    action.Code=Required(action.Code,"o equipamento afetado",100).ToUpperInvariant();
    action.ActionType=(action.ActionType??"").Trim();action.Operation=(action.Operation??"").Trim();
    if(action.IsAlarm){action.ActionType="Alarme";action.Operation=action.Description="";}
    else{action.Description=Required(action.Description,"a descrição da ação",300);if(action.ActionType.Length>0||action.Operation.Length>0){action.ActionType=Required(action.ActionType,"o tipo de ação",100);action.Operation=Required(action.Operation,"a ação",100);}}
   }
   if(alarm.Actions.GroupBy(a=>a.Identity).Any(g=>g.Count()>1))throw new ValidationException("O mesmo equipamento, tipo e ação foram informados mais de uma vez no alarme.");
  }
  if(record.Alarms.Where(a=>a.Enabled).GroupBy(a=>a.Code).Any(g=>g.Count()>1))throw new ValidationException("Use apenas uma ficha para cada alarme e adicione suas ações nela.");
  record.Connections=record.Alarms.Where(a=>a.Enabled).SelectMany(a=>a.Actions.Select(e=>new CauseEffectEntry{CauseCode=a.Code,CauseDescription=a.Description,SetPoint=a.SetPoint,EffectCode=e.Identity,Equipment=e.Code,ActionType=e.ActionType,Operation=e.Operation,EffectDescription=e.Description})).ToList();
  if(record.Connections.Count>200)throw new ValidationException("Use até 200 relações por instrumento.");
  if(record.Connections.GroupBy(r=>r.EffectCode).Any(g=>g.Select(r=>r.EffectDescription).Distinct().Count()>1))throw new ValidationException("Use a mesma descrição para cada ação repetida.");
 }
}
