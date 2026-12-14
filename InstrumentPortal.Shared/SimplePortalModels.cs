namespace InstrumentPortal.Shared;

public sealed class PortalRecord {
 public Guid Id { get; set; } = Guid.NewGuid();
 public long Version { get; set; }
 public string Tag { get; set; } = "";
 public string Name { get; set; } = "";
 public string Unit { get; set; } = "";
 public string Equipment { get; set; } = "";
 public string LocationCode { get; set; } = "";
 public string DocumentNumber {get;set;}="";
 public string DocumentType {get;set;}="";
 public List<InstrumentDocument> Documents {get;set;}=[];
 public PlanningSupport Planning {get;set;}=new();
 public string Impediment { get; set; } = "";
 public List<CauseEffectEntry> Connections { get; set; } = [];
 public List<PortalAlarm> Alarms { get; set; } = [];
}
public sealed class PortalAlarm {
 public string GraphId {get;set;}="";
 public Guid Id {get;set;}=Guid.NewGuid();
 public string SetPointValue {get;set;}="";
 public string EngineeringUnit {get;set;}="";
 public string PresetKey { get; set; } = "";
 public string SetPoint { get; set; } = "";
 public string Code { get; set; } = "";
 public string Description { get; set; } = "";
 public bool Enabled { get; set; }
 public List<PortalAction> Actions { get; set; } = [];
}
public sealed class PortalAction {
 public Guid Id {get;set;}=Guid.NewGuid();
 public string Code { get; set; } = "";
 public string Description { get; set; } = "";
 public string ActionType { get; set; } = "";
 public string Operation { get; set; } = "";
 public bool IsAlarm=>string.Equals(ActionType?.Trim(),"Alarme",StringComparison.OrdinalIgnoreCase);
 public string Identity=>string.IsNullOrEmpty(ActionType)&&string.IsNullOrEmpty(Operation)?Code:"action:"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new[]{Code,IsAlarm?"Alarme":ActionType,IsAlarm?"":Operation})));
}
public sealed record ActionCatalog(List<string> Types,List<string> Actions) {
 public List<string> DocumentTypes {get;init;}=[];
 public static ActionCatalog Defaults()=>new(["Intertravamento","Impedimento","Alarme"],["Abrir","Fechar","Partir","Parar"]);
}
public sealed record ActionOption(string Kind,string Name);
public static class AlarmPresets {
 public static string NormalizeTag(string? tag) {
  var value=(tag??"").Trim().ToUpperInvariant();
  var match=System.Text.RegularExpressions.Regex.Match(value,"^([A-Z]{1,12})[_-]?([0-9]{4,12})$");
  return match.Success?match.Groups[1].Value+"_"+match.Groups[2].Value:value;
 }
 public static bool ValidTag(string tag)=>System.Text.RegularExpressions.Regex.IsMatch(tag,"^[A-Z]{1,12}_[0-9]{4,12}$");
 public static string? SuggestedUnit(string tag) {
  var normalized=NormalizeTag(tag);return ValidTag(normalized)?"U-"+normalized.Split('_')[1][..3]:null;
 }
 public static List<PortalAlarm> Generate(string tag) {
  var normalized=NormalizeTag(tag);if(!ValidTag(normalized))return [];
  var parts=normalized.Split('_');var prefix=parts[0];
  var modifiers=System.Text.RegularExpressions.Regex.Match(prefix[1..],"^[DFQKXYZ]*").Value;
  var alarmPrefix=prefix[0]+modifiers+"A";
  var variable=prefix[0] switch {'P'=>"Pressão",'L'=>"Nível",'T'=>"Temperatura",'F'=>"Vazão",'A'=>"Análise",'E'=>"Tensão",'I'=>"Corrente",'J'=>"Potência",'S'=>"Velocidade / frequência",'V'=>"Vibração",'W'=>"Peso / força",'Z'=>"Posição",'K'=>"Tempo",'Q'=>"Quantidade",'R'=>"Radiação",'U'=>"Multivariável",'Y'=>"Estado",_=>"Variável "+prefix[0]};
  var feminine="PTFAEIJVSQRU".Contains(prefix[0]);
  return new[]{("HH",feminine?"muito alta":"muito alto"),("H",feminine?"alta":"alto"),("L",feminine?"baixa":"baixo"),("LL",feminine?"muito baixa":"muito baixo")}.Select(p=>new PortalAlarm{PresetKey=p.Item1,Code=alarmPrefix+p.Item1+"_"+parts[1],Description=variable+" "+p.Item2}).ToList();
 }
 public static void Migrate(PortalRecord record) {
  if(record.Alarms.Count==0&&record.Connections.Count>0)record.Alarms=record.Connections.GroupBy(r=>r.CauseCode).Select(g=>new PortalAlarm{Code=g.Key,Description=g.First().CauseDescription,SetPoint=g.First().SetPoint,Enabled=true,Actions=g.Select(r=>new PortalAction{Code=string.IsNullOrEmpty(r.Equipment)?r.EffectCode:r.Equipment,ActionType=r.ActionType,Operation=r.Operation,Description=r.EffectDescription}).ToList()}).ToList();
 }
}
public sealed class CauseEffectEntry {
 public string Equipment {get;set;}="";
 public string ActionType {get;set;}="";
 public string Operation {get;set;}="";
 public string SetPoint { get; set; } = "";
 public string CauseCode { get; set; } = "";
 public string CauseDescription { get; set; } = "";
 public string EffectCode { get; set; } = "";
 public string EffectDescription { get; set; } = "";
}
public sealed record PortalSearchResult(List<PortalRecord> Items,long Total,int Page);
public sealed record SimpleMatrixCause(string Id,string Code,string Description,string Instrument,string Unit="",string Equipment="");
public sealed record SimpleMatrixEffect(string Code,string Description,string Equipment="",string ActionType="",string Operation="") {
 public string DisplayCode=>string.IsNullOrEmpty(Equipment)?Code:Equipment;
}
public sealed record SimpleMatrixCell(string CauseId,string EffectCode);
public sealed record SimpleMatrix(List<SimpleMatrixCause> Causes,List<SimpleMatrixEffect> Effects,List<SimpleMatrixCell> Cells);

