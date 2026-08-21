using Atlas.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// OpenTelemetry, health checks, service discovery, HTTP resilience —
// docs/ARCHITECTURE.md §12, ADR-008.
builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Stage 7's Replay page is the first thing in Atlas.Web to call
// Atlas.Api over plain HTTP rather than SignalR — everything before it
// (WorldHub, IncidentHub) was push-only. Resilience handlers and service
// discovery come for free from AddServiceDefaults' ConfigureHttpClientDefaults
// above, the same as every Aspire-orchestrated HttpClient gets.
builder.Services.AddHttpClient("AtlasApi", (services, client) =>
{
    var baseUrl = services.GetRequiredService<IConfiguration>()["AtlasApi:BaseUrl"]
        ?? throw new InvalidOperationException("Missing configuration 'AtlasApi:BaseUrl' — see appsettings.Development.json.");
    client.BaseAddress = new Uri(baseUrl);
});

var app = builder.Build();

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
