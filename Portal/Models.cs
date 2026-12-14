using Microsoft.EntityFrameworkCore;
namespace Portal;
public class PortalDb(DbContextOptions<PortalDb> options) : DbContext(options) {
 public DbSet<Instrument> Instruments => Set<Instrument>();
 public DbSet<PortalUser> Users => Set<PortalUser>();
 public DbSet<Attachment> Attachments => Set<Attachment>();
 public DbSet<AuditEntry> Audit => Set<AuditEntry>();
 protected override void OnModelCreating(ModelBuilder b) {
  b.Entity<Instrument>().HasIndex(x => x.Tag).IsUnique();
  b.Entity<PortalUser>().HasIndex(x => x.Key).IsUnique();
  b.Entity<Alarm>().HasIndex(x => new { x.InstrumentId, x.Code }).IsUnique();
 }
}
