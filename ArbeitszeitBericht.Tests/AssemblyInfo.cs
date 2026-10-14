// DatabaseService and Properties.Settings keep static state; the tests are fast, so they simply
// run one after the other instead of reasoning about what may overlap.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
