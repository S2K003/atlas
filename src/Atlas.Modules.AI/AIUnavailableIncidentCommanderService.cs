namespace Atlas.Modules.AI;

/// <summary>
/// A deliberate, labeled stand-in for <see cref="IIncidentCommanderService"/>
/// — registered instead of <see cref="IncidentCommanderService"/> when
/// <c>Atlas.Api</c>'s composition root finds no <c>Ai:BaseUrl</c> configured
/// (docs/adr/0013-hosted-ai-configuration.md), which is the expected,
/// default state of a hosted/cloud deployment (CLAUDE.md's "assume AI
/// will not be used in the hosted version"). This is not a fake or a
/// silent no-op: every call fails loudly with <see cref="AIUnavailableException"/>,
/// which <c>AIApi</c> turns into a clear 503 telling the caller exactly
/// how to enable AI, rather than a raw DI resolution failure or a request
/// that hangs trying to reach a chat endpoint that was never configured.
/// </summary>
public sealed class AIUnavailableIncidentCommanderService : IIncidentCommanderService
{
    public Task<IncidentAnalysis> AnalyzeAsync(string question, CancellationToken cancellationToken = default) =>
        throw new AIUnavailableException();
}
