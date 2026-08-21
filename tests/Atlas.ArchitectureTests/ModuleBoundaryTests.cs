using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Atlas.ArchitectureTests;

/// <summary>
/// Enforces the module-isolation rule from ADR-001 and docs/ARCHITECTURE.md
/// §6: an Atlas.Modules.* project may reference Atlas.SharedKernel, but
/// never another Atlas.Modules.* project directly — except the edges
/// docs/ARCHITECTURE.md §4's bounded-context table states explicitly:
/// Simulation → Scenarios (initial conditions), Interventions → Simulation
/// (to apply effects), and AI → Simulation/Incidents/Interventions
/// (read-only, via typed tools — Knowledge isn't built yet). Every other
/// module-to-module reference is still forbidden — cross-module
/// interaction happens through the in-process mediator (ADR-002) or a
/// facade interface owned by the providing module. See
/// <see cref="InterventionAiBoundaryTests"/> for the *finer*-grained
/// rule ADR-007 needs on top of this one: AI → Interventions is allowed
/// at the assembly level, but only through one narrow interface.
///
/// Written against raw PE/metadata reading (<see cref="PEReader"/> +
/// <see cref="MetadataReader"/>, both part of the shared framework) rather
/// than NetArchTest.Rules (the package named for this purpose in
/// docs/ARCHITECTURE.md §2) because NetArchTest requires a NuGet restore
/// that wasn't available in the sandbox this Stage 0 scaffold was built in.
/// It also has a real advantage worth keeping even after that restore is
/// possible: reading assembly-reference metadata directly, instead of
/// `Assembly.LoadFrom`, never loads the module DLLs into the test process
/// — so it can't be blocked by an Application Control / AppLocker policy
/// the way a full reflection load can, and it can't accidentally execute
/// module code just by inspecting it.
/// </summary>
public class ModuleBoundaryTests
{
    private static readonly IReadOnlySet<(string From, string To)> AllowedReferences = new HashSet<(string, string)>
    {
        ("Atlas.Modules.Simulation", "Atlas.Modules.Scenarios"),
        ("Atlas.Modules.Interventions", "Atlas.Modules.Simulation"),
        ("Atlas.Modules.AI", "Atlas.Modules.Simulation"),
        ("Atlas.Modules.AI", "Atlas.Modules.Incidents"),
        ("Atlas.Modules.AI", "Atlas.Modules.Interventions"),
    };

    [Fact]
    public void Modules_do_not_reference_other_modules_directly_except_the_documented_exceptions()
    {
        var modulePaths = Directory.GetFiles(AppContext.BaseDirectory, "Atlas.Modules.*.dll");
        Assert.NotEmpty(modulePaths);

        var violations = new List<string>();

        foreach (var path in modulePaths)
        {
            var moduleName = Path.GetFileNameWithoutExtension(path);

            using var stream = File.OpenRead(path);
            using var peReader = new PEReader(stream);
            var metadataReader = peReader.GetMetadataReader();

            var illegalReferences = metadataReader.AssemblyReferences
                .Select(handle => metadataReader.GetString(metadataReader.GetAssemblyReference(handle).Name))
                .Where(name =>
                    name.StartsWith("Atlas.Modules.", StringComparison.Ordinal) &&
                    !string.Equals(name, moduleName, StringComparison.Ordinal) &&
                    !AllowedReferences.Contains((moduleName, name)));

            violations.AddRange(illegalReferences.Select(illegal => $"{moduleName} -> {illegal}"));
        }

        Assert.True(
            violations.Count == 0,
            $"Modules must not reference each other directly (except the documented AllowedReferences). Violations:\n{string.Join('\n', violations)}");
    }
}
