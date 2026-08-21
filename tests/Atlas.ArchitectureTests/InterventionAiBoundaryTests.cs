using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Atlas.ArchitectureTests;

/// <summary>
/// ADR-007's structural human-in-the-loop guarantee: <c>Atlas.Modules.AI</c>
/// is allowed to reference <c>Atlas.Modules.Interventions</c>' *assembly*
/// (<see cref="ModuleBoundaryTests"/> permits that edge, for
/// <c>IInterventionProposer</c>) but must never reference the types that
/// can approve, reject, or apply an intervention — only propose one.
/// <c>ModuleBoundaryTests</c>' assembly-level check can't see this on its
/// own; this test reads <c>Atlas.Modules.AI.dll</c>'s own TypeRef table
/// (still no <c>Assembly.LoadFrom</c> — see <see cref="ModuleBoundaryTests"/>'s
/// doc comment for why that matters on this machine specifically) to
/// confirm the mutating types were never even *mentioned* — a stronger
/// guarantee than "DI never wires it up": this fails even if someone
/// added a constructor parameter for the wrong interface and never got
/// as far as registering it.
/// </summary>
public class InterventionAiBoundaryTests
{
    private static readonly IReadOnlySet<string> ForbiddenInterventionTypes = new HashSet<string>
    {
        "IInterventionStore",
        "InMemoryInterventionStore",
    };

    [Fact]
    public void AI_module_never_references_the_mutating_intervention_types()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Atlas.Modules.AI.dll");
        using var stream = File.OpenRead(path);
        using var peReader = new PEReader(stream);
        var metadataReader = peReader.GetMetadataReader();

        var referencedForbiddenTypes = metadataReader.TypeReferences
            .Select(handle => metadataReader.GetTypeReference(handle))
            .Where(typeRef => metadataReader.GetString(typeRef.Namespace) == "Atlas.Modules.Interventions")
            .Select(typeRef => metadataReader.GetString(typeRef.Name))
            .Where(ForbiddenInterventionTypes.Contains)
            .ToList();

        Assert.True(
            referencedForbiddenTypes.Count == 0,
            $"Atlas.Modules.AI must never reference these Interventions types (ADR-007: propose-only, via IInterventionProposer): {string.Join(", ", referencedForbiddenTypes)}");
    }
}
