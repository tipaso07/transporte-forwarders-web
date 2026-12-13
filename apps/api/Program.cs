using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using System.Threading.RateLimiting;
using System.Net;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Presentation;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Identity.Infrastructure;
using TransporteForwarders.Api.Modules.Identity.Presentation;
using TransporteForwarders.Api.Modules.Tracking.Presentation;
using TransporteForwarders.Api.Modules.Fleet.Presentation;
using TransporteForwarders.Api.Modules.Quotes.Presentation;
using TransporteForwarders.Api.Modules.Drivers.Presentation;
using TransporteForwarders.Api.Modules.Dashboard.Presentation;
using TransporteForwarders.Api.Modules.OrderRecords.Infrastructure;
using TransporteForwarders.Api.Modules.OrderRecords.Presentation;

var builder = WebApplication.CreateBuilder(args);
var dev = builder.Environment.IsDevelopment();
if (!dev && !builder.Configuration.GetValue<bool>("Portal:AllowProductionAccess"))
    throw new InvalidOperationException("Production portal access remains disabled until the security pilot gate is approved.");
var connection = builder.Configuration.GetConnectionString("Portal");
var trackingOrigin = TrackingEndpoints.WebOrigin(builder.Configuration, dev);
var origin = builder.Configuration["Portal:Origin"] ?? (dev ? "http://localhost:3001" : "https://portal.transfwd.pe");
if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure ConnectionStrings__Portal before starting the API.");
if (!dev && (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https"))
    throw new InvalidOperationException("Portal origin must use HTTPS in production.");
if (!dev && (string.IsNullOrWhiteSpace(builder.Configuration["Turnstile:Secret"]) ||
             string.IsNullOrWhiteSpace(builder.Configuration["Turnstile:Hostname"])))
    throw new InvalidOperationException("Configure Turnstile before enabling production authentication.");

builder.Services.AddProblemDetails();
var proxyAddresses = builder.Configuration.GetSection("Proxy:KnownAddresses").Get<string[]>() ?? [];
if (proxyAddresses.Length > 0)
{
    var proxies = proxyAddresses.Select(IPAddress.Parse).ToArray();
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        // Only the immediate trusted proxy can assert the original HTTPS scheme.
        options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var proxy in proxies) options.KnownProxies.Add(proxy);
    });
}
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessCheck>("database", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
builder.Services.AddDbContext<PortalDbContext>(options =>
    options.UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations", "tf")));
var protection = builder.Services.AddDataProtection().SetApplicationName("TransporteForwarders.Portal");
var keyPath = builder.Configuration["DataProtection:KeyPath"];
if (!string.IsNullOrWhiteSpace(keyPath)) protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
else if (!dev) throw new InvalidOperationException("Configure a persistent, access-controlled DataProtection__KeyPath.");

builder.Services.AddIdentity<PortalUser, IdentityRole<Guid>>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequiredUniqueChars = 4;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<PortalDbContext>().AddDefaultTokenProviders();

builder.Services.AddAuthentication().AddCookie(StaffMfaEndpoints.Scheme, cookie =>
{
    cookie.Cookie.Name = StaffMfaEndpoints.CookieName(dev);
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.IsEssential = true;
    cookie.Cookie.SecurePolicy = dev ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    cookie.Cookie.SameSite = SameSiteMode.Strict;
    cookie.Cookie.Path = "/";
    cookie.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    cookie.SlidingExpiration = false;
});
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
    options.OnRefreshingPrincipal = context =>
    {
        // Preserve only the proof set when the server completed the second step.
        if (context.CurrentPrincipal?.HasClaim(StaffMfaEndpoints.MethodClaim, StaffMfaEndpoints.Method) == true &&
            context.NewPrincipal?.Identity is ClaimsIdentity identity)
            identity.AddClaim(new Claim(StaffMfaEndpoints.MethodClaim, StaffMfaEndpoints.Method));
        return Task.CompletedTask;
    };
});
builder.Services.ConfigureApplicationCookie(cookie =>
{
    cookie.Cookie.Name = dev ? "tf.portal.dev" : "__Host-tf.portal";
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.SecurePolicy = dev ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    cookie.Cookie.SameSite = SameSiteMode.Lax;
    cookie.Cookie.Path = "/";
    cookie.ExpireTimeSpan = TimeSpan.FromHours(8);
    cookie.SlidingExpiration = false;
    cookie.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    cookie.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
    cookie.Events.OnValidatePrincipal = async context =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);
        if (context.Principal is null) return;
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<PortalUser>>();
        var user = await users.GetUserAsync(context.Principal);
        if (user is null || !user.IsActive || !user.EmailConfirmed ||
            ((user.TwoFactorEnabled || (StaffMfaEndpoints.Required(builder.Environment, builder.Configuration) &&
                (context.Principal.IsInRole(PortalRoles.Administrator) || context.Principal.IsInRole(PortalRoles.Operations)))) &&
             !context.Principal.HasClaim(StaffMfaEndpoints.MethodClaim, StaffMfaEndpoints.Method)))
            context.RejectPrincipal();
        // Fixed session expiry: security stamp validation must not extend the ticket.
        context.ShouldRenew = false;
    };
});
builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    o.AddPolicy("Administrator", p => p.RequireRole(PortalRoles.Administrator));
    o.AddPolicy("Operations", p => p.RequireRole(PortalRoles.Operations));
    o.AddPolicy("Driver", p => p.RequireRole(PortalRoles.Driver));
    o.AddPolicy("ManageDrivers", p => p.RequireRole(PortalRoles.Operations, PortalRoles.Administrator));
});
builder.Services.AddHttpClient<TurnstileVerifier>(client => client.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddSingleton<RecoveryDeliverySettings>();
builder.Services.AddSingleton<DevelopmentRecoveryMailbox>();
builder.Services.AddSingleton<RecoveryEmailQueue>();
builder.Services.AddHttpClient<ResendRecoveryEmail>(client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(services => services.GetRequiredService<RecoveryDeliverySettings>().Preview
        ? new ResendRecoveryEmail.PreviewHandler()
        : new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHostedService<RecoveryEmailWorker>();
builder.Services.AddSingleton<DocumentStorage>();
builder.Services.AddSingleton<DocumentScanner>();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("quote", http => RateLimitPartition.GetFixedWindowLimiter(http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    o.AddPolicy("document-upload", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("tracking", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
        }));
    o.AddPolicy("mfa", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Items[StaffMfaEndpoints.RateIdentityKey] as string ??
            "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("password-recovery", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 18, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("customer-access", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
        }));
});
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 32 * 1024);

