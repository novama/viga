# ADR 0002: API design rules from the core port

- Status: Accepted
- Date: 2026-12-02

## Context

Porting the Novutils 1.x core to Viga raised the same questions in every
area: what to do with helpers .NET now provides, whether to keep awkward names, how to change a
behavior without breaking callers silently, and how far to modernize. These rules were agreed while
porting and applied to the whole core in a final review. Packages ported later follow them too.

## Decisions

1. **No duplicates of .NET.** A member that does what a single .NET call does is removed, whether or
   not it has the same name (`MinBy`, `StringToBytes`, `ContentTypes`, `HexStrToByteArray`). Helpers
   that combine several calls or add behavior stay. The CHANGELOG lists every removal with its
   replacement. A shortcut for a single .NET call stays only when all three hold: it is used often,
   the call site reads more clearly than the .NET call (a positive form instead of a negated static
   check, or the receiver first), and it does not share its name with a .NET member. So
   `s.IsNotNullOrWhiteSpace()`, `s.IsNotNullOrEmpty()` and `c.IsAnyOf('a', 'b')` stay, while
   `type.IsNotInterface()` was removed: negating a property (`!type.IsInterface`) reads just as well,
   it is rarely used, and keeping it would invite `IsNotAbstract`, `IsNotEnum` and the like.
2. **Names say what members do.** Novutils 1.x names are kept unless they are misleading, ungrammatical,
   redundant or collide with .NET. Renames happen only in this major version and are listed in the
   CHANGELOG with the reason. An extension that would win over a .NET member of the same name gets a
   different name (`ReverseText`, not `Reverse`).
3. **No silent behavior changes.** When a default must change (Base64's text encoding, the end of a
   date range), the choice becomes a required argument (`Encoding`, `DateRangeEnd`), not a new method
   with a new name. Callers migrating from Novutils 1.x get a compile error and decide; documentation says
   which value reproduces Novutils 1.x and which is recommended.
4. **Named return types, not tuples.** Tuple element names exist only at compile time and tuples
   serialize as `{}`. Results with rules or that may leave the process are small records with
   validation, behavior and `Deconstruct` (`DateRange`, `ProcessRunResult`).
5. **Time through `TimeProvider`.** Members never read the system clock. Pure members take a date;
   "today" members are extensions on `TimeProvider` with the Novutils 1.x names.
6. **C# 14 extension members for discoverability.** Metadata as extension properties
   (`assembly.Title`), static extensions where callers look (`Process.RunAsync`,
   `DateTime.DaysInYear`).
7. **Namespaces by domain; a quiet root.** The root namespace holds only `OperationResult` and
   `AppInfo`. Extensions that apply to almost every type (`Viga.Comparisons`,
   `Viga.Reflection.Objects`) live in their own namespace so they appear only where imported.
8. **Expected failures without swallowed exceptions.** The Try pattern or `OperationResult`; catch
   blocks name the exceptions they handle. The result types are `OperationResult`,
   `OperationResult<T>` and `OperationError`, not `Result` and `Error`, so they do not clash with
   ASP.NET Core and other libraries imported in the same file.
9. **Overloads, not optional parameters, once a member has overloads** (RS0026), including
   `CancellationToken`: one overload without the token and one with it required.
10. **Port time is fix time.** Bugs and security issues found while porting are fixed (XXE in
    embedded XML, reads past buffers, argument injection in process starts and through `cmd.exe`,
    backtracking regular expressions on untrusted input, marshaling that follows file bytes as
    pointers, overflow at `int.MaxValue`), each with a test and a CHANGELOG entry.
11. **Null policy per type, documented on the type.** Text members treat `null` as empty; parsers,
    encoders and collection members throw `ArgumentNullException`.

## Consequences

- Migrating from Novutils 1.x takes more than changing `using` directives. The package CHANGELOG is the
  migration guide, and the `codebase-migration` skill applies its tables mechanically.
- New members and packages are reviewed against these rules before release; the `dotnet-conventions`
  skill carries them as general guidance for other repositories.
