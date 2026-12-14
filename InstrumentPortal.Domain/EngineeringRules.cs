using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Shared;

namespace InstrumentPortal.Domain;

public sealed class ConflictException(string message) : Exception(message);
public sealed class AccessDeniedException(string message = "Seu perfil não permite esta operação.") : Exception(message);
public static class EngineeringRules {
 public static readonly HashSet<NodeKind> ConditionKinds = [NodeKind.AlarmCondition, NodeKind.LogicCondition, NodeKind.Interlock];
 public static readonly HashSet<string> DependencyTypes = ["HAS_CONDITION", "HAS_SIGNAL", "INPUT_TO", "OUTPUT_TO", "CAUSES", "ACTS_ON", "USES_CONDITION", "ENABLED_BY", "RESET_BY"];
 public static readonly Dictionary<string, (NodeKind[] Sources, NodeKind[] Targets)> Relations = new() {
  ["CONTAINS_UNIT"] = ([NodeKind.Plant], [NodeKind.Unit]),
  ["CONTAINS_EQUIPMENT"] = ([NodeKind.Unit], [NodeKind.Equipment]),
  ["HAS_CHILD"] = ([NodeKind.Equipment], [NodeKind.Equipment]),
  ["HAS_INSTRUMENT"] = ([NodeKind.Equipment], [NodeKind.Instrument]),
  ["IN_UNIT"] = ([NodeKind.Instrument,NodeKind.Effect,NodeKind.System,NodeKind.Matrix], [NodeKind.Unit]),
  ["IN_SYSTEM"] = ([NodeKind.Equipment,NodeKind.Instrument,NodeKind.Subsystem,NodeKind.Matrix], [NodeKind.System]),
  ["IN_SUBSYSTEM"] = ([NodeKind.Instrument], [NodeKind.Subsystem]),
  ["OF_TYPE"] = ([NodeKind.Instrument], [NodeKind.InstrumentType]),
  ["HAS_SIGNAL"] = ([NodeKind.Instrument], [NodeKind.Signal]),
  ["HAS_CONDITION"] = ([NodeKind.Instrument], [NodeKind.AlarmCondition,NodeKind.LogicCondition,NodeKind.Interlock]),
  ["INPUT_TO"] = ([NodeKind.AlarmCondition,NodeKind.LogicCondition,NodeKind.Interlock,NodeKind.LogicGate], [NodeKind.LogicGate]),
  ["OUTPUT_TO"] = ([NodeKind.LogicGate], [NodeKind.Effect]),
  ["CAUSES"] = ([NodeKind.AlarmCondition,NodeKind.LogicCondition,NodeKind.Interlock], [NodeKind.Effect]),
  ["ACTS_ON"] = ([NodeKind.Effect], [NodeKind.Equipment]),
  ["USES_CONDITION"] = ([NodeKind.SafetyFunction], [NodeKind.AlarmCondition,NodeKind.LogicCondition,NodeKind.Interlock,NodeKind.LogicGate]),
  ["HAS_PHOTO"] = ([NodeKind.Unit,NodeKind.Equipment,NodeKind.Instrument], [NodeKind.Photo]),
  ["REFERENCED_BY"] = ([NodeKind.Unit,NodeKind.Equipment,NodeKind.Instrument,NodeKind.AlarmCondition,NodeKind.LogicCondition,NodeKind.Effect,NodeKind.LogicGate,NodeKind.SafetyFunction,NodeKind.Matrix], [NodeKind.Document]),
  ["ENABLED_BY"] = ([NodeKind.LogicGate], [NodeKind.AlarmCondition,NodeKind.LogicCondition]),
  ["RESET_BY"] = ([NodeKind.LogicGate], [NodeKind.AlarmCondition,NodeKind.LogicCondition])
 };

