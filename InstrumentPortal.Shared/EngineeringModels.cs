using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InstrumentPortal.Shared;

[JsonConverter(typeof(JsonStringEnumConverter<NodeKind>))]
public enum NodeKind { Plant, Unit, System, Equipment, Subsystem, Instrument, InstrumentType, Signal, AlarmCondition, LogicCondition, LogicGate, Effect, Interlock, SafetyFunction, Photo, Document, Matrix }
[JsonConverter(typeof(JsonStringEnumConverter<PortalRole>))]
public enum PortalRole { Administrator, Engineer, Reviewer, Approver, Viewer }
[JsonConverter(typeof(JsonStringEnumConverter<RevisionState>))]
public enum RevisionState { Draft, InReview, Approved, Obsolete }
[JsonConverter(typeof(JsonStringEnumConverter<LogicOperator>))]
public enum LogicOperator { And, Or, Not, OneOfTwo, TwoOfThree, NOfM }
[JsonConverter(typeof(JsonStringEnumConverter<ConditionType>))]
public enum ConditionType { OperationalAlarm, Permissive, Interlock, Trip, SafetyCondition }

public sealed class EngineeringNode {
 public Guid Id { get; set; } = Guid.NewGuid();
 public NodeKind Kind { get; set; }
 [Required, MaxLength(100)] public string Code { get; set; } = "";
 [Required, MaxLength(300)] public string Name { get; set; } = "";
 [MaxLength(4000)] public string Description { get; set; } = "";
 public string Status { get; set; } = "Ativo";
 public string Area { get; set; } = "";
 public string Location { get; set; } = "";
 public string Panel { get; set; } = "";
 public string EquipmentType { get; set; } = "";
 public string Manufacturer { get; set; } = "";
 public string Model { get; set; } = "";
 public string Notes { get; set; } = "";
 public Guid? PlantId { get; set; }
 public Guid? UnitId { get; set; }
 public Guid? SystemId { get; set; }
 public Guid? SubsystemId { get; set; }
 public Guid? EquipmentId { get; set; }
 public Guid? ParentId { get; set; }
 public Guid? InstrumentId { get; set; }
 public Guid? InstrumentTypeId { get; set; }
 public Guid? OwnerId { get; set; }
 public InstrumentData Instrument { get; set; } = new();
 public ConditionData Condition { get; set; } = new();
 public EffectData Effect { get; set; } = new();
 public LogicData Logic { get; set; } = new();
 public FileData File { get; set; } = new();
 public List<PhotoMarker> Markers { get; set; } = [];
 public MatrixSettings Matrix { get; set; } = new();
 public long Version { get; set; }
 public DateTimeOffset UpdatedAt { get; set; }
 public string UpdatedBy { get; set; } = "";
 public bool IsDemo { get; set; }
 public bool Deleted { get; set; }
}
public sealed class InstrumentData {
 public string SerialNumber { get; set; } = "";
 public string MeasuredVariable { get; set; } = "";
 public decimal? RangeMin { get; set; }
 public decimal? RangeMax { get; set; }
 public string EngineeringUnit { get; set; } = "";
 public string SignalType { get; set; } = "";
 public string NormalState { get; set; } = "";
 public string FailureCondition { get; set; } = "";
 public string AutomationSystem { get; set; } = "";
 public string Controller { get; set; } = "";
 public string Rack { get; set; } = "";
 public string Slot { get; set; } = "";
 public string Channel { get; set; } = "";
 public string CommunicationAddress { get; set; } = "";
 public string PlcTag { get; set; } = "";
 public string HmiTag { get; set; } = "";
 public string PidReference { get; set; } = "";
 public string LoopDiagram { get; set; } = "";
 public string DataSheet { get; set; } = "";
 public string Procedures { get; set; } = "";
}
public sealed class ConditionData {
 public ConditionType Type { get; set; }
 public string Classification { get; set; } = "";
 public decimal? Setpoint { get; set; }
 public string EngineeringUnit { get; set; } = "";
 public decimal? Hysteresis { get; set; }
 public decimal? DelaySeconds { get; set; }
 public string Priority { get; set; } = "";
 public string Activation { get; set; } = "";
 public string Normalization { get; set; } = "";
 public string Reset { get; set; } = "";
 public bool Latch { get; set; }
 public string LogicReference { get; set; } = "";
 public string FunctionalDescription { get; set; } = "";
 public string Documentation { get; set; } = "";
}
public sealed class EffectData {
 public string Type { get; set; } = "";
 public string ExpectedState { get; set; } = "";
 public string ReturnCondition { get; set; } = "";
 public string Reset { get; set; } = "";
 public decimal? DelaySeconds { get; set; }
 public string LogicReference { get; set; } = "";
 public string Documentation { get; set; } = "";
}
public sealed class LogicData {
 public LogicOperator Operator { get; set; }
 public int RequiredVotes { get; set; } = 1;
 public List<Guid> Inputs { get; set; } = [];
 public decimal? DelaySeconds { get; set; }
 public Guid? EnableConditionId { get; set; }
 public Guid? ResetConditionId { get; set; }
 public bool Latch { get; set; }
 public string Permissive { get; set; } = "";
 public string ResetDescription { get; set; } = "";
}
public sealed class FileData {
 public string OriginalName { get; set; } = "";
 [JsonIgnore] public string StorageKey { get; set; } = "";
 public string ContentType { get; set; } = "application/octet-stream";
 public long Length { get; set; }
 public int ImageWidth { get; set; }
 public int ImageHeight { get; set; }
 public bool IsPrimary { get; set; }
 public string DocumentRevision { get; set; } = "";
 public DateTimeOffset UploadedAt { get; set; }
 public string UploadedBy { get; set; } = "";
}
public sealed record PhotoMarker(Guid InstrumentId, decimal X, decimal Y, string Description);
public sealed class MatrixSettings {
 public string DirectSymbol { get; set; } = "X";
 public string CompositeSymbol { get; set; } = "L";
 public string Legend { get; set; } = "X: relação direta; L: relação lógica composta/condicional";
}
public sealed record GraphLink {
 public Guid Id { get; set; } = Guid.NewGuid();
 public Guid SourceId { get; set; }
 public Guid TargetId { get; set; }
 public string Type { get; set; } = "CAUSES";
 public string Description { get; set; } = "";
 public string Actuation { get; set; } = "";
 public string Priority { get; set; } = "";
 public string DocumentReference { get; set; } = "";
 public string RevisionState { get; set; } = "Rascunho";
 public int Order { get; set; }
 public long Version { get; set; }
 public Guid? ManagedBy { get; set; }
}
public sealed record NodeFilter(NodeKind? Kind = null, string Query = "", Guid? PlantId = null, Guid? UnitId = null, Guid? EquipmentId = null, Guid? SystemId = null, int Page = 1, int PageSize = 30, Guid? OwnerId = null);
public sealed record PageResult<T>(List<T> Items, long Total, int Page, int PageSize);
public sealed record GraphView(List<EngineeringNode> Nodes, List<GraphLink> Links, bool Truncated, int Depth);
public sealed record MatrixCell(Guid CauseId, Guid EffectId, string Symbol, string Expression, List<Guid> RelationIds);
public sealed record MatrixView(List<EngineeringNode> Causes, List<EngineeringNode> Effects, List<MatrixCell> Cells, MatrixSettings Settings, DateTimeOffset GeneratedAt) {
 public List<GraphLink> Relations { get; set; } = [];
 public List<EngineeringNode> LogicNodes { get; set; } = [];
 public List<EngineeringNode> ScopeNodes { get; set; } = [];
}
public sealed record MatrixFilter(NodeFilter Scope, ConditionType? ConditionType = null, string EffectType = "", string Query = "", Guid? MatrixId = null);
public sealed record AuditRecord(Guid Id, DateTimeOffset At, string User, string Action, Guid EntityId, string Before, string After, string Reason);
public sealed record RevisionDto {
 public Guid Id { get; set; } = Guid.NewGuid();
 public Guid MatrixId { get; set; }
 public int Number { get; set; }
 public RevisionState State { get; set; }
 public DateTimeOffset CreatedAt { get; set; }
 public string CreatedBy { get; set; } = "";
 public string ReviewedBy { get; set; } = "";
 public string ApprovedBy { get; set; } = "";
 public string Reason { get; set; } = "";
 public MatrixView Snapshot { get; set; } = new([], [], [], new(), DateTimeOffset.MinValue);
}
public sealed record SaveNodeRequest(EngineeringNode Node, string Reason);
public sealed record SaveLinkRequest(GraphLink Link, string Reason);
public sealed record RevisionAction(string Action, string Reason);
public sealed record DashboardDto(Dictionary<NodeKind,long> Totals, long MissingPhotos, long MissingDocuments, long PendingApprovals, List<AuditRecord> Recent);
public sealed record ImportRow(int Line, EngineeringNode? Node, GraphLink? Link, List<string> Errors) {
 public Dictionary<string,string> References { get; set; } = [];
}
public sealed record ImportPreview(List<ImportRow> Rows, bool Valid);
public sealed record ImportCommit(List<ImportRow> Rows, string Reason);
public sealed record RevisionDifference(string Section, string Code, string Before, string After);
public static class PortalJson {
 public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
 public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
 public static T Deserialize<T>(string value) => JsonSerializer.Deserialize<T>(value, Options) ?? throw new JsonException("Documento vazio.");
 public static T Clone<T>(T value) => Deserialize<T>(Serialize(value));
}
