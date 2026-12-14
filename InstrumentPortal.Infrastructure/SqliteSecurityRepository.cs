using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;

namespace InstrumentPortal.Infrastructure;

public sealed class SqliteSecurityRepository(SqlitePortalDatabase database):ISecurityRepository {
 public Task<T> Read<T>(Func<ISecurityTransaction,Task<T>> operation,CancellationToken ct=default)=>database.Read(tx=>operation(new Transaction(tx)),ct);
 public Task<T> Write<T>(Func<ISecurityTransaction,Task<T>> operation,CancellationToken ct=default)=>database.Write(tx=>operation(new Transaction(tx)),ct);

 sealed class Transaction(SqlitePortalDatabase.LocalTransaction tx):ISecurityTransaction {
  public async Task<UserAccount?> FindUser(string login)=>(await tx.List<UserAccount>("user")).SingleOrDefault(u=>u.Login.Equals(login,StringComparison.OrdinalIgnoreCase));
  public Task<UserAccount?> User(Guid id)=>tx.Get<UserAccount>("user",id.ToString());
  public async Task<List<UserAccount>> Users()=>(await tx.List<UserAccount>("user")).OrderBy(u=>u.Login,StringComparer.Ordinal).Take(1000).ToList();
  public Task SaveUser(UserAccount user)=>tx.Put("user",user.Id.ToString(),user,user.Login.ToLowerInvariant());
  public Task DeleteUser(Guid id)=>tx.Delete("user",id.ToString());
  public Task SaveSession(UserSession session)=>tx.Put("session",session.Id.ToString(),session);
  public Task<UserSession?> Session(Guid id)=>tx.Get<UserSession>("session",id.ToString());
  public async Task RevokeSessions(Guid userId) {
   foreach(var session in (await tx.List<UserSession>("session")).Where(s=>s.UserId==userId&&!s.Revoked))await SaveSession(session with{Revoked=true});
  }
  public Task Audit(AuditRecord audit)=>tx.Put("audit",audit.Id.ToString(),audit);
 }
}
