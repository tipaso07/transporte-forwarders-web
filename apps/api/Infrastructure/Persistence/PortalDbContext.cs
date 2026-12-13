using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;
using TransporteForwarders.Api.Modules.Drivers.Domain;
using TransporteForwarders.Api.Modules.Tracking.Domain;

using TransporteForwarders.Api.Modules.OrderRecords.Domain;

namespace TransporteForwarders.Api.Infrastructure.Persistence;

public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : IdentityDbContext<PortalUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<PasswordRecovery> PasswordRecoveries => Set<PasswordRecovery>();
    public DbSet<StaffAuthenticator> StaffAuthenticators => Set<StaffAuthenticator>();
    public DbSet<CustomerAccessRequest> CustomerAccessRequests => Set<CustomerAccessRequest>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyMembership> Memberships => Set<CompanyMembership>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<CompanyInvitation> Invitations => Set<CompanyInvitation>();
    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();
    public DbSet<ComplianceDocument> ComplianceDocuments => Set<ComplianceDocument>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleBlock> VehicleBlocks => Set<VehicleBlock>();
    public DbSet<RouteTariff> RouteTariffs => Set<RouteTariff>();
    public DbSet<QuoteRequest> QuoteRequests => Set<QuoteRequest>();
    public DbSet<TransportOrder> TransportOrders => Set<TransportOrder>();
    public DbSet<SpotOpportunity> SpotOpportunities => Set<SpotOpportunity>();
    public DbSet<WorkflowEvent> WorkflowEvents => Set<WorkflowEvent>();
    public DbSet<OrderTrackingCredential> TrackingCredentials => Set<OrderTrackingCredential>();
    public DbSet<DriverAccount> Drivers => Set<DriverAccount>();
    public DbSet<DriverInvitation> DriverInvitations => Set<DriverInvitation>();

    public DbSet<OrderChange> OrderChanges => Set<OrderChange>();
    public DbSet<OrderChangeEvent> OrderChangeEvents => Set<OrderChangeEvent>();
    public DbSet<OrderDocument> OrderDocuments => Set<OrderDocument>();

    internal Task LockIdentityUserAsync(Guid id, CancellationToken ct) =>
        Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.identity_users WHERE "Id" = {id} FOR UPDATE""", ct);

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
        b.Entity<PasswordRecovery>(e =>
        {
            e.ToTable("password_recoveries");
            e.HasKey(x => x.UserId);
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.SecurityStamp).HasMaxLength(256);
            e.Property(x => x.ProtectedDevelopmentLink).HasMaxLength(1024);
            e.Property(x => x.ProtectedDelivery).HasMaxLength(2048);
            e.HasIndex(x => x.DeliveryAfter).HasFilter("\"DeliveryId\" IS NOT NULL");
            e.HasIndex(x => x.TokenHash).IsUnique().HasFilter("\"TokenHash\" IS NOT NULL");
            e.HasOne<PortalUser>().WithOne().HasForeignKey<PasswordRecovery>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<StaffAuthenticator>(e =>
        {
            e.ToTable("staff_authenticators");
            e.HasKey(x => x.UserId);
            e.Property(x => x.ProtectedKey).HasMaxLength(1024);
            e.Property(x => x.ChallengeHash).HasMaxLength(64);
            e.Property(x => x.SetupChallengeHash).HasMaxLength(64);
            e.Property(x => x.EnrollmentHash).HasMaxLength(64);
            e.HasOne<PortalUser>().WithOne().HasForeignKey<StaffAuthenticator>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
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
                "\"Role\" = 'Customer'"));
            e.HasKey(x => new { x.CompanyId, x.UserId });
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.UserId, x.IsActive });
            e.HasIndex(x => x.CompanyId).IsUnique().HasFilter("\"IsActive\"");
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("\"IsActive\"");
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CompanyInvitation>(e =>
        {
            e.ToTable("company_invitations", t => t.HasCheckConstraint("ck_invitation_role",
                "\"Role\" = 'Customer'"));
            e.Property(x => x.Email).HasMaxLength(254).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(254).IsRequired();
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.NormalizedEmail });
            e.HasIndex(x => x.CompanyId).IsUnique().HasFilter("\"AcceptedAt\" IS NULL AND \"RevokedAt\" IS NULL");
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
        b.Entity<ComplianceDocument>(e =>
        {
            e.ToTable("compliance_documents", t => t.HasCheckConstraint("ck_compliance_document_subject",
                """("Kind" IN ('soat', 'inspection') AND "VehicleId" IS NOT NULL AND "DriverId" IS NULL AND "LicenseCategory" IS NULL) OR ("Kind" = 'license' AND "DriverId" IS NOT NULL AND "VehicleId" IS NULL AND "LicenseCategory" IS NOT NULL)"""));
            e.Property(x => x.Kind).HasMaxLength(12);
            e.Property(x => x.DocumentNumber).HasMaxLength(60);
            e.Property(x => x.LicenseCategory).HasMaxLength(20);
            e.HasIndex(x => new { x.VehicleId, x.Kind }).IsUnique().HasFilter(""" "IsCurrent" AND "VehicleId" IS NOT NULL """);
            e.HasIndex(x => new { x.DriverId, x.Kind }).IsUnique().HasFilter(""" "IsCurrent" AND "DriverId" IS NOT NULL """);
            e.HasOne<Vehicle>().WithMany().HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DriverAccount>().WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.RecordedBy).OnDelete(DeleteBehavior.Restrict);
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
        b.HasSequence<long>("order_code_seq", "tf").StartsAt(1);
        b.Entity<SpotOpportunity>(e =>
        {
            e.ToTable("spot_opportunities", t =>
            {
                t.HasCheckConstraint("ck_spot_state", "\"State\" IN ('published','withdrawn','used')");
                t.HasCheckConstraint("ck_spot_window", "\"AvailableFrom\" <= \"AvailableUntil\" AND \"ExpiresOn\" <= \"AvailableUntil\"");
                t.HasCheckConstraint("ck_spot_capacity", "\"MaxWeightKg\" > 0 AND \"MaxVolumeM3\" > 0");
            });
            e.Property(x => x.State).HasMaxLength(16);
            e.Property(x => x.Destination).HasMaxLength(100);
            e.Property(x => x.MaxWeightKg).HasPrecision(12, 2);
            e.Property(x => x.MaxVolumeM3).HasPrecision(12, 3);
            e.HasIndex(x => new { x.Destination, x.ExpiresOn, x.AvailableFrom }).HasFilter("\"State\" = 'published'");
            e.HasIndex(x => new { x.SourceOrderId, x.State });
            e.HasIndex(x => x.SourceOrderId).IsUnique().HasFilter("\"State\" = 'used'");
            e.HasOne(x => x.SourceOrder).WithMany().HasForeignKey(x => x.SourceOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.PublishedBy).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<QuoteRequest>(e =>
        {
            e.ToTable("quote_requests", t =>
            {
                t.HasCheckConstraint("ck_quote_state", "\"State\" IN ('pending','approved','accepted','rejected','converted')");
                t.HasCheckConstraint("ck_quote_window", "\"PickupDate\" <= \"DeliveryDate\"");
                t.HasCheckConstraint("ck_quote_capacity", "\"WeightKg\" > 0 AND \"VolumeM3\" > 0");
                t.HasCheckConstraint("ck_quote_amount", "\"Amount\" IS NULL OR \"Amount\" > 0");
                t.HasCheckConstraint("ck_quote_currency", "\"Currency\" IS NULL OR \"Currency\" IN ('PEN','USD')");
            });
            e.Property(x => x.Origin).HasMaxLength(100);
            e.Property(x => x.Destination).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.ClientReference).HasMaxLength(100);
            e.Property(x => x.Conditions).HasMaxLength(500);
            e.Property(x => x.ReviewNote).HasMaxLength(500);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.State).HasMaxLength(16);
            e.Property(x => x.WeightKg).HasPrecision(12, 2);
            e.Property(x => x.VolumeM3).HasPrecision(12, 3);
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasIndex(x => new { x.CreatedBy, x.ClientRequestId }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.CreatedAt, x.Id });
            e.HasIndex(x => new { x.State, x.CreatedAt });
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<RouteTariff>().WithMany().HasForeignKey(x => x.TariffId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SpotOpportunity>().WithMany().HasForeignKey(x => x.SpotOpportunityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.VehicleType).WithMany().HasForeignKey(x => x.VehicleTypeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<TransportOrder>(e =>
        {
            e.ToTable("transport_orders", t =>
            {
                t.HasCheckConstraint("ck_order_state", "\"State\" IN ('request_registered','service_confirmed','pickup_scheduled','unit_assigned','cargo_picked_up','in_transit','at_destination','delivered','cancelled')");
                t.HasCheckConstraint("ck_order_window", "\"PickupDate\" <= \"DeliveryDate\"");
                t.HasCheckConstraint("ck_order_amount_capacity", "\"Amount\" > 0 AND \"WeightKg\" > 0 AND \"VolumeM3\" > 0");
                t.HasCheckConstraint("ck_order_packages", "\"PackagesCount\" IS NULL OR \"PackagesCount\" > 0");
            });
            e.Property(x => x.Number).HasDefaultValueSql("nextval('tf.order_code_seq')");
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.QuoteId).IsUnique();
            e.HasIndex(x => x.VehicleBlockId).IsUnique();
            e.HasIndex(x => new { x.DriverId, x.State, x.PickupDate });
            e.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CompanyId, x.CreatedAt, x.Id });
            e.Property(x => x.Origin).HasMaxLength(100);
            e.Property(x => x.Destination).HasMaxLength(100);
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.State).HasMaxLength(32);
            e.Property(x => x.Conditions).HasMaxLength(500);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.ClientReference).HasMaxLength(100);
            e.Property(x => x.PurchaseOrder).HasMaxLength(100);
            e.Property(x => x.GuideReference).HasMaxLength(100);
            e.Property(x => x.Sender).HasMaxLength(160);
            e.Property(x => x.Recipient).HasMaxLength(160);
            e.Property(x => x.PickupAddress).HasMaxLength(300);
            e.Property(x => x.DeliveryAddress).HasMaxLength(300);
            e.Property(x => x.WeightKg).HasPrecision(12, 2);
            e.Property(x => x.VolumeM3).HasPrecision(12, 3);
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne(x => x.Quote).WithOne(x => x.Order).HasForeignKey<TransportOrder>(x => x.QuoteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Vehicle).WithMany().HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<VehicleBlock>().WithMany().HasForeignKey(x => x.VehicleBlockId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<OrderTrackingCredential>(e =>
        {
            e.ToTable("order_tracking_credentials", t =>
                t.HasCheckConstraint("ck_order_tracking_credential", "octet_length(\"SecretHash\") = 32 AND \"ExpiresAt\" > \"IssuedAt\" AND \"Version\" > 0"));
            e.HasKey(x => x.OrderId);
            e.Property(x => x.OrderId).ValueGeneratedNever();
            e.HasOne(x => x.Order).WithOne().HasForeignKey<OrderTrackingCredential>(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkflowEvent>(e =>
        {
            e.ToTable("workflow_events");
            e.Property(x => x.Action).HasMaxLength(80);
            e.Property(x => x.Snapshot).HasColumnType("jsonb");
            e.HasIndex(x => new { x.QuoteId, x.OccurredAt });
            e.HasIndex(x => new { x.OrderId, x.Action, x.OccurredAt });
            e.HasOne<QuoteRequest>().WithMany().HasForeignKey(x => x.QuoteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TransportOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<DriverAccount>(e =>
        {
            e.ToTable("driver_accounts");
            e.HasKey(x => x.UserId);
            e.HasOne(x => x.User).WithOne().HasForeignKey<DriverAccount>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<DriverInvitation>(e =>
        {
            e.ToTable("driver_invitations");
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.NormalizedEmail).HasMaxLength(254);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.NormalizedEmail).IsUnique().HasFilter("\"AcceptedAt\" IS NULL AND \"RevokedAt\" IS NULL");
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.InvitedBy).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<OrderChange>(e =>
        {
            e.ToTable("order_change_requests", t =>
            {
                t.HasCheckConstraint("ck_order_change_field", "\"Field\" IN ('clientReference','pickupAddress','deliveryAddress')");
                t.HasCheckConstraint("ck_order_change_state", "\"State\" IN ('pending','needs_info','approved','rejected','withdrawn')");
                t.HasCheckConstraint("ck_order_change_version", "\"Version\" BETWEEN 1 AND 24");
            });
            e.Property(x => x.Field).HasMaxLength(20);
            e.Property(x => x.State).HasMaxLength(16);
            e.Property(x => x.OriginalValue).HasMaxLength(300);
            e.Property(x => x.ProposedValue).HasMaxLength(300);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasIndex(x => new { x.OrderId, x.UpdatedAt, x.Id });
            e.HasIndex(x => new { x.OrderId, x.RequestedBy, x.RequestKey }).IsUnique();
            e.HasIndex(x => new { x.OrderId, x.Field }).IsUnique().HasFilter("\"State\" IN ('pending','needs_info')");
            e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<OrderChangeEvent>(e =>
        {
            e.ToTable("order_change_events");
            e.Property(x => x.Action).HasMaxLength(12);
            e.Property(x => x.Message).HasMaxLength(600);
            e.HasIndex(x => new { x.ChangeId, x.Version }).IsUnique();
            e.HasOne<OrderChange>().WithMany(x => x.Events).HasForeignKey(x => x.ChangeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<OrderDocument>(e =>
        {
            e.ToTable("order_documents", t =>
            {
                t.HasCheckConstraint("ck_order_document_state", "\"State\" IN ('uploading','quarantined','available','rejected','archived','failed')");
                t.HasCheckConstraint("ck_order_document_visibility", "\"Visibility\" IN ('client','internal')");
                t.HasCheckConstraint("ck_order_document_category", "\"Category\" IN ('guide','proof','photo','receipt')");
                t.HasCheckConstraint("ck_order_document_size", "\"SizeBytes\" BETWEEN 5 AND 4194304");
                t.HasCheckConstraint("ck_order_document_type", "\"ContentType\" IN ('application/pdf','image/jpeg','image/png')");
            });
            e.Property(x => x.FileName).HasMaxLength(160);
            e.Property(x => x.ContentType).HasMaxLength(32);
            e.Property(x => x.Category).HasMaxLength(12);
            e.Property(x => x.Visibility).HasMaxLength(12);
            e.Property(x => x.State).HasMaxLength(16);
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasIndex(x => new { x.OrderId, x.CreatedAt, x.Id });
            e.HasIndex(x => new { x.OrderId, x.CreatedAt, x.Id }, "IX_order_documents_client_visible")
                .HasFilter("\"State\" = 'available' AND \"Visibility\" = 'client'");
            e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UploadedBy).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CustomerAccessRequest>(e =>
        {
            e.ToTable("customer_access_requests");
            e.Property(x => x.LegalName).HasMaxLength(200);
            e.Property(x => x.CountryCode).HasMaxLength(2);
            e.Property(x => x.TaxId).HasMaxLength(40);
            e.Property(x => x.ContactName).HasMaxLength(160);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Phone).HasMaxLength(32);
            e.Property(x => x.ReviewedAt).IsConcurrencyToken();
            e.HasIndex(x => new { x.CountryCode, x.TaxId, x.Email }).IsUnique().HasFilter("\"ReviewedAt\" IS NULL");
            e.HasIndex(x => new { x.CreatedAt, x.Id }).HasFilter("\"ReviewedAt\" IS NULL");
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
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
        if (ChangeTracker.Entries<AuditEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<WorkflowEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<OrderChangeEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit events are append-only.");
    }
}