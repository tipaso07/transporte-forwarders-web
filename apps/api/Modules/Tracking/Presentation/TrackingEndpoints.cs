namespace TransporteForwarders.Api.Modules.Tracking.Presentation;

public static class TrackingEndpoints
{
    public static IEndpointRouteBuilder MapTrackingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/tracking").WithTags("Tracking");

        group.MapGet("/availability", () => Results.Ok(new
        {
            available = false,
            message = "El seguimiento estará disponible cuando se habilite la extranet."
        })).AllowAnonymous();

        return endpoints;
    }
}
