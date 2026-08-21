using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;

// Runs the simulation engine standalone — useful for headless dev/testing
// without a dashboard. Stage 3 runs the primary instance inside Atlas.Api
// instead (ADR-011, so it's in the same process as the SignalR hub);
// don't run this alongside Atlas.Api expecting one shared view — each
// hosts its own independent simulation world.
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddScenariosModule(builder.Configuration);
builder.Services.AddSimulationEngine(builder.Configuration);

var host = builder.Build();

// Auto-starts the same default scenario Atlas.Api does — see its
// Program.cs for why. Looking up "Normal Day" by Id never touches
// Postgres (it's a built-in, matched before any query runs — see
// ScenarioRepository.FindByIdAsync), so this works even without a live
// database, same as Atlas.Api.
using (var scope = host.Services.CreateScope())
{
    var scenarioRepository = scope.ServiceProvider.GetRequiredService<IScenarioRepository>();
    var scenario = await scenarioRepository.FindByIdAsync(BuiltInScenarios.NormalDay.Id)
        ?? throw new InvalidOperationException("Built-in scenario 'Normal Day' was not found.");
    scope.ServiceProvider.GetRequiredService<ScenarioRunner>().Start(scenario);
}

host.Run();
