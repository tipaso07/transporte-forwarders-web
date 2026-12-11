using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TransporteForwarders.Api.Infrastructure.Persistence;

public sealed class PortalDbContextFactory : IDesignTimeDbContextFactory<PortalDbContext>
{
    public PortalDbContext CreateDbContext(string[] args)
    {
        // Placeholder only to generate migrations offline; never contains a password.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Portal")
            ?? "Host=localhost;Database=transfwd_dev;Username=transfwd_dev";
        var options = new DbContextOptionsBuilder<PortalDbContext>()
            .UseNpgsql(connection, x => x.MigrationsHistoryTable("__ef_migrations", "tf")).Options;
        return new PortalDbContext(options);
    }
}