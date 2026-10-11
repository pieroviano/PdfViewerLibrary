using Xunit;

// HexEncoding keeps a process-wide mutable static (its lazily populated Dictionary),
// so tests must not run in parallel across collections.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
