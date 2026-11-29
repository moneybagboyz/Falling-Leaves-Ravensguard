# Ravensguard.Bench

Stopwatch micro-benchmarks for sim hot paths (melee skirmish step, `LightGrid.Compute`). Run: `dotnet run --project tools/Ravensguard.Bench -c Release -- [--iterations 20]`. Prints median and p95; the allocation and operation-count gates of the same two workloads are `BenchGateTests` in the test project (CI runs them); BenchmarkDotNet is not used.
