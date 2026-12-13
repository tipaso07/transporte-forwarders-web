using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;
using static TransporteForwarders.Api.Modules.Quotes.Presentation.QuoteEndpoints;

namespace TransporteForwarders.Api.Modules.Quotes.Presentation;

public sealed record RequestInput(Guid ClientRequestId, Guid? TariffId, string Origin, string Destination, DateOnly PickupDate, DateOnly DeliveryDate, decimal WeightKg, decimal VolumeM3, string? Description, string? ClientReference, bool RequiresManualReview = false);
public sealed record EditRequestInput(Guid Id, int Version, RequestInput Details);
public sealed record ReviewInput(Guid Id, int Version, string Decision, Guid? VehicleTypeId, decimal? Amount, string? Currency, string? Conditions, DateOnly? OfferValidUntil, string? Note);
public sealed record WorkflowInput(Guid Id, int Version);
public sealed record OrderEditInput(Guid Id, int Version, string? Description, string? ClientReference, string? PurchaseOrder, string? GuideReference, string? Sender, string? PickupAddress, string? Recipient, string? DeliveryAddress, int? PackagesCount);

public static class QuoteWorkflowEndpoints
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/requests", ListRequests);
        group.MapPost("/requests", Create).RequireRateLimiting("quote");
        group.MapPost("/requests-edit", Edit).RequireRateLimiting("quote");
        group.MapPost("/requests-review", Review).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapPost("/requests-accept", Accept).RequireRateLimiting("quote");
        group.MapPost("/requests-convert", Convert).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapGet("/orders", ListOrders);
        group.MapPost("/orders-edit", EditOrder).RequireAuthorization("Operations").RequireRateLimiting("quote");
    }

    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static bool Ops(ClaimsPrincipal user) => user.IsInRole(PortalRoles.Operations);
    private static IQueryable<Guid> Companies(ClaimsPrincipal user, PortalDbContext db) =>
        db.Memberships.Where(m => m.UserId == Actor(user) && m.IsActive && m.Company.IsActive).Select(m => m.CompanyId);
    private static IQueryable<QuoteRequest> Scope(ClaimsPrincipal user, PortalDbContext db) =>
        Ops(user) ? db.QuoteRequests : db.QuoteRequests.Where(q => Companies(user, db).Contains(q.CompanyId));
    private static IQueryable<TransportOrder> OrderScope(ClaimsPrincipal user, PortalDbContext db) =>
        Ops(user) ? db.TransportOrders : db.TransportOrders.Where(o => Companies(user, db).Contains(o.CompanyId));
    private static Task<bool> ClientCanAct(ClaimsPrincipal user, PortalDbContext db, QuoteRequest q, CancellationToken ct) =>
        db.Memberships.AnyAsync(m => m.UserId == Actor(user) && m.CompanyId == q.CompanyId && m.IsActive && m.Company.IsActive, ct);
    private static string Text(string? value) => (value ?? "").Trim();
    private static IResult Conflict(string message) => Results.Conflict(new { message });
    private static bool ValidAmount(decimal value) => value > 0 && value <= 100000000 && decimal.Round(value, 2) == value;
    private static bool ValidRequest(RequestInput d) =>
        ValidPlace(Place(d.Origin)) && ValidPlace(Place(d.Destination)) && Place(d.Origin) != Place(d.Destination) &&
        d.PickupDate >= Today && d.DeliveryDate >= d.PickupDate && d.DeliveryDate <= Today.AddDays(90) &&
        d.WeightKg > 0 && d.WeightKg <= 100000 && decimal.Round(d.WeightKg, 2) == d.WeightKg &&
        d.VolumeM3 > 0 && d.VolumeM3 <= 1000 && decimal.Round(d.VolumeM3, 3) == d.VolumeM3 &&
        Text(d.Description).Length <= 500 && Text(d.ClientReference).Length <= 100 && (!d.RequiresManualReview || d.TariffId is null);

    private static IQueryable<Vehicle> Available(PortalDbContext db, Guid type, DateOnly pickup, DateOnly delivery, decimal weight, decimal volume)
    {
        var today = Today;
        var start = StartOfDay(pickup).ToUniversalTime();
        var end = StartOfDay(delivery.AddDays(1)).ToUniversalTime();
        return db.Vehicles.Where(v => v.TypeId == type && v.IsActive && v.State == "available" && v.Type.IsActive &&
            v.Type.MaxWeightKg >= weight && v.Type.MaxVolumeM3 >= volume &&
            !db.TransportOrders.Any(o => o.VehicleId == v.Id && o.DeliveryDate < today && o.State != "delivered" && o.State != "cancelled") &&
            !db.VehicleBlocks.Any(b => b.VehicleId == v.Id && b.IsActive && b.StartsAt < end && b.EndsAt > start));
    }

    private static object QuoteSnapshot(QuoteRequest q) => new { q.Origin, q.Destination, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3,
        q.Description, q.ClientReference, q.TariffId, q.SpotOpportunityId, q.VehicleTypeId, q.Amount, q.Currency, q.Conditions, q.OfferValidUntil, q.State, q.ReviewNote, q.Version };
    private static object OrderSnapshot(TransportOrder o) => new { o.Description, o.ClientReference, o.PurchaseOrder, o.GuideReference, o.Sender,
        o.PickupAddress, o.Recipient, o.DeliveryAddress, o.PackagesCount, o.Version };
    private static void Event(PortalDbContext db, ClaimsPrincipal user, QuoteRequest q, string action, object snapshot, Guid? orderId = null)
    {
        db.WorkflowEvents.Add(new WorkflowEvent { QuoteId = q.Id, OrderId = orderId, ActorUserId = Actor(user), Action = action, Snapshot = JsonSerializer.Serialize(snapshot) });
        db.AuditEvents.Add(new AuditEvent { ActorUserId = Actor(user), CompanyId = q.CompanyId, ResourceId = orderId ?? q.Id, Action = action });
    }

    private static async Task<IResult> ListRequests(ClaimsPrincipal user, PortalDbContext db, int? page, CancellationToken ct)
    {
        if (!Ops(user) && !await Companies(user, db).AnyAsync(ct)) return Results.Forbid();
        var actor = Actor(user);
        var today = Today;
        var offset = Math.Clamp(page ?? 1, 1, 10000) - 1;
        var items = await Scope(user, db).AsNoTracking().OrderByDescending(q => q.CreatedAt).ThenBy(q => q.Id).Skip(offset * 50).Take(51)
            .Select(q => new { q.Id, Company = q.Company.LegalName, q.Origin, q.Destination, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3,
                q.Description, q.ClientReference, q.SpotOpportunityId, q.VehicleTypeId, Model = q.VehicleType == null ? null : q.VehicleType.Name,
                q.Amount, q.Currency, q.Conditions, q.OfferValidUntil, q.State, q.ReviewNote, q.Version, q.CreatedAt,
                OrderNumber = q.Order == null ? (long?)null : q.Order.Number,
                CanEdit = q.State == "pending" || q.State == "rejected" || ((q.State == "approved" || q.State == "accepted") && (q.OfferValidUntil < today || q.PickupDate < today)),
                CanAct = db.Memberships.Any(m => m.UserId == actor && m.CompanyId == q.CompanyId && m.IsActive && m.Company.IsActive)
            }).ToListAsync(ct);
        return Results.Ok(new { items = items.Take(50), hasMore = items.Count > 50 });
    }

    private static async Task<bool> ApplyDetails(PortalDbContext db, QuoteRequest q, RequestInput input, CancellationToken ct)
    {
        q.Origin = Place(input.Origin); q.Destination = Place(input.Destination); q.PickupDate = input.PickupDate; q.DeliveryDate = input.DeliveryDate;
        q.WeightKg = input.WeightKg; q.VolumeM3 = input.VolumeM3; q.Description = Text(input.Description); q.ClientReference = Text(input.ClientReference);
        q.TariffId = null; q.VehicleTypeId = null; q.Amount = null; q.Currency = null; q.Conditions = ""; q.OfferValidUntil = null; q.ReviewNote = "";
        if (q.SpotOpportunityId.HasValue)
            return input.TariffId is null && await SpotQuoteEndpoints.Matching(db, q).AnyAsync(ct);
        if (input.TariffId is not Guid id) return true;
        var tariff = await db.RouteTariffs.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id && t.IsActive && t.Origin == q.Origin && t.Destination == q.Destination &&
            t.ValidFrom <= q.PickupDate && t.ValidUntil >= q.DeliveryDate && t.VehicleType.IsActive, ct);
        if (tariff is null || !await Available(db, tariff.VehicleTypeId, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3).AnyAsync(ct)) return false;
        q.TariffId = tariff.Id; q.VehicleTypeId = tariff.VehicleTypeId; q.Amount = tariff.Amount; q.Currency = tariff.Currency; q.Conditions = tariff.Conditions;
        return true;
    }

    private static Task<IResult> Create(RequestInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct) =>
        CreateRequest(input, null, user, db, ct);

    internal static Task<IResult> CreateSpot(SpotRequestInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct) =>
        input.OpportunityId == Guid.Empty || input.Details is null || input.Details.TariffId is not null
            ? Task.FromResult(Results.BadRequest(new { message = "Selecciona una oportunidad Spot y revisa los datos." }))
            : CreateRequest(input.Details, input.OpportunityId, user, db, ct);

    private static async Task<IResult> CreateRequest(RequestInput input, Guid? spotOpportunityId,
        ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var companies = await Companies(user, db).Take(2).ToListAsync(ct);
        if (companies.Count == 0) return Results.Forbid();
        if (companies.Count != 1) return Results.BadRequest(new { message = "La cuenta tiene más de una empresa. Solicita definir el acceso operativo." });
        if (input.ClientRequestId == Guid.Empty || !ValidRequest(input)) return Results.BadRequest(new { message = "Revisa los datos de la solicitud." });
        var actor = Actor(user);
        var existing = await db.QuoteRequests.AsNoTracking().Where(q => q.CreatedBy == actor && q.CompanyId == companies[0] && q.ClientRequestId == input.ClientRequestId).Select(q => new { q.Id, q.SpotOpportunityId }).SingleOrDefaultAsync(ct);
        if (existing is not null)
            return existing.SpotOpportunityId == spotOpportunityId ? Results.Ok(new { existing.Id })
                : Conflict("El identificador de solicitud ya se usó para otra cotización.");
        var q = new QuoteRequest { CompanyId = companies[0], CreatedBy = actor, ClientRequestId = input.ClientRequestId, SpotOpportunityId = spotOpportunityId };
        if (!await ApplyDetails(db, q, input, ct)) return Conflict("La alternativa ya no está disponible. Vuelve a consultar o solicita revisión comercial.");
        db.QuoteRequests.Add(q); Event(db, user, q, "quotes.request.created", QuoteSnapshot(q));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { return Conflict("La solicitud ya fue registrada. Consulta Mis solicitudes."); }
        return Results.Created("/api/v1/quotes/requests", new { q.Id });
    }

    private static async Task<QuoteRequest?> LockQuote(PortalDbContext db, Guid id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.quote_requests WHERE "Id" = {id} FOR UPDATE""", ct);
        return await db.QuoteRequests.SingleOrDefaultAsync(q => q.Id == id, ct);
    }

    private static async Task<IResult> Edit(EditRequestInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (input.Details is null || !ValidRequest(input.Details)) return Results.BadRequest(new { message = "Revisa los datos de la solicitud." });
        if (!await Scope(user, db).AnyAsync(q => q.Id == input.Id, ct)) return Results.NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = await LockQuote(db, input.Id, ct);
        if (q is null || (!Ops(user) && !await ClientCanAct(user, db, q, ct))) return Results.NotFound();
        if (q.Version != input.Version || !(q.State is "pending" or "rejected" || (q.State is "approved" or "accepted" && (q.OfferValidUntil < Today || q.PickupDate < Today)))) return Conflict("La solicitud cambió o ya no se puede editar. Recarga el listado.");
        var before = QuoteSnapshot(q);
        if (!await ApplyDetails(db, q, input.Details, ct)) return Conflict("La alternativa elegida ya no está disponible.");
        q.State = "pending"; q.Version++;
        Event(db, user, q, "quotes.request.edited", new { before, after = QuoteSnapshot(q) });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Review(ReviewInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var note = Text(input.Note);
        if (input.Decision is not ("approve" or "reject") || note.Length > 500) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = await LockQuote(db, input.Id, ct);
        if (q is null) return Results.NotFound();
        if (q.Version != input.Version || q.State != "pending") return Conflict("La solicitud ya fue revisada o modificada. Recarga el listado.");
        if (!await db.Companies.AnyAsync(c => c.Id == q.CompanyId && c.IsActive, ct)) return Conflict("La empresa está inactiva.");
        var before = QuoteSnapshot(q);
        if (input.Decision == "reject")
        {
            if (note.Length == 0) return Results.BadRequest(new { message = "Indica el motivo del rechazo." });
            q.State = "rejected";
        }
        else
        {
            var currency = Text(input.Currency);
            var conditions = Text(input.Conditions);
            if (input.VehicleTypeId is not Guid type || input.Amount is not decimal amount || !ValidAmount(amount) ||
                currency is not ("PEN" or "USD") || conditions.Length is < 1 or > 500 ||
                input.OfferValidUntil is not DateOnly until || until < Today || until > q.PickupDate || q.PickupDate < Today)
                return Results.BadRequest(new { message = "Revisa modelo, precio, condiciones y fecha de validez de la oferta." });
            var available = q.SpotOpportunityId.HasValue
                ? await SpotQuoteEndpoints.Matching(db, q).AnyAsync(o => o.SourceOrder.Vehicle.TypeId == type && o.ExpiresOn >= until, ct)
                : await Available(db, type, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3).AnyAsync(ct);
            if (!available)
                return Conflict("No hay una unidad compatible disponible para aprobar esta oferta.");
            if (q.VehicleTypeId != type || q.Amount != amount || q.Currency != currency || q.Conditions != conditions) q.TariffId = null;
            q.VehicleTypeId = type; q.Amount = amount; q.Currency = currency; q.Conditions = conditions; q.OfferValidUntil = until; q.State = "approved";
        }
        q.ReviewNote = note; q.Version++;
        Event(db, user, q, q.State == "approved" ? "quotes.request.approved" : "quotes.request.rejected", new { before, after = QuoteSnapshot(q) });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Accept(WorkflowInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (!await Scope(user, db).AnyAsync(q => q.Id == input.Id, ct)) return Results.NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = await LockQuote(db, input.Id, ct);
        if (q is null || !await ClientCanAct(user, db, q, ct)) return Results.NotFound();
        if (q.Version != input.Version || q.State != "approved" || q.OfferValidUntil is null || q.OfferValidUntil < Today || q.PickupDate < Today)
            return Conflict("La oferta cambió o venció. Solicita una nueva revisión comercial.");
        if (q.SpotOpportunityId.HasValue && !await SpotQuoteEndpoints.Matching(db, q).AnyAsync(ct))
            return Conflict("La oportunidad Spot ya no está disponible.");
        q.State = "accepted"; q.Version++;
        Event(db, user, q, "quotes.request.accepted", QuoteSnapshot(q));
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Convert(WorkflowInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = await LockQuote(db, input.Id, ct);
        if (q is null) return Results.NotFound();
        if (q.State == "converted")
        {
            var existing = await db.TransportOrders.AsNoTracking().Where(o => o.QuoteId == q.Id).Select(o => new { o.Number }).SingleAsync(ct);
            return Results.Ok(new { code = $"TF-{existing.Number:D6}" });
        }
        if (q.Version != input.Version || q.State != "accepted" || q.OfferValidUntil is null || q.OfferValidUntil < Today || q.PickupDate < Today ||
            q.VehicleTypeId is not Guid type || q.Amount is not decimal amount || q.Currency is null)
            return Conflict("Se requiere una oferta vigente aceptada por el cliente.");
        if (!await db.Companies.AnyAsync(c => c.Id == q.CompanyId && c.IsActive, ct)) return Conflict("La empresa está inactiva.");
        var vehicle = q.SpotOpportunityId.HasValue
            ? await SpotQuoteEndpoints.ReserveCandidate(db, q, type, Actor(user), ct)
            : await ReserveStandardCandidate(db, q, type, ct);
        if (vehicle is null) return Conflict("No hay una unidad disponible. No se creó ningún pedido ni reserva.");
        var block = new VehicleBlock { VehicleId = vehicle.Id, StartsAt = StartOfDay(q.PickupDate).ToUniversalTime(), EndsAt = StartOfDay(q.DeliveryDate.AddDays(1)).ToUniversalTime(), Kind = "reservation", CreatedBy = Actor(user) };
        var order = new TransportOrder { QuoteId = q.Id, CompanyId = q.CompanyId, VehicleId = vehicle.Id, VehicleBlockId = block.Id, Model = vehicle.Type.Name,
            Origin = q.Origin, Destination = q.Destination, PickupDate = q.PickupDate, DeliveryDate = q.DeliveryDate, WeightKg = q.WeightKg, VolumeM3 = q.VolumeM3,
            Amount = amount, Currency = q.Currency, Conditions = q.Conditions, Description = q.Description, ClientReference = q.ClientReference };
        db.VehicleBlocks.Add(block); db.TransportOrders.Add(order);
        q.State = "converted"; q.Version++;
        Event(db, user, q, "orders.created", new { quote = QuoteSnapshot(q), state = order.State }, order.Id);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.Created("/api/v1/quotes/orders", new { code = $"TF-{order.Number:D6}" });
    }

    private static async Task<Vehicle?> ReserveStandardCandidate(PortalDbContext db, QuoteRequest q, Guid type, CancellationToken ct)
    {
        // Lock candidates in deterministic order and recheck availability under the lock.
        var candidates = await Available(db, type, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3)
            .OrderBy(v => v.Id).Select(v => v.Id).Take(100).ToListAsync(ct);
        foreach (var id in candidates)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {id} FOR UPDATE""", ct);
            var vehicle = await Available(db, type, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3)
                .Include(v => v.Type).SingleOrDefaultAsync(v => v.Id == id, ct);
            if (vehicle is not null) return vehicle;
        }
        return null;
    }

    private static async Task<IResult> ListOrders(ClaimsPrincipal user, PortalDbContext db, int? page, CancellationToken ct)
    {
        var OpsFlag = Ops(user);
        if (!Ops(user) && !await Companies(user, db).AnyAsync(ct)) return Results.Forbid();
        var offset = Math.Clamp(page ?? 1, 1, 10000) - 1;
        var items = await OrderScope(user, db).AsNoTracking().OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id).Skip(offset * 50).Take(51)
            .Select(o => new { o.Id,o.Number, Company = o.Company.LegalName,o.Model,o.Origin,o.Destination,o.PickupDate,o.DeliveryDate,o.WeightKg,o.VolumeM3,o.Amount,o.Currency,o.Conditions,
                o.Description,o.ClientReference,o.PurchaseOrder,o.GuideReference,o.Sender,o.PickupAddress,o.Recipient,o.DeliveryAddress,o.PackagesCount,o.State,o.Version,o.CreatedAt, DriverId = OpsFlag ? o.DriverId : null, DriverName = OpsFlag && o.Driver != null ? o.Driver.User.FullName : null }).ToListAsync(ct);
        return Results.Ok(new { items = items.Take(50), hasMore = items.Count > 50 });
    }

    private static async Task<IResult> EditOrder(OrderEditInput i, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (Text(i.Description).Length > 500 || Text(i.ClientReference).Length > 100 || Text(i.PurchaseOrder).Length > 100 || Text(i.GuideReference).Length > 100 ||
            Text(i.Sender).Length > 160 || Text(i.Recipient).Length > 160 || Text(i.PickupAddress).Length > 300 || Text(i.DeliveryAddress).Length > 300 ||
            i.PackagesCount is <= 0 or > 1000000) return Results.BadRequest(new { message = "Revisa los datos y los límites de los campos." });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.transport_orders WHERE "Id" = {i.Id} FOR UPDATE""", ct);
        var o = await db.TransportOrders.Include(o => o.Quote).SingleOrDefaultAsync(o => o.Id == i.Id, ct);
        if (o is null) return Results.NotFound();
        if (o.Version != i.Version || o.State is not ("request_registered" or "service_confirmed" or "pickup_scheduled" or "unit_assigned")) return Conflict("El pedido fue modificado o ya está en curso.");
        var before = OrderSnapshot(o);
        o.Description = Text(i.Description); o.ClientReference = Text(i.ClientReference); o.PurchaseOrder = Text(i.PurchaseOrder); o.GuideReference = Text(i.GuideReference);
        o.Sender = Text(i.Sender); o.PickupAddress = Text(i.PickupAddress); o.Recipient = Text(i.Recipient); o.DeliveryAddress = Text(i.DeliveryAddress);
        o.PackagesCount = i.PackagesCount; o.Version++;
        Event(db, user, o.Quote, "orders.details.edited", new { before, after = OrderSnapshot(o) }, o.Id);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Results.NoContent();
    }
}
