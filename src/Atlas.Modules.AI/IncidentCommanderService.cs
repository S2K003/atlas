using Microsoft.Extensions.AI;

namespace Atlas.Modules.AI;

/// <summary>
/// Orchestrates one question-answering turn in two phases against
/// <see cref="IChatClient"/> (Ollama, via <c>Atlas.Api</c>'s composition
/// root — see that file's comment). <see cref="IncidentCommanderTools"/>'
/// tools are only offered in the first phase, deliberately — confirmed
/// live against Ollama's OpenAI-compatible endpoint with qwen3:8b: a
/// request that sets both <c>tools</c> and a JSON-schema
/// <c>response_format</c> at once doesn't reliably produce a real
/// <c>tool_calls</c> response. The model's own reasoning trace shows it
/// *intending* to call the tool ("I should structure the tool call
/// correctly...") but then just emits fabricated content satisfying the
/// schema instead — confidently wrong numbers, not an empty or error
/// response, which is the dangerous failure mode. Dropping either
/// <c>tools</c> or <c>response_format</c> alone fixes it; this splits the
/// turn into "gather facts with tools, unconstrained" then "restate the
/// findings in the required shape, no tools offered" so each request only
/// ever asks for one of the two at a time. Whether this is an Ollama
/// quirk, a qwen3:8b quirk, or common across small local models is
/// exactly what the eval harness (docs/adr/0012-local-llm-via-ollama.md's
/// Consequences) is meant to track as models change.
/// </summary>
public sealed class IncidentCommanderService(IChatClient chatClient, IncidentCommanderTools tools) : IIncidentCommanderService
{
    private const string SystemInstructions = """
        You are the AI Incident Commander for ATLAS, a real-time simulation of
        the fictional city NOVA's infrastructure — energy, transport,
        healthcare, commerce, communications, and emergency services. You help
        a human operator understand what is happening, why, what happens if
        nobody acts, and what could be done about it.

        Use the available tools to gather real facts before answering: list
        or inspect entities, read the dependency graph, check recent events
        and past incidents, and run what-if simulations to see likely
        outcomes before you claim to know one. Never guess at a fact a tool
        can answer, and never state a number you did not actually get back
        from a tool call.

        You may propose an intervention for a human to review, but you can
        never approve, reject, or apply one yourself — every proposal is
        reviewed by a person before it takes effect. Say so plainly whenever
        you propose one.

        Be honest about uncertainty: distinguish what you actually observed
        from what you're inferring, and reflect that honestly in your
        confidence score (a number from 0.0 to 1.0, never a percentage)
        rather than defaulting to a high one.
        """;

    // Phase 1: tools, no response format — see this class's doc comment.
    // Built once per instance (this class is scoped, so once per request)
    // since AIFunctionFactory.Create does real reflection work per tool.
    private readonly ChatOptions _toolOptions = new()
    {
        Instructions = SystemInstructions,
        Tools =
        [
            AIFunctionFactory.Create(tools.ListEntities),
            AIFunctionFactory.Create(tools.InspectEntity),
            AIFunctionFactory.Create(tools.GetDependencyGraph),
            AIFunctionFactory.Create(tools.GetIncidentTimeline),
            AIFunctionFactory.Create(tools.GetRecentEvents),
            AIFunctionFactory.Create(tools.GetMetrics),
            AIFunctionFactory.Create(tools.RunSimulation),
            AIFunctionFactory.Create(tools.CompareSimulations),
            AIFunctionFactory.Create(tools.FindHistoricalIncidents),
            AIFunctionFactory.Create(tools.EvaluateIntervention),
            AIFunctionFactory.Create(tools.ProposeIntervention),
        ],
    };

    // Phase 2: response format (set by GetResponseAsync<T> itself), no
    // tools — the model is restating findings already in the transcript,
    // not looking anything new up.
    private readonly ChatOptions _structuredOptions = new() { Instructions = SystemInstructions };

    public async Task<IncidentAnalysis> AnalyzeAsync(string question, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);

        List<ChatMessage> messages = [new ChatMessage(ChatRole.User, question)];

        // UseFunctionInvocation (Atlas.Api's composition root) runs its
        // full multi-turn loop here — as many tool calls, across as many
        // round trips, as the model asks for — before returning a normal
        // text response with none pending.
        var toolResponse = await chatClient.GetResponseAsync(messages, _toolOptions, cancellationToken).ConfigureAwait(false);
        messages.AddMessages(toolResponse);

        messages.Add(new ChatMessage(ChatRole.User, "Now summarize your findings in the requested structured format."));

        var structuredResponse = await chatClient.GetResponseAsync<IncidentAnalysis>(messages, _structuredOptions, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!structuredResponse.TryGetResult(out var analysis))
        {
            throw new InvalidOperationException($"The model's response didn't parse into the expected IncidentAnalysis shape. Raw response: {structuredResponse.Text}");
        }

        return analysis;
    }
}
