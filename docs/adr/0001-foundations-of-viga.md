# ADR 0001: Foundations of Viga

- Status: Accepted
- Date: 2026-12-01, name and version decided 2026-12-06

## Context

Novutils 1.x (`net8.0;netstandard2.1;net48`, C# 9, nullable off, no tests) and its logging
packages lived in separate repositories to get separate versions. The rewrite consolidates both
lines under one set of conventions. It shares little code with 1.x: most members were rewritten,
renamed, moved to domain namespaces or removed in favor of .NET.

## Decisions

1. **Target framework: `net10.0` only.** Very few consumers still need .NET Framework 4.8;
   supporting it would require polyfills, conditional code and a second CI matrix for every
   change. Novutils 1.x stays on nuget.org for them. A package may add `netstandard2.0` later
   only if a real consumer needs it, documented in its README.
2. **One repository, independent package versions.** MinVer with per-package tag prefixes
   (`<PackageId>/v<semver>`) replaces separate repositories.
3. **A new product, not Novutils 2.0.** The rewrite is published as **Viga** (`Viga.*` package
   IDs and namespaces), starting at **1.0.0**, in a new repository:
   - Novutils 1.x gets no further releases, so keeping its name would only add the question
     "which Novutils?".
   - "Utils" suggests a drawer of loose helpers; the packages are infrastructure an application
     is built on. A *viga* is a load-bearing beam, and the word reads the same in Spanish and
     English.
   - The organization stays out of the IDs (`Viga.IO`, not `Novama.Viga.IO`): shorter `using`
     directives, and the name survives a change of publisher.
   - `Viga.` was free on nuget.org (every planned ID checked, unlisted packages included);
     candidates with registered companies of the same name in software were discarded.
   - Novutils 1.x packages are deprecated on nuget.org pointing to their Viga replacements once
     Viga is released. The package CHANGELOGs are the migration guide.
4. **SemVer, not CalVer**, for all packages.
5. **SDK 10.0.404** pinned in `global.json`; tests run on Microsoft.Testing.Platform.
6. **Conventions are kept by the maintainer outside this repository**, as the source of truth for
   layout, style, API design, testing and release rules; `AGENTS.md` and the README carry what
   applies here.
7. **LF line endings everywhere** (`eol=lf` in `.gitattributes`, CRLF only for Windows scripts;
   `end_of_line = lf` in `.editorconfig`), so the working tree does not depend on `core.autocrlf`.

## Consequences

- Consumers coming from Novutils 1.x face breaking changes (namespaces, `OperationResult`
  replacing `ActionResultBase`, removed members); each package CHANGELOG lists them.
- Every package must ship tests, XML docs, README, CHANGELOG and tracked public API before release.
- The history of the rewrite before the move to this repository is summarized in
  [ADR 0003](0003-quality-process.md) and [platform notes](../platform-notes.md) rather than kept
  commit by commit.
