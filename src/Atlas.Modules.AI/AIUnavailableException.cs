namespace Atlas.Modules.AI;

/// <summary>
/// Thrown by <see cref="AIUnavailableIncidentCommanderService"/> — the AI
/// Incident Commander was asked a question in an environment where no
/// <c>IChatClient</c> is configured (docs/adr/0013-hosted-ai-configuration.md).
/// Deliberately its own <see cref="Exception"/> subtype, not a reused
/// <see cref="InvalidOperationException"/> (which <see cref="IncidentCommanderService"/>
/// already throws for "the model's reply didn't parse") — a structurally
/// distinct type, not just an order-sensitive catch clause, is what lets
/// <c>Atlas.Api</c>'s <c>AIApi</c> tell "AI isn't configured here" (503, an
/// environment fact) apart from "AI is configured but the model
/// misbehaved" (502, a runtime failure of an external dependency) —
/// different problems with different operator responses.
/// </summary>
public sealed class AIUnavailableException()
    : Exception("The AI Incident Commander is not configured in this environment. Set the \"Ai:BaseUrl\" configuration key (and optionally \"Ai:Model\"/\"Ai:ApiKey\") to an OpenAI-compatible chat completions endpoint to enable it.");
