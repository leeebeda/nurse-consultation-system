using Microsoft.EntityFrameworkCore;

namespace Consultations.Infrastructure;

public sealed class ConsultationsDbContext(DbContextOptions<ConsultationsDbContext> options) : DbContext(options)
{
    public DbSet<AccountRow> Accounts => Set<AccountRow>();
    public DbSet<ClientRow> Clients => Set<ClientRow>();
    public DbSet<NurseRow> Nurses => Set<NurseRow>();
    public DbSet<LanguageRow> Languages => Set<LanguageRow>();
    public DbSet<NurseLanguageRow> NurseLanguages => Set<NurseLanguageRow>();
    public DbSet<NurseShiftRow> NurseShifts => Set<NurseShiftRow>();
    public DbSet<RegionRow> Regions => Set<RegionRow>();
    public DbSet<ConsultationRow> Consultations => Set<ConsultationRow>();
    public DbSet<AssignmentRow> Assignments => Set<AssignmentRow>();
    public DbSet<MessageRow> Messages => Set<MessageRow>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<AccountRow>(e =>
        {
            e.ToTable("Accounts"); e.HasKey(x => x.Id);
            e.Property(x => x.Login).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Login).IsUnique();
            e.Property(x => x.PasswordHash).HasMaxLength(300).IsRequired();
            e.Property(x => x.Role).HasMaxLength(30).IsRequired();
        });
        m.Entity<ClientRow>(e =>
        {
            e.ToTable("Clients"); e.HasKey(x => x.AccountId);
            e.HasOne<AccountRow>().WithOne().HasForeignKey<ClientRow>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<NurseRow>(e =>
        {
            e.ToTable("Nurses"); e.HasKey(x => x.AccountId);
            e.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            e.HasOne<AccountRow>().WithOne().HasForeignKey<NurseRow>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<LanguageRow>(e =>
        {
            e.ToTable("Languages"); e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(10);
            e.Property(x => x.Name).HasMaxLength(80).IsRequired();
        });
        m.Entity<NurseLanguageRow>(e =>
        {
            e.ToTable("NurseLanguages"); e.HasKey(x => new { x.NurseId, x.LanguageCode });
            e.Property(x => x.LanguageCode).HasMaxLength(10).IsRequired();
            e.HasOne<NurseRow>().WithMany().HasForeignKey(x => x.NurseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<LanguageRow>().WithMany().HasForeignKey(x => x.LanguageCode).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<NurseShiftRow>(e =>
        {
            e.ToTable("NurseShifts", t => t.HasCheckConstraint("CK_Shifts_Period", "\"EndedAt\" IS NULL OR \"EndedAt\" >= \"StartedAt\""));
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.NurseId).IsUnique().HasFilter("\"EndedAt\" IS NULL");
            e.HasOne<NurseRow>().WithMany().HasForeignKey(x => x.NurseId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<RegionRow>(e =>
        {
            e.ToTable("Regions"); e.HasKey(x => x.Id);
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.City).HasMaxLength(120).IsRequired();
            e.Property(x => x.CityKey).HasMaxLength(120).IsRequired();
            e.Property(x => x.TimeZoneId).HasMaxLength(80).IsRequired();
            e.HasIndex(x => new { x.CountryCode, x.CityKey }).IsUnique();
        });
        m.Entity<ConsultationRow>(e =>
        {
            e.ToTable("Consultations", t =>
            {
                t.HasCheckConstraint("CK_Consultations_Deadline", "\"FirstReplyDueAt\" > \"CreatedAt\"");
                t.HasCheckConstraint("CK_Consultations_Status", "\"Status\" IN ('Waiting','Assigned','InProgress','Closed')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.LanguageCode).HasMaxLength(10).IsRequired();
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasOne<ClientRow>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<RegionRow>().WithMany().HasForeignKey(x => x.RegionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<LanguageRow>().WithMany().HasForeignKey(x => x.LanguageCode).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Assignments).WithOne().HasForeignKey(x => x.ConsultationId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Messages).WithOne().HasForeignKey(x => x.ConsultationId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<AssignmentRow>(e =>
        {
            e.ToTable("Assignments", t => t.HasCheckConstraint("CK_Assignments_Period", "\"EndedAt\" IS NULL OR \"EndedAt\" >= \"AssignedAt\""));
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ConsultationId).IsUnique().HasFilter("\"EndedAt\" IS NULL");
            e.HasIndex(x => new { x.NurseId, x.EndedAt });
            e.HasOne<NurseRow>().WithMany().HasForeignKey(x => x.NurseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<NurseShiftRow>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });
        m.Entity<MessageRow>(e =>
        {
            e.ToTable("Messages"); e.HasKey(x => x.Id);
            e.Property(x => x.Text).HasMaxLength(4000).IsRequired();
            e.HasIndex(x => new { x.ConsultationId, x.CreatedAt });
            e.HasOne<AccountRow>().WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
