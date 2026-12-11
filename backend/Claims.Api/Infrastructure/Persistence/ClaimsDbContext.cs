using Claims.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence;

public class ClaimsDbContext(DbContextOptions<ClaimsDbContext> options) : DbContext(options)
{
    public DbSet<Adjuster> Adjusters => Set<Adjuster>();
    public DbSet<Claimant> Claimants => Set<Claimant>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimEvent> ClaimEvents => Set<ClaimEvent>();
    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<RepairerMessage> RepairerMessages => Set<RepairerMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Money is always decimal(18,2), never floating point.
        builder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Adjuster>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(200);
        });

        b.Entity<Claimant>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(40);
        });

        b.Entity<Policy>(e =>
        {
            e.HasIndex(x => x.PolicyNumber).IsUnique();
            e.Property(x => x.PolicyNumber).HasMaxLength(30);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Market).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Currency).HasMaxLength(3);
        });

        b.Entity<Claim>(e =>
        {
            e.HasIndex(x => x.ClaimNumber).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => new { x.AdjusterId, x.Status });
            e.HasIndex(x => x.SlaDueDate);

            e.Property(x => x.ClaimNumber).HasMaxLength(30);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Ignore(x => x.OutstandingExposure);

            // A payment can never exceed the reserve.
            e.ToTable(t => t.HasCheckConstraint("CK_Claims_Paid_LE_Reserve", "[PaidAmount] <= [ReserveAmount]"));

            e.HasOne(x => x.Policy).WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Claimant).WithMany().HasForeignKey(x => x.ClaimantId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Adjuster).WithMany(a => a.Claims).HasForeignKey(x => x.AdjusterId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Events).WithOne(x => x.Claim).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Documents).WithOne(x => x.Claim).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.RepairerMessages).WithOne(x => x.Claim).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ClaimEvent>(e =>
        {
            e.HasIndex(x => new { x.ClaimId, x.CreatedAt });
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Text).HasMaxLength(2000);
            e.Property(x => x.ActorName).HasMaxLength(100);
        });

        b.Entity<ClaimDocument>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(260);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.Property(x => x.StoragePath).HasMaxLength(500);
        });

        b.Entity<RepairerMessage>(e =>
        {
            e.HasIndex(x => x.Status);
            e.Property(x => x.RepairerName).HasMaxLength(100);
            e.Property(x => x.Body).HasMaxLength(4000);
            e.Property(x => x.LastError).HasMaxLength(1000);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        });
    }
}