# Instructions for AI agents

## Repository facts

- Product: Viga, eight independent NuGet packages (`Viga.*`). Each package lives in
  `src/<PackageId>/` with its own README, CHANGELOG and public API files; its tests live in
  `tests/<PackageId>.Tests/`.
- Target framework: `net10.0` only. Language for everything in the repository: English.
- Package versions are central (`Directory.Packages.props`) and restores use the committed lock
  files. After changing a package version, run `dotnet restore --force-evaluate` and commit the
  updated `packages.lock.json` files.
- Package versions come from tags `<PackageId>/v<semver>` (MinVer); release steps and order are in
  the README's "Releasing" section.
- Design decisions: `docs/adr/`. Measured operating-system behavior: `docs/platform-notes.md`;
  probe again before relying on a behavior that is not recorded there.

## Commits and pull requests

1. Commit subjects in the imperative, starting with a capital letter, without a trailing period,
   at most 72 characters. A change limited to one package starts with its name without `Viga.`
   (`IO: Fix ...`, `Logging.Serilog: Add ...`). No issue tracker: no ticket keys.
2. No co-author lines or AI attribution in commits, pull requests or release notes.
3. Every change reaches `main` through a pull request, squash-merged once the required checks pass.

## Before you finish a change

1. `dotnet build -c Release` with zero warnings.
2. New public API registered in the package's `PublicAPI.Unshipped.txt` (the build's RS0016
   warnings name each missing entry, and the IDE's code fix adds it).
3. `dotnet test -c Release` green.
4. The package `CHANGELOG.md` updated under `Unreleased`.
5. Badges still true: the static badges at the top of each package `README.md` and of the root
   `README.md` name the target framework, platforms and main dependency versions (Serilog major,
   OpenCvSharp minor). Update them when those change.
