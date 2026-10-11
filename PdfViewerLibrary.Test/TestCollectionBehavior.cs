using Xunit;

// The library keeps process-wide static state (cached platform detection, encoding tables),
// so the suite runs serially to stay deterministic across repeated runs.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
