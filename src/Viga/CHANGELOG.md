# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

### Added

- `OperationResult`, `OperationResult<T>` and `OperationError` for expected failures.
- `ExceptionExtensions`: `GetInnermostException`, `GetExceptionChain`, `GetFullMessage`,
  `GetDetailedMessage`, `ContainsException`, `TryFindException`,
  `Rethrow`, `GetExceptionData`, `IsFatal`.
- `StringExtensions`: `ExtractDigits`, `TryExtractInteger` and `TryExtractDecimal` (replace
  `GetNumbersFromString`), `TryParseUnicodeEscape`, and `ToUpperAll`/`ToLowerAll` with a culture plus `ToUpperInvariantAll`/`ToLowerInvariantAll`.
- `RemoveSpecialCharacters` and `bool.ToYesNo()`, plus a
  `ToYesNo(yesText, noText)` overload for localized text.
- `CharExtensions.IsAnyOf(params ReadOnlySpan<char>)`, so `c.IsAnyOf('a', 'b')` and `c.IsAnyOf("ab")` work.
- `TimeProviderExtensions`: `Today`, `Yesterday`, `Tomorrow` and the other "current date" members read
  a `TimeProvider`, so code that depends on today's date can be tested with a fake clock.
- `DateTime.DaysInYear(year)`, next to the .NET `DateTime.DaysInMonth(year, month)`.
- `DateRange`: an immutable range (`Start`, `End`, `EndKind`) with `Contains(value)`, `IsEmpty`,
  deconstruction, interval-notation `ToString()` (`[2026-02-15T00:00:00, 2026-02-16T00:00:00)`) and
  System.Text.Json support, plus the `DateRangeEnd` enum (`Exclusive`, `Inclusive`).
- `AppInfo`: a concrete, immutable replacement for `AppInfoBase`, created with `new AppInfo(assembly)`
  or `AppInfo.FromEntryAssembly()` and meant to be registered in dependency injection.
- Assembly metadata as properties on `Assembly` (`assembly.Title`, `assembly.Company`,
  `assembly.InformationalVersion`...), plus `FileVersion` and `SemanticVersion` (the informational
  version without build metadata, such as `1.2.0-beta.1`).
- `Viga.Security.RandomGenerator` gains secure helpers:
  `GetInt32Inclusive` (inclusive upper bound), `GetAlphanumericString`,
  `GetAlphabeticString`, `GetNumericString`, `GetBoolean`,
  `GetDouble` and `Shuffle(IList<T>)`, plus the `AlphanumericCharacters`,
  `AlphabeticCharacters` and `NumericCharacters` constants. An upper bound of `int.MaxValue` works,
  long strings do not risk a stack overflow, and `GetDouble` never returns infinity or NaN for very
  wide ranges.
- `Process.RunAsync(fileName, arguments)` and `Process.RunAsync(startInfo)` (static extension members,
  with `CancellationToken` overloads): run a program, capture its standard output and error while it
  runs, and return a `ProcessRunResult` (`ExitCode`, `StandardOutput`, `StandardError`, `Succeeded`).
  Arguments are passed one by one, so spaces and quotes cannot inject extra arguments into programs
  that parse their command line the standard way. `cmd.exe` and batch files parse it differently, so
  arguments for them that contain `"`, `&`, `|`, `<`, `>`, `^`, `%`, `!` or a line break are rejected
  with `ArgumentException` instead of running a second command, also with `UseShellExecute` and for names
  that Windows shortens to them (`cmd.exe.`). The check goes by file name: a renamed copy of `cmd.exe` is
  not recognized. Cancellation kills the process and its children.
- `Process.CountRunning(name)`, `Process.IsRunning(name)` and `Process.IsAnotherInstanceRunning()`.

### Changed

- `DescriptionEquals` compares with ordinal ignore-case instead of the current culture.
- `GetEnumValueOrDefault` accepts names and numeric values of any integral type and returns the
  enum constant; values of an unrelated type return the default instead of throwing.
- String members treat `null` as empty consistently and compare ordinally; casing members use the
  invariant culture (`CapitalizeFirstChar`, `ToCamelCase`, `ToPascalCase`, `ParseAsBoolean`).
- `ReplaceLineBreaks` replaces `\r\n`, `\r` and `\n` the same way on every platform (Novutils 1.x
  depended on `Environment.NewLine`).
- `CenterText` splits lines on `\r\n` and `\n`, and treats `null` as empty instead of throwing.
- `IsMailAddressValid` checks the whole string (Novutils 1.x accepted any text containing an address; a
  trailing line break is rejected too), rejects addresses longer than 254 characters (the RFC 5321
  limit) and matches in linear time. Its regular expression backtracked: 64 KB of crafted text took
  about 20 seconds, so untrusted input could stall the caller.
