using Atlas.Web.Components;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

// OpenTelemetry, health checks, service discovery, HTTP resilience —
// docs/ARCHITECTURE.md §12, ADR-008.
builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Stage 14 follow-up (docs/CHANGELOG.md) — confirmed live on Render:
// pages that go quiet after their initial load (Replay, What-If,
// Incidents, Resilience Lab — no more server-to-client traffic once the
// first fetch completes) silently stopped responding to any further
// click or dropdown change, while City View (which gets a WorldHub push
// every single second from the live tick loop) stayed responsive the
// whole time. That's the signature of an idle WebSocket getting quietly
// dropped by a hosting platform's own reverse proxy — SignalR's default
// KeepAliveInterval (15s) already exists specifically to survive this on
// most infrastructure, but a free-tier proxy's own idle window can be
// tighter. This is Blazor Server's own circuit hub (browser <-> this
// process) specifically — the connection every click/dropdown-change on
// every InteractiveServer page depends on.
builder.Services.Configure<HubOptions>(options =>
{
    options.KeepAliveInterval = TimeSpan.FromSeconds(5);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(15);
});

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
