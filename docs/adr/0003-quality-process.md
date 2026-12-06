# ADR 0003: How Viga is verified

- Status: Accepted
- Date: 2026-12-06

## Context

Passing unit tests did not mean the code was right. While the packages were written, every round
of independent probing after the tests passed still found real defects: argument injection through
`cmd.exe`, a marshaler that followed file bytes as a pointer, regular expressions that backtracked
on untrusted input, overflows at `int.MaxValue`, surrogate pairs split in half, and operating
systems that do not report what their documentation suggests. This ADR records the process that
found them, so later packages are held to the same bar.

## Decisions

1. **Independent review after the tests pass.** A reviewer who did not write the code probes it,
   each round with a technique the earlier ones did not use: security review, a member-by-member
   contract audit, seeded fuzzing against invariants, and a review of the previous round's fixes.
   The core package went through five rounds; the fifth found regressions introduced by the
   fourth's fixes, which is why fixes are reviewed again.
2. **Every finding becomes a test that fails before the fix**, plus a CHANGELOG entry when the
   behavior is visible to callers. Review tests stay as regression tests.
3. **Mutation testing by hand.** Mutants (flipped comparisons, off-by-one, removed guards, wrong
   offsets, swapped arguments) are applied one at a time to a copy of the repository, never to the
   working tree, and never while a run is using the copy. The first run on the core package killed
   69 % of 207 mutants; the tests added for the survivors leave only equivalent mutants. A survivor
   is resolved in one of three ways: a test that kills it, a proof that it is equivalent (then the
   code is simplified if the mutated part has no effect), or a comment in the code when no test can
   observe the difference.
4. **Probe the platform before relying on it.** A behavior of the file system, the runtime or a
   native library is measured on the systems Viga supports (Windows, Linux, macOS) with a small
   program, repeated enough times to give a rate, before code depends on it. Results go to
   [platform notes](../platform-notes.md) with the version they were measured on.
5. **A test that passes "usually" is not called flaky until it is probed.** It is run many times
   alone and with every CPU busy. Both intermittent failures found this way so far were races in
   the code or the test, not noise.
6. **Every change is verified on Windows, Linux and macOS**, and the packages are installed from
   their `.nupkg` files into a consumer application on the three systems before a release.
7. **README examples are compiled and compared with the README** by a test, so the documentation
   cannot drift from the API.

## Consequences

- Reviews and mutation runs cost time on every new package; they are part of the definition of
  done, not optional extras.
- Platform notes need re-probing when the runtime or the operating system changes major version.
