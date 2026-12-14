using System.ComponentModel.DataAnnotations;
namespace InstrumentPortal.Shared;

public sealed record CurrentUser(Guid Id, string Login, string Name, PortalRole Role, bool Active, bool MustChangePassword = false);
public sealed record SessionDto(CurrentUser? User, string CsrfToken, bool SetupRequired=false);
public sealed record FirstRunRequest(string Token, string Password, string Confirmation);
public sealed record LoginRequest([Required] string Login, [Required] string Password);
public sealed record PasswordChangeRequest(string CurrentPassword, string NewPassword);
public sealed record PasswordResetRequest(string Login, string Token, string NewPassword);
public sealed record UserUpdate(Guid Id, string Login, string Name, [property:System.Text.Json.Serialization.JsonRequired] PortalRole Role, [property:System.Text.Json.Serialization.JsonRequired] bool Active);
public sealed record UserCreate(string Login, string Name, [property:System.Text.Json.Serialization.JsonRequired] PortalRole Role, string Password);
public sealed record RecoveryToken(string Token, DateTimeOffset ExpiresAt);
public sealed record ProblemDto(string Detail, string TraceId = "");