- `IsUrlValid` parses the URL with `Uri.TryCreate` instead of a regular expression. It now accepts
  upper case, IP addresses, `localhost` and top-level domains longer than five letters, which Novutils 1.x
  rejected; it still requires `http`/`https` and rejects single-label hosts such as `http://intranet`,
  hosts ending in a dot, white space anywhere, backslashes and short IPv4 forms such as `http://1.2`,
  which `Uri` accepts by rewriting the address.
- `ToCamelCase`, `ToPascalCase`, `ToSnakeCase`, `ToKebabCase`, `SplitCamelCaseIntoWords` and
  `GetFormattedName` split words with one set of rules: white space, `_` and `-` separate words, a
  capital after a lower-case letter or a digit starts one, acronyms stay together and digits stay with
  the word before them. `"helloWorld".ToPascalCase()` gives `HelloWorld` (was `Helloworld`),
  `"HTTPServer".ToSnakeCase()` gives `http_server` (was `httpserver`) and
  `"Code2Text".SplitCamelCaseIntoWords()` gives `Code2 Text` (was `Code 2 Text`). Pascal and camel case
  trim the input first (Novutils 1.x left the first letter of camel case upper-cased when the input started with
  a space); when separators are kept, those before the first word and after the last stay, and camel case
  lower-cases the first letter of the first word (`"_hello"` gives `_hello`). `GetFormattedName` returns
  undefined values as their number (`-3`).
- `AddRandomHexText` supports any length (Novutils 1.x threw past 32 random characters).
- `Combine` works for arrays of any element type (Novutils 1.x used `Buffer.BlockCopy` with element counts: it
  threw for non-primitive types and copied the wrong amount for primitives other than `byte`).
- `Merge` keeps the key comparer of a `Dictionary<TKey, TValue>` source (Novutils 1.x merged a case-insensitive
  dictionary case-sensitively; other dictionary types use the default comparer) and accepts any
  key/value sequences to merge.
- `Majority`/`Minority` return the given default for an empty sequence (Novutils 1.x ignored it).
- `Copy` returns an empty array when starting at the end or copying from an empty array (Novutils 1.x returned
  a zero-filled array of the requested length for an empty source).
- `GetRange`, `UpdateRange`, `Combine`, `IndexOfSequence` and `CompareTo` validate their ranges with
  `ArgumentOutOfRangeException`; offsets equal to the length are allowed for empty ranges.
- `UpdateRange` copies the items before writing: a range that does not fit leaves the list unchanged,
  and items that are a lazy view of the same list (`list.Take(3)`) are read before they are overwritten.
- `RandomGenerator.Shuffle` rejects read-only lists of any size, like `Scramble`; `UpdateRange` rejects
  them even when there are no items to write.
- `TryGetAttribute` returns the first attribute when one is applied several times (it threw
  `AmbiguousMatchException`). The overloads that take a `Type` also find attributes that overridden
  properties and events inherit, as the generic overloads do.
- `SplitIntoSegments`, `CenterText` and `AddRandomHexText` never split a surrogate pair, like the
  truncation members; `RemoveSpecialCharacters` accepts strings with lone surrogates (it threw
  `ArgumentException`).
- `FirstDayOfWeekInTheMonth`, `LastDayOfWeekInTheMonth` and `NthDayOfWeekInTheMonth` reject undefined
  `DayOfWeek` values (they returned dates in other months). `GetPastDateRange`, `GetFutureDateRange` and
  `timeProvider.EveryDayOfWeekInRange(dayCount, ...)` name their own argument when a range leaves the
  calendar, and `EveryDayOfWeekInRange` returns dates with the receiver's `Kind` in either order.
- `LoadDelimitedString` with a delimiter array rejects an empty array (`string.Split` would have split on
  white space).
- `Process.RunAsync` throws argument errors at the call instead of in the returned task, rejects `null`
  arguments and an empty or white-space file name, and does not start the process when the token is already canceled.
  `ProcessRunResult` rejects `null` output, also in `with` expressions.
- Exceptions name the method's own parameters (`Combine`, `CompareTo`, `GetRange`, the date ranges and
  the `cmd.exe` check used to report a helper's names).
- `Process.RunAsync` rejects arguments and file names that contain a NUL character, which ended the
  Windows command line and silently dropped every later argument. With `UseShellExecute`, the `cmd.exe`
  check also covers names without an extension, which the shell can resolve to a batch file.
- `EnumExtensions.GetAttribute` returns the first attribute when one is applied several times (it threw
  `AmbiguousMatchException`).
- `AddRange` copies the items first, so a list can be added to itself or to a lazy view of itself
  (`list.Where(...)`), whatever the list type.
- `ToSnakeCase` and `ToKebabCase` give the same result when applied twice: capitals with no lower-case
  form (`ℂ`) no longer start a word. (Pascal and camel case are not idempotent by nature: `"a b"` gives
  `AB`, which reads as one acronym the second time.)
- `OperationError` throws `ArgumentNullException` for a `null` code (it threw `ArgumentException`).
- `GetEmbeddedResource` returns `null` for a dynamic assembly (it threw `NotSupportedException`) and
  rejects resource names with a NUL character.
