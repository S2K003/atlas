using Atlas.Modules.Scenarios;

namespace Atlas.Modules.Simulation;

/// <summary>One hypothetical action to apply to a branch — Stage 8, see <see cref="SimulationWorld.ApplyIntervention"/> for exactly what it does.</summary>
public sealed record WhatIfIntervention(string TargetEntityName, ScheduledEventAction Action, TimeSpan RelativeDelay);

/// <summary>One named hypothetical branch — "Do Nothing" with an empty <see cref="Interventions"/> list is the natural baseline every comparison should include.</summary>
public sealed record WhatIfBranchSpec(string Label, IReadOnlyList<WhatIfIntervention> Interventions);

/// <summary>
/// String-typed counterpart to <see cref="WhatIfIntervention"/> — for
/// callers that shouldn't need a reference to <c>Atlas.Modules.Scenarios</c>
/// just to name an action: <c>Atlas.Api</c>'s <c>WhatIfApi</c> (a wire
/// contract, string over the network either way) and, since Stage 10,
/// <c>Atlas.Modules.AI</c>'s tools (not in docs/ARCHITECTURE.md §4's
/// bounded-context table's allowed edges for Modules.AI, same reasoning
/// as <see cref="ILiveInterventionApplier"/>). <see cref="IWhatIfService.Compare(SimulationWorld,System.Collections.Generic.IReadOnlyList{WhatIfBranchRequest},int)"/>
/// parses the action name once, here, so nobody else has to.
/// </summary>
public sealed record WhatIfInterventionRequest(string TargetEntityName, string Action, TimeSpan RelativeDelay);

public sealed record WhatIfBranchRequest(string Label, IReadOnlyList<WhatIfInterventionRequest> Interventions);
