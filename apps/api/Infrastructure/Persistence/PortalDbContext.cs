using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;

namespace TransporteForwarders.Api.Infrastructure.Persistence;

public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : IdentityDbContext<PortalUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyMembership> Memberships => Set<CompanyMembership>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<CompanyInvitation> Invitations => Set<CompanyInvitation>();
    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleBlock> VehicleBlocks => Set<VehicleBlock>();
    public DbSet<RouteTariff> RouteTariffs => Set<RouteTariff>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("tf");
        b.Entity<PortalUser>(e =>
        {
            e.ToTable("identity_users");
            e.Property(u => u.FullName).HasMaxLength(160).IsRequired();
            e.HasIndex(u => u.NormalizedEmail).IsUnique();
        });
        b.Entity<IdentityRole<Guid>>().ToTable("identity_roles");
        b.Entity<IdentityUserRole<Guid>>().ToTable("identity_user_roles");
        b.Entity<IdentityUserClaim<Guid>>().ToTable("identity_user_claims");
        b.Entity<IdentityRoleClaim<Guid>>().ToTable("identity_role_claims");
        b.Entity<IdentityUserLogin<Guid>>().ToTable("identity_user_logins");
        b.Entity<IdentityUserToken<Guid>>().ToTable("identity_user_tokens");
        b.Entity<Company>(e =>
        {
            e.ToTable("companies");
            e.Property(x => x.LegalName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.TaxId).HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.CountryCode, x.TaxId }).IsUnique();
        });
        b.Entity<CompanyMembership>(e =>
        {
            e.ToTable("company_memberships", t => t.HasCheckConstraint("ck_membership_role",
                "\"Role\" IN ('Customer','CustomerAdministrator')"));
            e.HasKey(x => new { x.CompanyId, x.UserId });
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.UserId, x.IsActive });
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CompanyInvitation>(e =>
        {
            e.ToTable("company_invitations", t => t.HasCheckConstraint("ck_invitation_role",
                "\"Role\" IN ('Customer','CustomerAdministrator')"));
            e.Property(x => x.Email).HasMaxLength(254).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(254).IsRequired();
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.NormalizedEmail });
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.InvitedBy).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<VehicleType>(e =>
        {
            e.ToTable("vehicle_types", t => t.HasCheckConstraint("ck_vehicle_type_capacity",
                "\"MaxWeightKg\" > 0 AND \"MaxVolumeM3\" > 0"));
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.MaxWeightKg).HasPrecision(12, 2);
            e.Property(x => x.MaxVolumeM3).HasPrecision(12, 3);
            e.HasIndex(x => x.Name).IsUnique();
        });
        b.Entity<Vehicle>(e =>
        {
            e.ToTable("vehicles", t => t.HasCheckConstraint("ck_vehicle_state",
                "\"State\" IN ('available','assigned','maintenance','inactive')"));
            e.Property(x => x.Plate).HasMaxLength(16).IsRequired();
            e.Property(x => x.State).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.Plate).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.State, x.TypeId });
            e.HasOne(x => x.Type).WithMany().HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<VehicleBlock>(e =>
        {
            e.ToTable("vehicle_blocks", t =>
            {
                t.HasCheckConstraint("ck_block_window", "\"StartsAt\" < \"EndsAt\"");
                t.HasCheckConstraint("ck_block_kind", "\"Kind\" IN ('service','maintenance','reservation')");
            });
            e.Property(x => x.Kind).HasMaxLength(16).IsRequired();
            e.HasIndex(x => new { x.VehicleId, x.StartsAt, x.EndsAt }).HasFilter("\"IsActive\"");
            e.HasOne(x => x.Vehicle).WithMany().HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<RouteTariff>(e =>
        {
            e.ToTable("route_tariffs", t =>
            {
                t.HasCheckConstraint("ck_tariff_amount", "\"Amount\" > 0");
                t.HasCheckConstraint("ck_tariff_currency", "\"Currency\" IN ('PEN','USD')");
                t.HasCheckConstraint("ck_tariff_window", "\"ValidFrom\" <= \"ValidUntil\"");
            });
            e.Property(x => x.Origin).HasMaxLength(100).IsRequired();
            e.Property(x => x.Destination).HasMaxLength(100).IsRequired();
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Conditions).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.Origin, x.Destination, x.VehicleTypeId, x.Currency }).IsUnique().HasFilter("\"IsActive\"");
            e.HasOne(x => x.VehicleType).WithMany().HasForeignKey(x => x.VehicleTypeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<AuditEvent>(e =>
        {
            e.ToTable("audit_events");
            e.Property(x => x.Action).HasMaxLength(80).IsRequired();
            e.HasIndex(x => new { x.CompanyId, x.OccurredAt });
            e.HasIndex(x => new { x.ActorUserId, x.OccurredAt });
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CheckAudit();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CheckAudit();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
    private void CheckAudit()
    {
        if (ChangeTracker.Entries<AuditEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit events are append-only.");
    }
}