- `Scramble`/`Unscramble` produce the same order as Novutils 1.x (lists scrambled with Novutils 1.x unscramble with Viga)
  and accept arrays. Read-only lists throw `NotSupportedException` in every list member, as in .NET.
- `CompareTo` sorts `null` elements first in every overload (the ranged overload threw
  `NullReferenceException`).
- `IndexOfRepeatedChar` and `SplitIntoSegments` no longer overflow for `int.MaxValue` arguments.
- `ParseAsBoolean` treats integers of any length as numbers (`"10000000000"` is `true`; only values
  that fit in an `int` were recognized).
- `Quote` quotes a string that is a single quote character (`"` becomes `""`).
- `TruncateLeft`, `TruncateRight`, `TruncateWithEllipsis` and `TruncateWithEllipsisInMiddle` never split
  a surrogate pair such as an emoji; the result can be one character shorter than requested.
- `ToUpperAll`, `ToLowerAll` and their invariant variants turn `null` items into empty strings instead
  of throwing `NullReferenceException` while enumerating.
- `NormalizeUri` only collapses slashes before the query string and fragment, so URLs embedded in a
  query (`?next=https://...`) survive, and keeps a leading `//` (network paths, protocol-relative URLs).
- `DetectFileEncoding` returns UTF-8 without a byte order mark for files that have none, so writing the
  file back does not add one, and reads files that another process has open for writing (logs).
- `DateTimeFormats` quote their colons (`HH':'mm`), so they produce `15:45` in every culture (fi-FI
  produced `15.45`).
- `GetExceptionChain`, `GetFullMessage`, `GetDetailedMessage`, `ContainsException` and
  `TryFindException` visit every inner exception of an `AggregateException`, so the failures of all
  the tasks in a `Task.WhenAll` are found (following `InnerException` reached only the first). `GetFullMessage` no longer
  repeats the inner messages that .NET appends to an aggregate's message.
- `NthDayOfWeekInTheMonth` rejects indexes above 4 (a very large index overflowed and returned a wrong
  date).
- `GetDateRange` works up to 9999-12-31 and throws `ArgumentOutOfRangeException` naming `daysBefore` or
  `daysAfter` when a range leaves the calendar; `EveryDayOfWeekInRange` can end on 9999-12-31.
- `DateRange` JSON requires `Start`, `End` and `EndKind`, so a missing end kind is never assumed, and
  reports missing or invalid values as `JsonException`. It follows the serializer's naming policy,
  case-insensitive names, `AllowDuplicateProperties` and `UnmappedMemberHandling`, and skips unknown
  properties when reading from a stream.
- `OperationResult.Errors` is a read-only wrapper, so casting it to an array cannot change a result.
- `IsPropertyEqualTo` works with structs (it always returned `false` for them), reads the property a C#
  caller sees when one hides another with `new`, ignores indexers instead of throwing, and does not read
  properties whose getter is not public.
- `ParseEnumFromName` returns only defined constants: `"99"` and `"Monday, Friday"` give `null` for
  `DayOfWeek`. For `[Flags]` enums, combinations of defined flags are accepted.
- `GetEnumValueOrDefault` throws `ArgumentException` for an enum without constants instead of
  `IndexOutOfRangeException` and for a default that is not a value of the enum, and accepts `nint` and
  `nuint` values.
- `TryLoadAllReferences` also checks the references of assemblies that were already loaded, so a
  missing dependency further down is found, and resolves them in the `AssemblyLoadContext` of the
  assembly being checked (plugins no longer report their private dependencies as missing).
- Cancelling `Process.RunAsync` always reports the cancellation, even when part of the process tree
  cannot be killed.
- `NotZero` works with every numeric type through generic math (Novutils 1.x threw for `decimal` and overflowed
  for unsigned types). The `Not*` comparisons accept any `IComparable<T>`, such as dates.
- `FirstDayInTheMonth`, `LastDayInTheMonth` and the members built on them keep the `DateTimeKind` of the
  input date (Novutils 1.x returned `Unspecified`).
- `GetEmbeddedXml` rejects documents with a DTD, so an embedded resource cannot pull in external
  entities (XXE).
- `TryLoadAllReferences` can report which reference failed (`out Exception? error`) and only treats
  assembly-load errors as failures (Novutils 1.x swallowed every exception).
- `GetEmbeddedResource` tries the full manifest name first and then the name relative to the assembly
  name, replacing the `isExternalAssembly` flag.
- `AppInfo.BasePath` uses `AppContext.BaseDirectory`, which also works for single-file applications
  (Novutils 1.x used the assembly location, which is empty there).
- `GetNumericCode` draws uniformly (Novutils 1.x used a modulo, which favored some numbers, and
  overflowed for an upper bound of `int.MaxValue`) and formats with the invariant culture.
- `SplitIntoSegments`, `TruncateLeft`, `TruncateRight` and `CenterText` throw
  `ArgumentOutOfRangeException` for invalid lengths.

### Breaking changes

