// Hangfire keeps its job storage in a process-wide static (JobStorage.Current). Each test class
// boots its own API + containers, so classes must run one after another, not in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
