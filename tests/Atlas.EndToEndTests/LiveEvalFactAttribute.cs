namespace Atlas.EndToEndTests;

/// <summary>
/// A <see cref="FactAttribute"/> that only actually runs when the
/// <c>ATLAS_LIVE_EVAL</c> environment variable is set to <c>"1"</c>.
/// Every test using this needs the real stack running — Atlas.Api,
/// Postgres, RabbitMQ, and Ollama (docs/adr/0012-local-llm-via-ollama.md)
/// — which <c>dotnet test</c> must never require by default (the same
/// "DB/infra-touching things are verified live, not part of the fast test
/// suite" precedent every earlier stage followed, just made structural
/// here instead of just a convention, since this is the first stage with
/// its own dedicated live-evaluation project).
///
/// Run explicitly once the stack is up (docs/adr/0012-local-llm-via-ollama.md,
/// README.md's Prerequisites):
/// <code>
/// # bash
/// ATLAS_LIVE_EVAL=1 dotnet test tests/Atlas.EndToEndTests
///
/// # PowerShell
/// $env:ATLAS_LIVE_EVAL = "1"; dotnet test tests/Atlas.EndToEndTests
/// </code>
/// xunit 2.9's <see cref="FactAttribute"/> only supports a compile-time
/// constant <see cref="FactAttribute.Skip"/> string — this subclass reads
/// the environment variable at attribute-construction time instead, which
/// runs once per test discovery and is the standard xunit v2 pattern for
/// a real runtime-conditional skip without pulling in an extra package.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class LiveEvalFactAttribute : FactAttribute
{
    public LiveEvalFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("ATLAS_LIVE_EVAL") != "1")
        {
            Skip = "Requires the live stack (Atlas.Api + Postgres + RabbitMQ + Ollama). Set ATLAS_LIVE_EVAL=1 to run — see this attribute's doc comment.";
        }
    }
}
