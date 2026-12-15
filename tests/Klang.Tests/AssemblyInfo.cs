using Xunit;

// Clipboard tests share one in-memory fake clipboard (static state and a single
// transaction gate). Serial execution keeps those tests deterministic.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
