using InstrumentPortal.Shared;
namespace InstrumentPortal.Client;

// Read-only presentation helpers; never infer graph edges or modify persisted records.
public static class InstrumentDetailsPresentation {
 public static string Display(string? value)=>string.IsNullOrWhiteSpace(value)?"Não informado":value;
 public static string Date(DateTimeOffset? value)=>value is null||value.Value.Year<=1?"Não informado":value.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
 public static string Assessment(string? value)=>value?.Trim() switch{"Sim"=>"Sim","Não"=>"Não",_=>"Não avaliado"};
 public static string AssessmentClass(string? value)=>Assessment(value) switch{"Sim"=>"assessment-yes","Não"=>"assessment-no",_=>"assessment-pending"};
 public static string SetPoint(PortalAlarm alarm)=>Display(!string.IsNullOrWhiteSpace(alarm.SetPoint)?alarm.SetPoint:!string.IsNullOrWhiteSpace(alarm.SetPointValue)?alarm.SetPointValue+(string.IsNullOrWhiteSpace(alarm.EngineeringUnit)?"":" "+alarm.EngineeringUnit):null);
 public static IEnumerable<PortalAlarm> Filter(IEnumerable<PortalAlarm> alarms,string filter)=>filter switch{"enabled"=>alarms.Where(a=>a.Enabled),"disabled"=>alarms.Where(a=>!a.Enabled),"linked"=>alarms.Where(a=>a.Actions.Count>0),_=>alarms};
 public static IReadOnlyList<InstrumentDocument> Documents(PortalRecord record)=>record.Documents.Count>0?record.Documents:(!string.IsNullOrWhiteSpace(record.DocumentNumber)||!string.IsNullOrWhiteSpace(record.DocumentType))?[new(){Id=record.Id,Number=record.DocumentNumber,Type=record.DocumentType,UpdatedAt=DateTimeOffset.MinValue,ImportedLegacy=true}]:[];
 // Legacy Alarme entries can still contain a command; review the actual visible text too.
 public static string? ActionWarning(PortalAction action)=>RegistrationCompatibility.CommandWarning(new PortalAction{Operation=action.Operation,Description=action.Description});
 public static string FileUrl(PortalAttachment file,bool preview=false)=>"/api/registration-files/"+Uri.EscapeDataString(file.Key)+(preview?"?preview=true":"");
}
