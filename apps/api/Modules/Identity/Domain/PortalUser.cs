using Microsoft.AspNetCore.Identity;

namespace TransporteForwarders.Api.Modules.Identity.Domain;

public sealed class PortalUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public static class PortalRoles
{
    public const string Operations = "Operations";
    public const string Administrator = "Administrator";
    public const string Customer = "Customer";
    public const string CustomerAdministrator = "CustomerAdministrator";
}