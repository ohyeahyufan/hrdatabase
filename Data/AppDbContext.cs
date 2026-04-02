using HrDatabaseApp.Models;
using Microsoft.EntityFrameworkCore;

namespace HrDatabaseApp.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<EmployeeRecord> EmployeeRecords => Set<EmployeeRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>()
            .HasIndex(user => user.UserName)
            .IsUnique();

        modelBuilder.Entity<AppUser>()
            .HasIndex(user => user.Email)
            .IsUnique();

        modelBuilder.Entity<EmployeeRecord>()
            .HasIndex(employee => employee.EmployeeNo)
            .IsUnique();
    }
}
