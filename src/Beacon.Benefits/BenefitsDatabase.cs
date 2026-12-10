using Microsoft.EntityFrameworkCore;

namespace Beacon.Benefits;

public sealed class BenefitClaim
{
    public int Id { get; set; }
    public required string OwnerSubject { get; set; }
    public required string Description { get; set; }
    public required string Category { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Pending";
}

public sealed class BenefitsDatabase(DbContextOptions<BenefitsDatabase> options) : DbContext(options)
{
    public DbSet<BenefitClaim> Claims => Set<BenefitClaim>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BenefitClaim>().HasIndex(c => c.OwnerSubject);
        modelBuilder.Entity<BenefitClaim>().Property(c => c.Description).HasMaxLength(120);
        modelBuilder.Entity<BenefitClaim>().Property(c => c.Amount).HasPrecision(12, 2);
    }
}
