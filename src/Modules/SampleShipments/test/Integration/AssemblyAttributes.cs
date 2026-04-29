using Xunit;

// All integration tests in this assembly share the same database instance.
// Disable parallel collection execution to prevent Respawn resets from one
// collection interfering with another collection's in-flight tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
