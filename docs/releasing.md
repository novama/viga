# Releasing

Each package has its own version and is released on its own by pushing its tag; the release
workflow builds, tests and publishes only that package to nuget.org.

1. In a pull request, move the package's `Unreleased` CHANGELOG section to
   `## [x.y.z] - YYYY-MM-DD` and its `PublicAPI.Unshipped.txt` entries to `PublicAPI.Shipped.txt`.
2. After the merge, create the annotated tag `<PackageId>/vx.y.z` on the merge commit and push it.
3. A package that depends on another Viga package depends on the version that package has on the
   same commit, and only a tagged commit gives a release version (any other commit gives a
   prerelease). So release the dependency on the same commit, and push its tag first:
   - `Viga` before `Viga.Hosting`;
   - `Viga.Logging` before `Viga.Logging.Serilog`.

   `Viga.IO`, `Viga.Configuration`, `Viga.Camera` and `Viga.Windows` depend on no other Viga
   package and can be released in any order.
4. Push at most three tags at a time, ideally one per push: GitHub creates no events, and so
   starts no release, for a push of more than three tags. A tag pushed that way can be deleted
   from GitHub and pushed again while it has no release yet.
