using InstrumentPortal.Domain;
using InstrumentPortal.Shared;

namespace InstrumentPortal.Application;

public interface ISecurityRepository {
 Task<T> Read<T>(Func<ISecurityTransaction,Task<T>> operation,CancellationToken cancellationToken=default);
 Task<T> Write<T>(Func<ISecurityTransaction,Task<T>> operation,CancellationToken cancellationToken=default);
}

public interface ISecurityTransaction {
 Task<UserAccount?> FindUser(string login);
 Task<UserAccount?> User(Guid id);
 Task<List<UserAccount>> Users();
 Task SaveUser(UserAccount user);
 Task DeleteUser(Guid id);
 Task SaveSession(UserSession session);
 Task<UserSession?> Session(Guid id);
 Task RevokeSessions(Guid userId);
 Task Audit(AuditRecord audit);
}