var app = builder.Build();
if (args.Contains("--provision-dev-fixtures", StringComparer.Ordinal))
{
    await DevelopmentProvisioning.ProvisionAsync(app, connection);
    return;
}
if (proxyAddresses.Length > 0) app.UseForwardedHeaders();
if (args.Contains("--issue-staff-mfa", StringComparer.Ordinal) || args.Contains("--replace-staff-mfa", StringComparer.Ordinal))
{
    await StaffMfaProvisioning.IssueAsync(app, connection, args.Contains("--replace-staff-mfa", StringComparer.Ordinal));
    return;
}
if (args.Contains("--read-dev-password-recovery", StringComparer.Ordinal))
{
    await RecoveryMailboxReader.ReadAsync(app, connection);
    return;
}
app.UseExceptionHandler();
if (!dev) { app.UseHsts(); app.UseHttpsRedirection(); }
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) &&
        !HttpMethods.IsOptions(context.Request.Method))
    {
        var expectedOrigin = context.Request.Path == TrackingEndpoints.LookupPath ? trackingOrigin : origin;
        if (context.Request.Headers.Origin.Count != 1 || context.Request.Headers.Origin[0] != expectedOrigin ||
            context.Request.Headers["X-TF-Request"] != "portal")
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.Request.Path == "/api/v1/auth/mfa-enroll" || context.Request.Path == "/api/v1/auth/mfa-verify")
    {
        var pending = await context.AuthenticateAsync(StaffMfaEndpoints.Scheme);
        if (pending.Principal?.FindFirstValue(ClaimTypes.NameIdentifier) is string id)
            context.Items[StaffMfaEndpoints.RateIdentityKey] = "staff:" + id;
    }
    await next();
});
app.UseRateLimiter();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.MapTrackingEndpoints();
app.MapAuthEndpoints();
app.MapCompanyEndpoints();
app.MapCustomerAccessEndpoints();
app.MapMembershipEndpoints();
app.MapFleetEndpoints();
app.MapComplianceEndpoints();
app.MapQuoteEndpoints();
app.MapDriverEndpoints();
app.MapDashboardEndpoints();
var orderRecords = app.MapGroup("/api/v1/order-records/{orderId:guid}").RequireAuthorization().WithTags("OrderRecords");
OrderChangeEndpoints.Map(orderRecords);
OrderDocumentEndpoints.Map(orderRecords);
app.Run();

public partial class Program;