public sealed class PortalUnit {
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public long Version { get; set; }
 public string Display=>Code+" — "+Name;
}
public sealed class PortalEquipment {
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public string Unit {get;set;}="";
 public long Version {get;set;}
 public string Display=>Code+" — "+Name;
}

public sealed record MatrixSearch(string Unit="",string Equipment="",string Tag="",string CauseQuery="",string EffectQuery="",bool RelatedCauses=false,bool RelatedEffects=false,bool RelatedCells=false);

public sealed class InstrumentDocument {
 public bool ImportedLegacy {get;set;}
 public Guid Id {get;set;}=Guid.NewGuid();
 public string Number {get;set;}="";
 public string Type {get;set;}="";
 public string Revision {get;set;}="";
 public string Description {get;set;}="";
 public PortalAttachment? File {get;set;}
 public DateTimeOffset? UpdatedAt {get;set;}
}
public sealed class PortalAttachment {
 public string Key {get;set;}="";
 public string Name {get;set;}="";
 public string ContentType {get;set;}="";
 public long Length {get;set;}
}
public sealed class PlanningSupport {
 public string AccessNotes {get;set;}="";
 public string Scaffold {get;set;}="Não avaliado";
 public string Shutdown {get;set;}="Não avaliado";
 public string OperationalRelease {get;set;}="Não avaliado";
 public string Specialty {get;set;}="";
 public string EstimatedTime {get;set;}="";
 public string MaintenanceNotes {get;set;}="";
 public List<PortalAttachment> Photos {get;set;}=[];
}
public static class RegistrationCompatibility {
 public static void Load(PortalRecord record) {
  AlarmPresets.Migrate(record);
  if(record.Documents.Count==0 && (!string.IsNullOrWhiteSpace(record.DocumentNumber)||!string.IsNullOrWhiteSpace(record.DocumentType)))
   record.Documents.Add(new(){Id=record.Id,ImportedLegacy=true,Number=record.DocumentNumber,Type=record.DocumentType,UpdatedAt=DateTimeOffset.MinValue});
  foreach(var alarm in record.Alarms) {
   if(alarm.SetPointValue.Length>0)continue;
   var m=System.Text.RegularExpressions.Regex.Match(alarm.SetPoint,@"^([+-]?(?:\d+(?:[.,]\d+)?|[.,]\d+))\s*(.*)$");
   if(m.Success){alarm.SetPointValue=m.Groups[1].Value;alarm.EngineeringUnit=m.Groups[2].Value;}
  }
 }
 public static string? CommandWarning(PortalAction a) {
  var opposite=a.Operation switch {"Abrir"=>"fechar","Fechar"=>"abrir","Partir"=>"parar","Parar"=>"partir",_=>null};
  return !a.IsAlarm&&opposite is not null&&a.Description.Contains(opposite,StringComparison.OrdinalIgnoreCase)?"Possível inconsistência entre comando e descrição. Revise a lógica de engenharia antes de salvar.":null;
 }
}
