// The ported tests share the build/ and resources/ folders, exactly like the Python suite,
// so they must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
