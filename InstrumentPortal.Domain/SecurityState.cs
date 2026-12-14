using InstrumentPortal.Shared;
namespace InstrumentPortal.Domain;

public sealed class UserAccount {
 public Guid Id { get; set; } = Guid.NewGuid();
 public string Login { get; set; } = "";
 public string Name { get; set; } = "";
 public PortalRole Role { get; set; }
 public bool Active { get; set; } = true;
 public string PasswordHash { get; set; } = "";
 public int FailedAttempts { get; set; }
 public DateTimeOffset? LockedUntil { get; set; }
 public string RecoveryHash { get; set; } = "";
 public DateTimeOffset? RecoveryExpires { get; set; }
 public bool MustChangePassword { get; set; }
 public CurrentUser Public() => new(Id, Login, Name, Role, Active, MustChangePassword);
}
public sealed record UserSession(Guid Id, Guid UserId, DateTimeOffset ExpiresAt, bool Revoked);
