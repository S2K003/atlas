using System.Reflection;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

// Stage 13 (docs/CHANGELOG.md) — CLAUDE.md's rule against promising a
// performance fix before benchmarking, not guessing. ShortRun trades some
// statistical precision for a run that finishes in a few minutes on a dev
// machine instead of BenchmarkDotNet's much longer default job — the
// right tradeoff for "does this look reasonable" on a learning project,
// not for publishing numbers in a paper.
var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddJob(Job.ShortRun.WithWarmupCount(2).WithIterationCount(5));

BenchmarkSwitcher.FromAssembly(Assembly.GetExecutingAssembly()).Run(args, config);
