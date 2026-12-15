using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DiplomaManagementSystem.Web;

internal sealed class DataProtectionKeyDbContext(DbContextOptions<DataProtectionKeyDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys", "public");
    }
}

internal sealed class DataProtectionKeyDesignTimeFactory : IDesignTimeDbContextFactory<DataProtectionKeyDbContext>
{
    public DataProtectionKeyDbContext CreateDbContext(string[] args)
    {
        DbContextOptionsBuilder<DataProtectionKeyDbContext> options = new();
        options.UseNpgsql("Host=localhost;Database=design;Username=design",
            postgres => postgres.MigrationsHistoryTable("__DataProtectionMigrationsHistory", "public"));
        return new DataProtectionKeyDbContext(options.Options);
    }
}
