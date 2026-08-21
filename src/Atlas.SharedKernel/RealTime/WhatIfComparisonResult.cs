namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// One branch's outcome — Stage 8's what-if comparison
/// (<c>POST /api/what-if/compare</c>). Reuses <see cref="ReplayFrame"/>
/// (one per tick the branch was run forward) rather than inventing a
/// parallel shape: a what-if branch and a replayed run are both "a
/// sequence of reconstructed/simulated world states over time" — the
/// only real difference is source (computed live vs. read from the
/// durable log) and that a branch's frames never carry incidents (Stage
/// 8 doesn't run incident detection inside a branch — see
/// <c>WhatIfService</c>'s doc comment for why), so <see cref="ReplayFrame.Incidents"/>
/// is always empty here.
/// </summary>
public sealed record WhatIfBranchResult(string Label, IReadOnlyList<ReplayFrame> Frames);

/// <summary>The full side-by-side result of comparing two or more hypothetical branches from the same starting point.</summary>
public sealed record WhatIfComparisonResult(IReadOnlyList<WhatIfBranchResult> Branches);
