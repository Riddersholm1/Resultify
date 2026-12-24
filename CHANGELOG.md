# Changelog

All notable changes to this project are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [3.1.0] — 2026-12-24

### Added

- **`EnsureAsync`**, for a check that has to wait, such as a database lookup. `Ensure` was the only
  combinator without an async form. It is on `Result`, `Result<T>` and their `Task` pipelines, and takes
  an `Error`, a message or an error factory, as `Ensure` does. If you wrote your own `EnsureAsync`
  extension, delete it when you upgrade: on a pipeline the two can be ambiguous (CS0121), and on a result
  the library's method is now the one that gets called.
- `Ensure(predicate, string)` on `Task<Result>`, the one `Ensure` overload the pipelines lacked.

### Fixed

- **Asking a result about its errors no longer allocates.** `HasError`, `HasErrorCode` and `HasException`
  allocated 48 to 80 bytes per call, even on a success, against the promise of an allocation-free
  success path. `Ensure(predicate, string)` allocated its error before running the predicate; it now
  does so only when the predicate fails.

### Changed

- `Try` and `TryAsync` let an `OperationCanceledException` pass through an exception filter instead of
  catching and rethrowing it, so a debugger stops where the cancellation was thrown.
- Documentation corrected where it differed from the behaviour, which has not changed: `BindAsync` and
  `MatchAsync` can throw synchronously where other async members return a faulted task,
  `HasErrorCode(null)` is `false` rather than an `ArgumentNullException`, and `HasException` does not
  look into `Causes`.
- Microsoft.SourceLink.GitHub is no longer referenced; the SDK bundles it.

## [3.0.1] — 2026-12-06

No change to the library: this release ships the new package page and icon to nuget.org.

### Added

- A package icon, in the same style as the other Riddersholm packages.

### Changed

- The README is a short overview, which is also the nuget.org package page. Reference material moved
  to [docs/](docs/), the former FAQ to [docs/design-decisions.md](docs/design-decisions.md), and the
  upgrade guides into this changelog.
- The package's release notes link to this changelog.

## [3.0.0] — 2026-11-30

The package targets `net10.0` and `net11.0`. **On .NET 10 nothing changes**: the `net10.0` assembly has
the same API and behaviour as 2.0. On .NET 11, `Result` and `Result<TValue>` become C# 15 union types.
No member was removed or re-signed — package validation checks that against 2.0.0 — but being a union
changes two things existing code can observe, which is why this is a major version.

### Added

- **C# 15 union types on .NET 11.** `Result<TValue>` is a union of `TValue` and `Failure`, `Result` one
  of `Success` and `Failure`. `switch` and `is` patterns test the case directly, the compiler checks
  them for exhaustiveness, and matching is allocation-free, value types included. A `Failure` converts
  implicitly to any result, so a failed step propagates with a plain `return`. See
  [docs/union-types.md](docs/union-types.md).
- A `net11.0` build alongside `net10.0`.

### Changed

- Collection expression arguments size the error lists in `ValidateErrors`, `Error.CausedBy` and
  `Merge<T>` up front when the count is known.
- Microsoft.SourceLink.GitHub 11.0.100. The repository builds with the .NET 11 SDK (`global.json`
  11.0.100) and CI tests on both runtimes.

### Upgrading from 2.x

**1. A type pattern naming the result's own type no longer compiles on .NET 11.** Patterns on a union
test its *case*, so the type itself is no longer a valid pattern:

```csharp
Result<int> result = GetCount();

if (result is Result<int> r) { }        // 2.x: always true.  3.0 on .NET 11: CS8121
if (result is var r) { }                // the equivalent that works everywhere
if (result is { IsSuccess: true } r) { } // property patterns are unaffected
```

Only the pointless form breaks: `obj is Result<int> r` where `obj` is an `object`, a generic `T` or an
interface still works, as do property (`{ IsSuccess: true }`), positional (`(true, var v, _)`) and empty
(`{ }`) patterns, which keep binding to the result itself.

**2. System.Text.Json no longer serializes results by reflection on .NET 11.** System.Text.Json in .NET
11 handles union types itself and expects public single-parameter constructors, which results
deliberately lack, so `JsonSerializer.Serialize(result)` now throws `InvalidOperationException`. It never
worked well: 2.x dumped every public property, including `Value`, which throws on a failure. Map results
to DTOs (or `Match` them into an HTTP response) before serializing, or register your own
`JsonConverter` — converters still take precedence.

A project that compiles with `LangVersion` 14 or lower against the `net11.0` assembly sees neither
change: the compiler ignores the union marking.

## [2.0.0] — 2026-09-15

The public API is unchanged — no member was added, removed or re-signed — but three behaviours changed.
All three are fixes, and all three can be observed by existing code, so this is a major version.

### Fixed

- **`Error.ToString()` is now `sealed`.** A `record` synthesises its own `ToString()` unless the base
  declares a sealed one, so in 1.x every built-in error subtype silently replaced the `[Code] Message`
  format with the generated record dump — including `Metadata`, `Causes` and, for `ExceptionalError`, a
  full exception with stack trace.
- **`Errors` is no longer castable to `Error[]`.** Multi-error failures were backed by a raw array, so
  `((Error[])result.Errors)[0] = ...` silently rewrote an immutable result — and since `Result` is a
  struct, every copy shares that one list. The list is now a read-only view.

### Changed

- Tests run on Microsoft.Testing.Platform, and releases publish to NuGet with trusted publishing.

### Upgrading from 1.x

**1. Overriding `ToString()` on an error no longer compiles.** Sealing fixes every built-in error at
once and extends the guarantee to your own error records:

```csharp
// 1.x
Result.Failure(new NotFoundError("Customer", 42)).ToString();
// Result: Failure (NotFoundError { Code = Customer.NotFound, Message = ...,
//   Metadata = System.Collections.Immutable.ImmutableDictionary`2[...], ... })

// 2.0
// Result: Failure ([Customer.NotFound] Customer with id '42' was not found.)
```

An override on a custom error type fails with `CS0239`, and an assembly compiled against 1.x will fail
to load the type. Put the extra detail in `Metadata` or `Causes` instead — both are included in the
output.

**2. Log output changed for the five built-in error types.** Anything asserting on or parsing those
strings needs updating. Match on `Code` rather than message text.

**3. Casting `Errors` to `Error[]` throws `InvalidCastException`.** Copy the list if you need a mutable
collection: `result.Errors.ToArray()`.

## [1.0.3] — 2026-08-01

The first release in this repository.

[Unreleased]: https://github.com/Riddersholm1/Resultify/compare/v3.1.0...HEAD
[3.1.0]: https://github.com/Riddersholm1/Resultify/compare/v3.0.1...v3.1.0
[3.0.1]: https://github.com/Riddersholm1/Resultify/compare/v3.0.0...v3.0.1
[3.0.0]: https://github.com/Riddersholm1/Resultify/compare/v2.0.0...v3.0.0
[2.0.0]: https://github.com/Riddersholm1/Resultify/compare/v1.0.3...v2.0.0
[1.0.3]: https://github.com/Riddersholm1/Resultify/releases/tag/v1.0.3
