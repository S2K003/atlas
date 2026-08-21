using Atlas.Modules.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Atlas.UnitTests;

/// <summary>
/// Stage 14's conditional AI registration (docs/adr/0013-hosted-ai-configuration.md).
/// <see cref="AIModule.AddAIModule"/>'s <c>aiEnabled:true</c> branch isn't
/// separately unit-tested here — it needs a real <c>IChatClient</c> in the
/// container (<c>Atlas.Api</c>'s composition root, not this module,
/// registers one), so it's covered by the AI evaluation harness
/// (<c>Atlas.EndToEndTests.AIIncidentCommanderEvalTests</c>) instead.
/// </summary>
public class AIModuleTests
{
    [Fact]
    public void AddAIModule_with_ai_disabled_resolves_the_unavailable_stand_in()
    {
        var services = new ServiceCollection();
        services.AddAIModule(aiEnabled: false);
        using var provider = services.BuildServiceProvider();

        var commander = provider.GetRequiredService<IIncidentCommanderService>();

        Assert.IsType<AIUnavailableIncidentCommanderService>(commander);
    }

    [Fact]
    public async Task AIUnavailableIncidentCommanderService_throws_a_clear_typed_exception()
    {
        var commander = new AIUnavailableIncidentCommanderService();

        var exception = await Assert.ThrowsAsync<AIUnavailableException>(() => commander.AnalyzeAsync("What's the status of the power grid?"));

        Assert.Contains("Ai:BaseUrl", exception.Message);
    }
}
