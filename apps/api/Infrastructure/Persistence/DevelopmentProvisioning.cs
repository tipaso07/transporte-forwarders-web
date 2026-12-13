using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Infrastructure.Persistence;

public static class DevelopmentProvisioning
{
    // Explicit command only, development and isolated loopback DB only. No automatic demo data in production.
    public static async Task ProvisionAsync(WebApplication app, string connection)
    {
        RequireLocalDatabase(app, connection);
        var password = Environment.GetEnvironmentVariable("TF_DEV_FIXTURE_PASSWORD");
        if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Set TF_DEV_FIXTURE_PASSWORD securely.");
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<PortalDbContext>();
        var users = services.GetRequiredService<UserManager<PortalUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { PortalRoles.Administrator, PortalRoles.Operations })
            if (!await roles.RoleExistsAsync(role)) Check(await roles.CreateAsync(new IdentityRole<Guid>(role)));
        foreach (var entry in new[] {
            (Email: "admin@example.invalid", Name: "Administrador de prueba", Role: PortalRoles.Administrator, Company: ""),
            (Email: "operations@example.invalid", Name: "Operaciones de prueba", Role: PortalRoles.Operations, Company: ""),
            (Email: "client-a@example.invalid", Name: "Cliente A de prueba", Role: "", Company: "A"),
            (Email: "client-b@example.invalid", Name: "Cliente B de prueba", Role: "", Company: "B"),
        })
        {
            var user = await users.FindByEmailAsync(entry.Email);
            if (user is null)
            {
                user = new PortalUser { UserName = entry.Email, Email = entry.Email, FullName = entry.Name, EmailConfirmed = true, LockoutEnabled = true };
                Check(await users.CreateAsync(user, password));
            }
            if (entry.Role.Length > 0 && !await users.IsInRoleAsync(user, entry.Role)) Check(await users.AddToRoleAsync(user, entry.Role));
            if (entry.Company.Length == 0) continue;
            var company = await db.Companies.SingleOrDefaultAsync(c => c.TaxId == "TEST-" + entry.Company);
            if (company is null)
            {
                company = new Company { LegalName = "Empresa " + entry.Company + " (prueba)", CountryCode = "PE", TaxId = "TEST-" + entry.Company };
                db.Companies.Add(company);
                await db.SaveChangesAsync();
            }
            if (!await db.Memberships.AnyAsync(m => m.CompanyId == company.Id && m.UserId == user.Id))
                db.Memberships.Add(new CompanyMembership { CompanyId = company.Id, UserId = user.Id, Role = PortalRoles.Customer });
            await db.SaveChangesAsync();
        }
    }
    internal static void RequireLocalDatabase(WebApplication app, string connection)
    {
        if (!IsLocalDatabase(app.Environment, connection))
            throw new InvalidOperationException("Development fixtures require the isolated local database.");
    }

    internal static bool IsLocalDatabase(IWebHostEnvironment environment, string? connection)
    {
        if (!environment.IsDevelopment() || string.IsNullOrWhiteSpace(connection)) return false;
        var cs = new NpgsqlConnectionStringBuilder(connection);
        return cs.Host is "localhost" or "127.0.0.1" &&
            cs.Database is "transfwd_dev" or "transfwd_mfa_dev" or "transfwd_recovery_dev";
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Fixture provisioning failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
    }
}