 public static void ValidateNode(EngineeringNode node, string reason) {
  Validator.ValidateObject(node, new ValidationContext(node), true);
  if (node.Id == Guid.Empty || !Enum.IsDefined(node.Kind)) throw new ValidationException("Identificador ou tipo inválido.");
  if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Informe a justificativa da alteração.");
  if (reason.Length > 2000 || PortalJson.Serialize(node).Length > 100_000) throw new ValidationException("Dados excedem o tamanho permitido.");
  node.Code = node.Code.Trim().ToUpperInvariant(); node.Name = node.Name.Trim();
  if (node.ParentId == node.Id || node.EquipmentId == node.Id || node.OwnerId == node.Id) throw new ValidationException("Uma entidade não pode ser pai de si mesma.");
  if (node.Kind == NodeKind.Unit && node.PlantId is null) throw new ValidationException("Selecione a planta da unidade.");
  if (node.Kind == NodeKind.Equipment && node.UnitId is null) throw new ValidationException("Selecione a unidade do equipamento.");
  if (node.Kind == NodeKind.Instrument) {
   if (node.UnitId is null || node.EquipmentId is null) throw new ValidationException("Selecione unidade e equipamento do instrumento.");
   if (node.Instrument.RangeMin > node.Instrument.RangeMax) throw new ValidationException("O range mínimo deve ser menor ou igual ao máximo.");
  }
  if (ConditionKinds.Contains(node.Kind) && node.InstrumentId is null) throw new ValidationException("Selecione o instrumento da condição.");
  if (node.Kind == NodeKind.Effect && node.EquipmentId is null) throw new ValidationException("Selecione o equipamento alvo do efeito.");
  if (node.Condition.DelaySeconds < 0 || node.Condition.Hysteresis < 0 || node.Effect.DelaySeconds < 0 || node.Logic.DelaySeconds < 0) throw new ValidationException("Temporização e histerese não podem ser negativas.");
  if (node.Kind == NodeKind.LogicGate) ValidateLogic(node.Logic);
  if (node.Markers.Count > 100 || node.Markers.Any(m => m.X < 0 || m.X > 1 || m.Y < 0 || m.Y > 1)) throw new ValidationException("Anotações devem estar dentro da fotografia (0 a 1).");
  if (node.Kind == NodeKind.Matrix && (string.IsNullOrWhiteSpace(node.Matrix.DirectSymbol) || string.IsNullOrWhiteSpace(node.Matrix.CompositeSymbol) || node.Matrix.DirectSymbol.Length > 4 || node.Matrix.CompositeSymbol.Length > 4)) throw new ValidationException("Informe símbolos de legenda com até 4 caracteres.");
 }
 public static void ValidateLogic(LogicData logic) {
  if (!Enum.IsDefined(logic.Operator) || logic.Inputs.Count != logic.Inputs.Distinct().Count()) throw new ValidationException("Operador inválido ou entradas repetidas.");
  var count = logic.Inputs.Count;
  var valid = logic.Operator switch {
   LogicOperator.Not => count == 1,
   LogicOperator.OneOfTwo => count == 2,
   LogicOperator.TwoOfThree => count == 3,
   LogicOperator.And or LogicOperator.Or => count >= 2,
   LogicOperator.NOfM => count >= 1 && logic.RequiredVotes >= 1 && logic.RequiredVotes <= count,
   _ => false
  };
  if (!valid || count > 32) throw new ValidationException("Quantidade de entradas incompatível com o operador (máximo 32).");
 }
 public static void ValidateLink(GraphLink link, EngineeringNode source, EngineeringNode target) {
  if (source.Id == target.Id) throw new ValidationException("Relacionamento de uma entidade consigo mesma não é permitido.");
  if (!Relations.TryGetValue(link.Type, out var rule) || !rule.Sources.Contains(source.Kind) || !rule.Targets.Contains(target.Kind)) throw new ValidationException("Relacionamento incompatível com os tipos selecionados.");
  if (link.Description.Length > 4000 || link.Actuation.Length > 4000 || link.DocumentReference.Length > 1000) throw new ValidationException("Descrição do relacionamento excede o limite.");
 }
 public static void Require(CurrentUser user, params PortalRole[] roles) {
  if (!user.Active || (user.Role != PortalRole.Administrator && !roles.Contains(user.Role))) throw new AccessDeniedException();
 }
 public static void Password(string password) {
  if (password.Length < 12 || password.Length > 128 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit)) throw new ValidationException("A senha deve ter de 12 a 128 caracteres, com letras e números.");
 }
}
