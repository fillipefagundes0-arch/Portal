using InstrumentPortal.Shared;
namespace InstrumentPortal.Client;
public static class UiText {
 public static string Kind(NodeKind kind)=>kind switch {
  NodeKind.Plant=>"Plantas",NodeKind.Unit=>"Unidades",NodeKind.System=>"Sistemas",NodeKind.Equipment=>"Equipamentos",NodeKind.Subsystem=>"Subsistemas",NodeKind.Instrument=>"Instrumentos",NodeKind.InstrumentType=>"Tipos de instrumento",NodeKind.Signal=>"Sinais",NodeKind.AlarmCondition=>"Alarmes e condições",NodeKind.LogicCondition=>"Condições lógicas",NodeKind.LogicGate=>"Operadores lógicos",NodeKind.Effect=>"Efeitos",NodeKind.Interlock=>"Intertravamentos",NodeKind.SafetyFunction=>"Funções de segurança",NodeKind.Photo=>"Fotografias",NodeKind.Document=>"Documentos",NodeKind.Matrix=>"Matrizes",_=>kind.ToString()
 };
 public static string Role(PortalRole role)=>role switch {PortalRole.Administrator=>"Administrador",PortalRole.Engineer=>"Engenheiro",PortalRole.Reviewer=>"Revisor",PortalRole.Approver=>"Aprovador",_=>"Consulta"};
 public static string State(RevisionState state)=>state switch {RevisionState.Draft=>"Rascunho",RevisionState.InReview=>"Em revisão",RevisionState.Approved=>"Aprovado",_=>"Obsoleto"};
}
