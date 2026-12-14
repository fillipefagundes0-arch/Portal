using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public interface IGraphRepository {
 Task<T> Read<T>(Func<IGraphTransaction, Task<T>> operation, CancellationToken cancellationToken = default);
 Task<T> Write<T>(Func<IGraphTransaction, Task<T>> operation, CancellationToken cancellationToken = default);
 Task Initialize(CancellationToken cancellationToken = default);
 Task<bool> Healthy(CancellationToken cancellationToken = default);
}
public interface IGraphTransaction : ISecurityTransaction {
 Task<EngineeringNode?> Get(Guid id);
 Task<PageResult<EngineeringNode>> List(NodeFilter filter);
 Task<List<GraphLink>> Links(IReadOnlyCollection<Guid> ids, string direction = "both", int limit = 1000);
 Task<GraphLink?> Link(Guid id);
 Task<List<EngineeringNode>> GetMany(IReadOnlyCollection<Guid> ids);
 Task<bool> Path(Guid source, Guid target, string relation);
 Task Save(EngineeringNode node);
 Task SaveLink(GraphLink link);
 Task DeleteLink(Guid id);
 Task ClearManagedLinks(Guid nodeId);
 Task<List<AuditRecord>> History(Guid? entityId, int page, int size);
 Task<Dictionary<NodeKind,long>> Counts(Guid? unitId, Guid? systemId);
 Task<long> Missing(NodeKind childKind, Guid? unitId, Guid? systemId);
 Task<List<RevisionDto>> Revisions(Guid? matrixId, int limit = 100);
 Task SaveRevision(RevisionDto revision);
}
public interface IFileStorageService {
 Task<string> Store(Stream source, long maxBytes, CancellationToken cancellationToken);
 Task<Stream> Open(string key, CancellationToken cancellationToken);
 Task Delete(string key, CancellationToken cancellationToken);
}
public interface IReportService {
 byte[] Excel(MatrixView matrix, string title, int? revision = null);
 byte[] Pdf(MatrixView matrix, string title, int? revision = null);
 ImportPreview ParseImport(Stream stream, string fileName, NodeKind kind);
 byte[] ImportTemplate(NodeKind kind);
}
public interface IImageInspector {
 (int Width,int Height) Dimensions(Stream stream);
}
