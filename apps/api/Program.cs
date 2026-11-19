using TransporteForwarders.Api.Modules.Tracking.Presentation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseHttpsRedirection();

app.MapHealthChecks("/health");
app.MapTrackingEndpoints();

app.Run();

public partial class Program;