- Targets `net10.0` only. Consumers on .NET Framework 4.8 or .NET 8 stay on Novutils 1.x.
- `ActionResultBase` and `ActionResultErrorBase` are replaced by `OperationResult`,
  `OperationResult<T>` and `OperationError` (names chosen to avoid clashes with ASP.NET Core's
  `ActionResult` and with other libraries' `Result`/`Error`).
- Namespaces reorganized by domain; `Novutils.Extensions.*` no longer exists:

  | Novutils 1.x | Viga |
  | --- | --- |
  | `Novutils.ContentTypes` | removed (see below) |
  | `Novutils.EncodingValues` (`UTF8`, `ASCII`...) | `Viga.Text.EncodingNames` (`Utf8`, `Ascii`...) |
  | `Novutils.Extensions.Exceptions.ExceptionUtils` | `Viga.Diagnostics.ExceptionExtensions` |
  | `Novutils.Extensions.Types.ObjectUtils` | `Viga.Reflection.Objects.ObjectExtensions` and `Viga.Reflection.MemberInfoExtensions` |
  | `Novutils.Extensions.Types.SystemTypeUtils` | `Viga.Reflection.TypeExtensions` |
  | `Novutils.Extensions.Enumerations.EnumUtils` | `Viga.Reflection.EnumExtensions` |
  | `Novutils.Extensions.Types.StringUtils` | `Viga.Text.StringExtensions` |
  | `Novutils.Extensions.Types.CharUtils` | `Viga.Text.CharExtensions` |
  | `Novutils.Extensions.Text.EncodingUtils` | `Viga.Text.TextEncodings` |
  | `Novutils.Extensions.Types.ByteUtils` | removed (see below) |
  | `Novutils.Extensions.Collections.EnumerableUtils` | `Viga.Collections.EnumerableExtensions` and `ListExtensions` |
  | `Novutils.Extensions.Collections.DictionaryUtils` | `Viga.Collections.DictionaryExtensions` |
  | `Novutils.Extensions.Types.ArrayUtils` | `Viga.Collections.ArrayExtensions`; `ReadStructure` on `BinaryReader` in `Viga.Interop.BinaryReaderExtensions` |
  | `Novutils.Extensions.Collections.BitArrayUtils` | removed (see below) |
  | `Novutils.Extensions.Types.NumericUtils` | `Viga.Comparisons.ValueExtensions` |
  | `Novutils.Extensions.Types.DateTimeUtils` | `Viga.Time.DateTimeExtensions` and `TimeProviderExtensions` |
  | `Novutils.Assemblies.AssemblyUtils` and `AssemblyInfo` | `Viga.Reflection.AssemblyExtensions` |
  | `Novutils.Abstractions.AppInfoBase` | `Viga.AppInfo` |
  | `Novutils.Assemblies.PackageInfo` | removed (see below) |
  | `Novutils.Sys.RandomGenerator` | `Viga.Security.RandomGenerator` |
  | `Novutils.Sys.ProcessUtils` | `Viga.Diagnostics.ProcessExtensions` (called as `Process.RunAsync(...)`) |
  | `Novutils.Sys.EnvironmentUtils` | removed (see below) |
  | `Novutils.Sys.FilePathUtils` | moved to the Viga.IO package: `Viga.IO.Paths.FilePaths` and `FileNameExtensions`, and `Viga.IO.FileSystem.FileAvailability` (see the Viga.IO changelog) |

- Members renamed so the name says what they do (find and replace them when migrating):

  | Novutils 1.x | Viga | Why |
  | --- | --- | --- |
  | `StringToHexStr(encoding)` | `ToHexString(encoding)` | Same name and format as `Convert.ToHexString` |
  | `CharToHex(encoding)`, `CharsToHex(encoding)` | `ToHyphenatedHex(encoding)` | They produce `C3-B1`, not `C3B1` |
  | `RegexEncode()`, `RegexDecode()` | `ToUnicodeEscape()`, `ParseUnicodeEscape()` | `\u0041` is the C#, JSON and regex escape, not something regex-specific |
  | `QuoteThis()` | `Quote()` | |
  | `AppendColonToTheEnd()` | `AppendColon()` | |
  | `GetSegmentsFromString(size)` | `SplitIntoSegments(size)` | |
  | `GetStringWithControlChars()` | `UnescapeControlCharacters()` | |
  | `SplitIntercappedStringIntoWords()` | `SplitCamelCaseIntoWords()` | |
  | `ContainsPreferredWords(words)` | `ContainsAnyOf(words)` | It matches substrings, not words |
  | `ContainsPreferredWordsRanked(words)` | `RankByPreferredWords(words)` | It returns a rank, not a boolean |
  | `RemoveDuplicates(value)` | `CollapseRepeats(value)` | It only collapses adjacent repeats (`a//b` → `a/b`) |
  | `ReplaceWhiteSpaceWith(c)` | `ReplaceWhiteSpace(c)` | Consistent with `ReplaceControlCharacters(c)` |
  | `RemoveCrLfCharacters()`, `ReplaceCrLfCharacters(c)` | `RemoveLineBreaks()`, `ReplaceLineBreaks(c)` | |
  | `TrimWithEllipsisEnd(n)`, `TrimWithEllipsisMiddle(n)` | `TruncateWithEllipsis(n)`, `TruncateWithEllipsisInMiddle(n)` | In .NET "trim" removes white space; these shorten, like `TruncateLeft`/`TruncateRight` |
  | `IsPropertyEqualsTo(name, value)` | `IsPropertyEqualTo(name, value)` | |
  | `EnumDescriptionEqualsTo(description)` | `DescriptionEquals(description)` | |
  | `ImplementsInterfaceOf<T>()` (on `Type`) | `ImplementsInterface<T>()` | Reads like `ExtendsInterface<T>()` |
  | `IndexOf(predicate)` on `IList<T>` | `FindIndex(predicate)` | On an `IList<object>`, .NET's `IList.IndexOf(object)` took the lambda and returned `-1`; same name as `List<T>.FindIndex` |
  | `InheritsInterfaceOf<T>()` | `ExtendsInterface<T>()` | It checks an interface that extends another |
  | `ImplementsAbstractTypeOf<T>()` | `IsConcreteSubclassOf<T>()` | |
  | `ValidateParameters(startIndex, length)` (on arrays) | `ThrowIfRangeInvalid(startIndex, length)` | It throws, like `ArgumentOutOfRangeException.ThrowIf*`, and the exception names the caller's own arguments |
  | `AppendRandomGuidBasedText(length, appendBefore, randomTextToLower)` | `AddRandomHexText(length, atStart, lowerCase)` | It can add the text at the start, and the text is hexadecimal; `null` is now treated as empty, like the other text members |
  | `EnumExtensions.GetDescriptions(type)` | `Enum.GetDescriptions<T>()` or `Enum.GetDescriptions(type)` | Static extensions next to `Enum.GetValues<T>()`; they return an `IReadOnlyList<string>` instead of a lazy sequence |
  | `GenerateRandomNumericCode` | `GetNumericCode` | The style of `RandomNumberGenerator.GetString` |

- Extensions on `object` live in their own namespace, `Viga.Reflection.Objects`, so they appear
  only where imported: `IsPropertyEqualTo` and `GetEnumValueOrDefault` moved there. Through
  `Viga.Reflection` they extended every object, including `Type` and `MemberInfo` instances, which
  they then inspected as objects (`typeof(X).HasAttribute<A>()` looked at `System.RuntimeType`).
- `ReadStructure<T>` reads only `unmanaged` structures and copies their bytes without marshaling. With
  the interop marshaler, a `string` field (or any field marshaled as a pointer) made it follow bytes
  from the file as an address and crash the process with an `AccessViolationException`, which cannot
  be caught. Fixed buffers (`fixed byte Name[16]`) replace `ByValTStr` and `ByValArray` fields, and
  sizes follow the managed layout (`bool` is 1 byte). The `BinaryReader` overload is in
  `Viga.Interop.BinaryReaderExtensions`; for arrays use `MemoryMarshal.Read<T>(bytes)`.
- `TryGetAttribute`/`TryGetAttributes` extend `MemberInfo` directly; the `TMemberInfo` type
  parameter was removed (call sites that let the compiler infer types are unaffected).
- `GetEnumValueOrDefault<T>` takes a typed default (`T`) instead of `object`; the optional
  parameter became two overloads.
- `ToByte`, `ToShort`, `ToInt` and `ToLong` no longer take an `IFormatProvider` (it never
  affected the result) and throw `InvalidCastException` when the enum's underlying type is
  different, instead of converting silently.
- Date/time format constants moved to `Viga.Time.DateTimeFormats` with shorter names
  (`ShortDate`, `ShortTime12`, `ShortTime24`, `DateTime24`, `DateTime12`, `FileNameTimestamp`).
- Optional parameters became overloads: `ParseAsBoolean`, `Quote`, `ToCamelCase`,
  `ToPascalCase` and `AddRandomHexText`. `ParseAsBoolean` takes any
  `IEnumerable<string>`, `RankByPreferredWords` an `IReadOnlyList<string>`, and
  `DefaultValuesInterpretedAsBooleanTrue` is a read-only list instead of a mutable array.
- Renamed string and encoding members:

  | Novutils 1.x | Viga | Why |
  | --- | --- | --- |
  | `GetNumbersFromString()` → `int?` | `TryExtractInteger(out int)` | Try pattern instead of a swallowed exception |
  | `GetNumbersFromString(short[])` → `decimal?` | `TryExtractDecimal(ReadOnlySpan<char>, out decimal)` | Try pattern; characters instead of char codes; invariant culture |
  | `Reverse()` | `ReverseText()` | `Reverse` hid `Enumerable.Reverse`; it now keeps surrogate pairs and combining marks together |
  | `ToUpperAll()` / `ToLowerAll()` | `ToUpperAll(CultureInfo)` / `ToUpperInvariantAll()` (same for lower) | The culture was implicit |
  | `EncodingUtils.GetFileEncoding(path)` | `TextEncodings.DetectFileEncoding(path)` | |

- Collection members:
  - `Merge` returns a `Dictionary<TKey, TValue>` instead of a new instance of the source type, and
    takes the other dictionaries as `params ReadOnlySpan<IEnumerable<KeyValuePair<TKey, TValue>>>`.
  - `Majority` and `Minority` require non-null item types (`where T : notnull`) and throw
    `ArgumentNullException` for a `null` sequence, like the other collection members.
  - `Combine(other1, ..., other4)` overloads became one `Combine(params ReadOnlySpan<T[]>)`.
  - `CompareTo(other, orderIsImportant = true)` became the overload `CompareTo(other, orderIsImportant)`;
    `CompareTo(other)` needs `T : IComparable<T>` as before.
  - `IndexOfSequence` needs `T : IEquatable<T>` instead of `IComparable<T>`, and an empty sequence throws
    `ArgumentException` instead of `ArgumentNullException`.
  - `GetRange` on `IList<T>` returns `List<T>` instead of `IList<T>`.
- Date members no longer read the system clock. Members based on today take a `TimeProvider`
  (`TimeProvider.System` in production, a fake one in tests):

  | Novutils 1.x | Viga |
  | --- | --- |
  | `DateTimeUtils.Yesterday`, `Tomorrow` | `timeProvider.Yesterday`, `timeProvider.Tomorrow` (and `timeProvider.Today`) |
  | `DateTimeUtils.FirstDayInTheCurrentMonth`, `LastDayInTheCurrentMonth` | `timeProvider.FirstDayInTheCurrentMonth`, `timeProvider.LastDayInTheCurrentMonth` |
  | `FirstDayOfWeekInTheCurrentMonth(day)`, `LastDay...`, `NthDay...(day, index)` | Same names on `timeProvider` |
  | `DaysTo(date)` / `date.DaysFrom()` | `timeProvider.DaysTo(date)` / `timeProvider.DaysFrom(date)` |
  | `DaysInYear(year)` / `DaysInCurrentYear()` | `DateTime.DaysInYear(year)` / `timeProvider.DaysInCurrentYear` |
  | `GetDateRange(before, after, origin)` | `origin.GetDateRange(before, after, rangeEnd)`, or `timeProvider.GetDateRange(before, after, rangeEnd)` for today (see below) |
  | `GetPastDateRange` / `GetFutureDateRange(days, origin)` | `origin.GetPastDateRange(days)`, or the same name on `timeProvider` |
  | `EveryDayOfWeekInRange(start, end, days)` | `start.EveryDayOfWeekInRange(end, days)` |
  | `EveryDayOfWeekInRange(end, days)` / `(dayCount, days)` | Same overloads on `timeProvider` |

- `GetDateRange`, `GetPastDateRange` and `GetFutureDateRange` return a `DateRange` instead of a
  `(fromDate, toDate)` tuple. Use `range.Start`/`range.End` instead of `fromDate`/`toDate`;
  deconstruction (`var (from, to) = ...`) still works. Unlike the tuple, a `DateRange` knows whether
  its end is included, checks values with `Contains`, rejects an end before the start, and
  serializes to JSON with names (a tuple serializes as `{}` with System.Text.Json).
- `GetDateRange` requires a `DateRangeEnd` argument that says how the end is expressed:
  - `DateRangeEnd.Exclusive` (recommended): midnight after the last day, not part of the range
    (`Start <= value < End`); it covers every instant of the last day at any precision.
  - `DateRangeEnd.Inclusive`: `23:59:59.999` of the last day, part of the range
    (`Start <= value <= End`). This is the Novutils 1.x behavior; it misses the last fraction of a millisecond,
    and SQL Server `datetime` rounds `.999` up to the next day.

  There is no default, so moving to the half-open range cannot change results without a decision at
  each call site. Pass `DateRangeEnd.Inclusive` to keep the Novutils 1.x results. `GetPastDateRange` and
  `GetFutureDateRange` keep their Novutils 1.x meaning: an inclusive end at the given date and time.
- `EveryDayOfWeekInRange` takes any `IEnumerable<DayOfWeek>` instead of a `HashSet<DayOfWeek>` and
  returns an `IReadOnlyList<DateTime>` instead of a `List<DateTime>`.
- `NotZero()` without a replacement (which returns `-1`) exists only for signed types; unsigned types
  use `NotZero(replacement)`. Bad combinations now fail at compile time instead of at run time.
- `AppInfoBase` (abstract, used through a static `Instance` in derived classes) became the sealed
  `AppInfo`: create it once and inject it. Members lost the `App` prefix:

  | Novutils 1.x | Viga |
  | --- | --- |
  | `AppAssembly`, `AppAssemblyName` | `Assembly`, `AssemblyName` |
  | `AppVersion`, `AppVersionString`, `GetVersion(parts = 3)` | `Version`, `VersionString`, `GetVersion(parts)` |
  | `AppProductName`, `AppCompany`, `AppDescription`, `AppCopyright` | `ProductName`, `Company`, `Description`, `Copyright` |
  | `AppBasePath`, `AppProcessName`, `AppDotNetVersion` | `BasePath`, `ProcessName`, `DotNetVersion` |
- Assembly metadata methods became properties (`assembly.Title()` → `assembly.Title`), with renames:
  `CultureName` → `NeutralResourcesLanguage` (it is the neutral resources language, not the assembly
  culture), `Guid` → `TypeLibraryId`, and `BuildDate` → `FileLastWriteTimeUtc` (UTC and nullable: it
  was always the file timestamp, not the build time, and single-file applications have no file).
- `GetAttributes()` returns an `IReadOnlyDictionary<string, string>` instead of a
  `NameValueCollection`; "Guid" became "Type Library Id", "File Version" was added, and the build
  date, delay-sign, key-file, satellite-contract and COM-compatible entries were removed.
- `GetNumericCode(from, to, format = "D")` became two overloads, `(from, to)` and
  `(from, to, format)`.
- Process helpers became static extension members on `Process`:

  | Novutils 1.x | Viga |
  | --- | --- |
  | `ProcessUtils.GetProcessRunningInstancesCount(name)` | `Process.CountRunning(name)` (also releases the process handles Novutils 1.x leaked) |
  | `ProcessUtils.IsProcessAlreadyRunning(name)` | `Process.IsAnotherInstanceRunning()` to check the current application; `Process.CountRunning(name) > 1` keeps the Novutils 1.x meaning for another program (Novutils 1.x returned `false` when that program ran once) |
  | `StartProcessAndWaitForExit(...)`, `StartProcessHiddenAndWaitForExit(...)` | `await Process.RunAsync(fileName, arguments)`, then `result.Succeeded`. It is asynchronous and reads the output while waiting: Novutils 1.x could hang forever when output was redirected but not read |
- `Base64Encode` and `Base64Decode` require an `Encoding`. Novutils 1.x used UTF-16 silently, which other
  systems (JavaScript, Python, HTTP Basic, JWT) read as garbage. Use `Encoding.UTF8` for new data
  and `Encoding.Unicode` to read data written by Novutils 1.x. A silent default change would have corrupted
  that data without an error, so the parameterless overloads were removed instead.

### Removed

Members that duplicated a .NET API one-to-one. Use the replacement:

| Novutils 1.x | Use instead |
| --- | --- |
| `ContentTypes.Json`, `ApplicationXml`, `Binary`, `TextXml` | `System.Net.Mime.MediaTypeNames.Application.Json`, `.Application.Xml`, `.Application.Octet`, `.Text.Xml`; for `ContentTypes.TextJson` use the literal `"text/json"` |
| `EncodingUtils.InitEncoding()` | `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)` once at startup; .NET 10 needs no extra package |
| `IsExceptionTypeOf<T>()` | `exception is T` |
| `ImplementsInterface<T>()` on `object` | `instance is T` (the `Type` overload stays) |
| `HasAttribute<T>()` on `object` | `instance.GetType().IsDefined(typeof(T), inherit: true)` |
| `EnumExtensions.GetValues<T>()` | `Enum.GetValues<T>()` |
| `Combine()` on a jagged array (`T[][]`) | `arrays.SelectMany(array => array).ToArray()`; on a `T[][]`, `Combine(x)` with arguments bound to the other overload and concatenated the outer arrays instead of flattening |
| `ReadStructure<T>()` on `byte[]` | `MemoryMarshal.Read<T>(bytes)` for `unmanaged` structures (see the breaking changes) |
| `InheritsTypeOf<T>()` | `type.IsAssignableTo(typeof(T))` |
| `IsNotInterface()` | `!type.IsInterface` |
| `IsNotOpenGenericInterface()` | `!type.IsOpenGenericInterface()` |
| `IsEmpty()` / `IsNotEmpty()` | `string.IsNullOrWhiteSpace(s)` / `s.IsNotNullOrWhiteSpace()` |
| `StringToBytes(Encoding)` and its `out` overload | `encoding.GetBytes(s)` |
| `HexStrToByteArray(hex)` | `Convert.FromHexString(hex)` |
| `ToGuid()` | `Guid.Parse(s)` / `Guid.TryParse(s, out var g)` |
| `UriEncode()` | `Uri.EscapeDataString(s)` |
| `CompleteWithLeadingChar(n, c)` | `s.PadLeft(n, c)` (Novutils 1.x threw for a null or empty string) |
| `CompleteWithLeadingChar(n)` | `s.PadLeft(n, '0')`: the Novutils 1.x default was `'0'`, while `PadLeft(n)` pads with spaces |
| `ReplaceCaseInsensitive(a, b)` | `s.Replace(a, b, StringComparison.OrdinalIgnoreCase)`. Novutils 1.x used a regular expression: `$0` or `$1` in `b` were substitutions, and an empty `a` inserted `b` at the start, between every character and at the end (now `ArgumentException`) |
| `CharacterCount(c)` | `s.AsSpan().Count(c)` |
| `LookForStringInStringArray(s)` | `array.Contains(s)` (Novutils 1.x returned `false` for an empty `s`) |
| `IsInRange(min, max)` | `char.IsBetween(c, min, max)` |
| `CharsToBytes(...)`, `CharToByte(Encoding)` | `encoding.GetBytes(chars, 0, count)` |
| `CharsToString(...)` | `new string(chars, 0, count)` (Novutils 1.x copied only half the characters) |
| `BytesToChars(...)`, `ByteToChar(Encoding)` | `encoding.GetChars(bytes, 0, count)` (Novutils 1.x returned the wrong length for multibyte encodings) |
| `BytesToString(...)` | `encoding.GetString(bytes, 0, count)` |
| `ByteToHex()` / `BytesToHex()` | `BitConverter.ToString(bytes)` (with hyphens) or `Convert.ToHexString(bytes)` |
| `MinBy`, `MaxBy`, `DistinctBy` | The .NET methods with the same name (for an empty sequence of a value type .NET throws instead of returning the default) |
| `Min(IComparer<T>)` / `Max(IComparer<T>)` | The .NET overloads with the same signature |
| `Min(Func<T, T, int>)` / `Max(Func<T, T, int>)` | `source.Min(Comparer<T>.Create((a, b) => ...))` |
| `ToDelimitedString()` / `ToDelimitedString(delimiter)` | `string.Join(delimiter, source)` (Novutils 1.x defaulted to `\|`) |
| `SplitIntoSublists(size)` | `list.Chunk(size)` (arrays instead of lists) |
| `IsEmpty()` on sequences and dictionaries | `!source.Any()` / `dictionary.Count == 0` (Novutils 1.x counted the whole sequence) |
| `AsReadOnly()` on dictionaries | The .NET method with the same name |
| `ToDictionary()` on `IReadOnlyDictionary` | The .NET method with the same name |
| `AddOrUpdate(key, value)` / `AddOrUpdate(key, valueFactory)` | `dictionary[key] = value` / `dictionary[key] = valueFactory(key)` |
| `BlockCopy(startIndex, length)` | `Copy(startIndex, length)` (Novutils 1.x `BlockCopy` worked only for `byte[]`) |
| `BitArray.Any(value)` / `BitArray.All(value)` | `HasAnySet()` / `HasAllSet()`; negate them to test for `false` bits |
| `ShortName()` | `assembly.GetName().Name` |
| `GetAssemblyAttributes(assembly)` | `assembly.GetAttributes()` |
| `DelaySign`, `KeyFile`, `SatelliteContractVersion`, `ComCompatibleVersion` | `assembly.GetCustomAttribute<TAttribute>()` (SDK-style projects do not emit these attributes) |
| `AssemblyInfo.GetCustomAttribute(type)` | `assembly.GetCustomAttributesData()` or `assembly.GetCustomAttribute(type)` |
| `GetPackagesLoadedByAssembly()` and `PackageInfo` | `assembly.GetReferencedAssemblies()` (`Name`, `Version`); they were referenced assemblies, not packages |
| `process.StartProcess(...)`, `process.StartProcessHidden(...)` | `Process.Start(new ProcessStartInfo(fileName, arguments) { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden })` |
| `EnvironmentUtils.Is64BitOperatingSystem()` | `Environment.Is64BitOperatingSystem` |
| `EnvironmentUtils.IsWindows()` | `OperatingSystem.IsWindows()` |
| `EnvironmentUtils.ComputerName()` | `Environment.MachineName` |
| `EnvironmentUtils.DotNetVersion` | `appInfo.DotNetVersion` or `Environment.Version` |
| Static overloads that load an assembly by name or path (`GetEmbeddedResource(assemblyName, ...)`, `GetEmbeddedXml(assemblyName, ...)`, `GetAssemblyAttributes(assemblyName, ...)`) | Load it with `Assembly.Load` or an `AssemblyLoadContext`, then use the extension members |

Members that were unreliable or did not work, with no direct replacement:

| Novutils 1.x | Why | Instead |
| --- | --- | --- |
| `AssemblyInfo.CallingAssembly`, `ExecutingAssembly`, `EntryAssembly` | Cached the first answer and returned it to every later caller (`ExecutingAssembly` gave everyone the first caller's assembly); `CallingAssembly` also depended on walking the stack | `Assembly.GetEntryAssembly()`, `typeof(SomeType).Assembly` |
| `AssemblyInfo.LoadAssemblyFromResource` | Its resolver threw `KeyNotFoundException` on first use | Single-file publishing (`PublishSingleFile`) |
| `RootNamespace` | Returned the namespace of an arbitrary exported type | The root namespace is a build setting and is not stored in the assembly |
