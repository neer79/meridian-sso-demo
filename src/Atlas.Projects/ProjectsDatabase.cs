using Microsoft.EntityFrameworkCore;

namespace Atlas.Projects;

public sealed class Project
{
    public int Id { get; set; }
    public required string OwnerSubject { get; set; }
    public required string Title { get; set; }
    public required string Status { get; set; }
    public DateOnly DueDate { get; set; }
}

public sealed class ProjectsDatabase(DbContextOptions<ProjectsDatabase> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>().HasIndex(p => p.OwnerSubject);
        modelBuilder.Entity<Project>().Property(p => p.Title).HasMaxLength(120);
    }
}
