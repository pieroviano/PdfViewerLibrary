using Xunit;

// FilterFactory, SecurityHandlers.Standard and PdfLog are process-wide, so the suite runs serially.
// Tests that replace any of them must restore it afterwards.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
