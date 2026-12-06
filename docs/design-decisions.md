# Design decisions

The reasoning behind choices that are easy to question. Disagreeing is welcome — argue the decision in
an issue rather than routing around it.

## Results are structs, not classes

A class-based result allocates on every call. `Result` and `Result<TValue>` are `readonly struct`s, so
the success path allocates nothing, which matters in tight loops and high-throughput handlers.

## There is no `IResult` interface

An interface would box the struct and defeat the zero-allocation goal. Pattern-match or use generics
constrained to the concrete types instead. On .NET 11 the results do implement the runtime's `IUnion`,
so union-aware code can read their case as an `object` — that boxes too, which is why the compiler's own
pattern matching avoids it.

## `default` results fail loudly

Because `Result<T>` is a `readonly struct`, the runtime can produce `default` instances that no factory
validated — an uninitialised field, an array element, a `default` switch arm. Such a value carries no
errors, so it reports `IsSuccess = true`, and what happens next depends on `T`:

- For a value type, `default(Result<int>)` is a success carrying `0` — a legitimate value, and it flows
  through every combinator normally.
- For a reference type, `default(Result<string>)` has a null value. The factories guarantee a success is
  never null, so rather than hand you a null the library fails loudly: `.Value` throws
  `InvalidOperationException`, and so does any combinator that passes the value to your callback (`Map`,
  `Bind`, `Tap`, `Ensure`, `Match`, `Switch`, and `Merge` over a sequence containing one).

Prefer the factory methods (`Success`, `Failure`, `Create`) and never hand out `default`. On the read
side, `TryGetValue(out T value)` and `ValueOrDefault` are total — neither throws for any state, including
`default`. As a union on .NET 11, a `default(Result<string>)` matches only the `null` pattern.

## Results are immutable and thread-safe

`Result`, `Result<T>`, `Error`, and all built-in error subtypes are immutable. Instances can be shared
across threads without any synchronisation:

- `Result` / `Result<T>` are `readonly struct` — fields cannot change after construction.
- `Error.Code`, `Error.Message`, `Error.Metadata`, and `Error.Causes` are init-only. `WithMetadata` /
  `CausedBy` return *new* instances rather than mutating.
- The `Errors` list is a defensive copy exposed through a read-only view, so neither mutating the
  collection you passed to `Failure(...)` nor casting `.Errors` back to `Error[]` can change a result
  after construction. Since results are structs, every copy shares that one list — which is exactly why
  it must be unwritable.
- Successful results share a single empty `IReadOnlyList<Error>` instance — reading `.Errors` on a
  success never allocates and is safe under concurrent readers.
- On .NET 11, the union cases `Success` and `Failure` are `readonly struct`s as well; a `Failure` shares
  its result's read-only error list rather than copying it.

The library declares no static, mutable state and no global configuration.

## C# 15 unions supplement the library rather than replace it

Unions give you the *shape*, not the *behaviour*. `public union Result<T>(T, Error);` is a type that is
either a `T` or an `Error`, with exhaustive `switch`es over it — and that is all. Everything else you
would write and maintain yourself:

- the combinators (`Map`, `Bind`, `Ensure`, `Tap`, `TapError`, `Match`, `Switch`) and their async and
  fluent `Task<Result<T>>` forms;
- `Try` / `TryAsync`, including the rule that cancellation is never swallowed;
- the error model — codes, metadata, causal chains, the built-in error types and one stable log format;
- multi-error failures, `Merge` and validation aggregation;
- the guarantee that a success never carries `null`.

It would also cost you the zero-allocation success path: a `union` declaration stores its case in an
`object` field, so `Result<int>` would box every successful value.

On .NET 11 Resultify's results **are** unions, so you get both: the language's native, exhaustive
pattern matching and early `return`, and the library's behaviour — on the same values, without boxing.

## The package does not use .NET 11's runtime async

Not in the published package, for two independent reasons:

1. **It would break apps.** A package ships one `net11.0` assembly to every .NET 11 runtime, and Mono —
   which runs Blazor WebAssembly and .NET MAUI on Android and iOS — cannot execute runtime-async methods
   ("Runtime Async is not supported on this platform"). Microsoft builds Mono's own base library without
   it for that reason.
2. **It doesn't pay off for this library.** In a five-step fluent pipeline it saved ~20% of allocations
   when the source completed synchronously, but cost ~50% more when it truly suspended — the I/O case
   that matters. Each fluent step is handed the previous step's `Task`, and bridging back to a real
   `Task` at every step outweighs the state machine it replaces.

Your own code can still opt into runtime async (`<Features>runtime-async=on</Features>`); it
interoperates with Resultify as-is. CI also runs the whole test suite against a runtime-async build of
the library, so it is ready should either reason go away. To measure it yourself, build with
`-p:ResultifyRuntimeAsync=true` (packing such a build is refused).
