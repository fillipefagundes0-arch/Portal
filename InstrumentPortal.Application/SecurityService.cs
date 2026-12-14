using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public sealed class SecurityService(ISecurityRepository repository) {
 const int Iterations=600_000;
 static readonly string DummyHash=HashPassword("Timing-only-placeholder-8392");
 public static string HashPassword(string password) {
  var salt=RandomNumberGenerator.GetBytes(16);
  var hash=Rfc2898DeriveBytes.Pbkdf2(password,salt,Iterations,HashAlgorithmName.SHA256,32);
  return $"pbkdf2-sha256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
 }
 public static bool VerifyPassword(string password,string stored) {
  try {
   var parts=stored.Split('$');
   if(parts.Length!=4 || parts[0]!="pbkdf2-sha256" || !int.TryParse(parts[1],out var iterations) || iterations is <100_000 or >2_000_000) return false;
   var computed=Rfc2898DeriveBytes.Pbkdf2(password,Convert.FromBase64String(parts[2]),iterations,HashAlgorithmName.SHA256,32);
   return CryptographicOperations.FixedTimeEquals(computed,Convert.FromBase64String(parts[3]));
  } catch(FormatException) { return false; }
 }
 static string TokenHash(string token)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
 public Task<bool> Bootstrap(string login,string password,CancellationToken ct=default)=>repository.Write(async tx=>{
  if((await tx.Users()).Count!=0) return false;
  EngineeringRules.Password(password);
  var user=new UserAccount {Login=login.Trim().ToLowerInvariant(),Name="Administrador inicial",Role=PortalRole.Administrator,PasswordHash=HashPassword(password)};
  await tx.SaveUser(user);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,"setup","Administrador inicial",user.Id,"",PortalJson.Serialize(user.Public()),"Inicialização explícita por configuração"));return true;
 },ct);
 public async Task<(CurrentUser User,UserSession Session)> Login(LoginRequest request,CancellationToken ct=default) {
  if(request.Login.Length>150 || request.Password.Length>128) throw new AccessDeniedException("Credenciais inválidas.");
  var result=await repository.Write(async tx=>{
   var user=await tx.FindUser(request.Login.Trim());
   var valid=VerifyPassword(request.Password,user?.PasswordHash??DummyHash);
   if(user is null) return (User:(CurrentUser?)null,Session:(UserSession?)null);
   if(!user.Active || user.LockedUntil>DateTimeOffset.UtcNow) return (User:(CurrentUser?)null,Session:(UserSession?)null);
   if(!valid) {
    user.FailedAttempts++;if(user.FailedAttempts>=5) {user.LockedUntil=DateTimeOffset.UtcNow.AddMinutes(15);user.FailedAttempts=0;}
    await tx.SaveUser(user);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,user.Login,"Falha de autenticação",user.Id,"","","Credencial inválida"));return (User:(CurrentUser?)null,Session:(UserSession?)null);
   }
   user.FailedAttempts=0;user.LockedUntil=null;await tx.SaveUser(user);
   var session=new UserSession(Guid.NewGuid(),user.Id,DateTimeOffset.UtcNow.AddHours(8),false);
   await tx.SaveSession(session);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,user.Login,"Login",user.Id,"","","Nova sessão"));return (User:(CurrentUser?)user.Public(),Session:(UserSession?)session);
  },ct);
  if(result.User is null || result.Session is null) throw new AccessDeniedException("Credenciais inválidas ou acesso temporariamente bloqueado.");
  return(result.User,result.Session);
 }
 public Task<CurrentUser?> ValidateSession(Guid id,CancellationToken ct=default)=>repository.Read(async tx=>{
  var session=await tx.Session(id);
  if(session is null || session.Revoked || session.ExpiresAt<=DateTimeOffset.UtcNow) return null;
  var user=await tx.User(session.UserId);return user is {Active:true}?user.Public():null;
 },ct);
 public Task Logout(Guid sessionId,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  if(await tx.Session(sessionId) is {} session) await tx.SaveSession(session with {Revoked=true});
  await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Logout",actor.Id,"","","Sessão encerrada"));return true;
 },ct);
 public Task<List<CurrentUser>> Users(CurrentUser actor,CancellationToken ct=default) {
  EngineeringRules.Require(actor);
  return repository.Read(async tx=>(await tx.Users()).Select(u=>u.Public()).ToList(),ct);
 }
 public Task<CurrentUser> CreateUser(UserCreate request,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor);EngineeringRules.Password(request.Password??"");
  var login=(request.Login??"").Trim().ToLowerInvariant();var name=(request.Name??"").Trim();
  if(!System.Text.RegularExpressions.Regex.IsMatch(login,@"^[a-z0-9][a-z0-9._@+\-]{2,149}$"))throw new ValidationException("Use um login de 3 a 150 caracteres, com letras, números, ponto, sublinhado, hífen, + ou @, sem espaços.");
  if(!Enum.IsDefined(request.Role)||name.Length is <1 or >300||name.Any(char.IsControl))throw new ValidationException("Informe o nome (até 300 caracteres) e um perfil válido.");
  if(await tx.FindUser(login) is not null)throw new ValidationException("Login já cadastrado.");
  var user=new UserAccount {Login=login,Name=name,Role=request.Role,PasswordHash=HashPassword(request.Password!),MustChangePassword=true};
  await tx.SaveUser(user);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Novo usuário",user.Id,"",PortalJson.Serialize(user.Public()),"Criação administrativa"));return user.Public();
 },ct);
 public Task<CurrentUser> UpdateUser(UserUpdate request,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor);
  var user=await tx.User(request.Id)??throw new KeyNotFoundException();
  if(!Enum.IsDefined(request.Role) || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length>300) throw new ValidationException("Nome ou perfil inválido.");
  if(actor.Id==user.Id && (!request.Active || request.Role!=PortalRole.Administrator)) throw new ValidationException("Você não pode remover seu próprio acesso administrativo.");
  var before=PortalJson.Serialize(user.Public());user.Name=request.Name.Trim();user.Role=request.Role;user.Active=request.Active;
  await tx.SaveUser(user);await tx.RevokeSessions(user.Id);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Permissões",user.Id,before,PortalJson.Serialize(user.Public()),"Gestão administrativa de acesso"));return user.Public();
 },ct);
 public Task<bool> DeleteUser(Guid id,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor);if(id==actor.Id)throw new ValidationException("Você não pode excluir sua própria conta.");
  var user=await tx.User(id)??throw new KeyNotFoundException();
  await tx.RevokeSessions(id);await tx.DeleteUser(id);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Usuário excluído",id,PortalJson.Serialize(user.Public()),"","Exclusão administrativa"));return true;
 },ct);
 public Task ChangePassword(PasswordChangeRequest request,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Password(request.NewPassword);
  var user=await tx.User(actor.Id)??throw new KeyNotFoundException();
  if(!VerifyPassword(request.CurrentPassword,user.PasswordHash)) throw new ValidationException("Senha atual inválida.");
  if(VerifyPassword(request.NewPassword,user.PasswordHash))throw new ValidationException("A nova senha deve ser diferente da senha atual.");
  user.PasswordHash=HashPassword(request.NewPassword);user.MustChangePassword=false;await tx.SaveUser(user);await tx.RevokeSessions(user.Id);
  await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Alteração de senha",user.Id,"[protegido]","[protegido]","Solicitação do titular"));return true;
 },ct);
 public Task<RecoveryToken> IssueRecovery(Guid userId,CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor);var user=await tx.User(userId)??throw new KeyNotFoundException();
  var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));user.RecoveryHash=TokenHash(token);user.RecoveryExpires=DateTimeOffset.UtcNow.AddMinutes(15);
  await tx.SaveUser(user);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,actor.Login,"Recuperação de senha",user.Id,"","[token protegido]","Verificação de identidade e entrega fora do portal pelo administrador"));return new RecoveryToken(token,user.RecoveryExpires.Value);
 },ct);
 public Task ResetPassword(PasswordResetRequest request,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Password(request.NewPassword);
  var user=await tx.FindUser(request.Login.Trim())??throw new ValidationException("Solicitação de recuperação inválida.");
  if(user.RecoveryExpires is null || user.RecoveryExpires<=DateTimeOffset.UtcNow || user.RecoveryHash!=TokenHash(request.Token)) throw new ValidationException("Solicitação de recuperação inválida.");
  user.PasswordHash=HashPassword(request.NewPassword);user.MustChangePassword=false;user.RecoveryHash="";user.RecoveryExpires=null;user.LockedUntil=null;user.FailedAttempts=0;
  await tx.SaveUser(user);await tx.RevokeSessions(user.Id);await tx.Audit(new(Guid.NewGuid(),DateTimeOffset.UtcNow,user.Login,"Senha recuperada",user.Id,"[protegido]","[protegido]","Token de uso único validado"));return true;
 },ct);
}
