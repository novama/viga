# Instructions for AI agents

This repository follows two skills from the `ai-skills` repository: **dotnet-conventions**
(`skills/dotnet-conventions/SKILL.md`) for code, layout and releases, and **git-conventions**
(`skills/git-conventions/SKILL.md`) for commits, branches and pull requests. Load them before
working here. If the skills are not installed in your agent, read them from a local clone of
`novama/ai-skills`.

## Repository facts

- Product: Viga, a set of independent NuGet packages (`Viga.*`). Package map and target layout:
  `skills/dotnet-conventions/references/repository-layout.md` in the skill.
- Viga succeeds Novutils 1.x. Legacy sources to port from (read-only): the `novama/Novutils`
  repository (1.x on `main`) and the `novutils-logging` repository. Follow
  `references/porting-legacy.md` in the skill.
- Target framework: `net10.0` only. Language for everything in the repository: English.
- No issue tracker: commit subjects and branch names carry no ticket key prefix.
- Design decisions: `docs/adr/`. Measured operating-system behavior: `docs/platform-notes.md`;
  probe again before relying on a behavior that is not recorded there.

## Before you finish a change

1. `dotnet build -c Release` with zero warnings.
2. New public API registered in `PublicAPI.Unshipped.txt`
   (`scripts/Update-PublicApi.ps1` from the skill).
3. `dotnet test -c Release` green.
4. The package `CHANGELOG.md` updated under `Unreleased`.
5. Badges still true: the static badges at the top of each package `README.md` and of the root
   `README.md` name the target framework, platforms and main dependency versions (Serilog major,
   OpenCvSharp minor). Update them when those change.
