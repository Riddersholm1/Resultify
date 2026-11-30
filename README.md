# Resultify

[![Build](https://github.com/Riddersholm1/Resultify/actions/workflows/pipeline.yml/badge.svg)](https://github.com/Riddersholm1/Resultify/actions)
[![Coverage](https://codecov.io/gh/Riddersholm1/Resultify/branch/main/graph/badge.svg)](https://codecov.io/gh/Riddersholm1/Resultify)
[![Latest Release](https://img.shields.io/github/v/release/Riddersholm1/Resultify?include_prereleases)](https://github.com/Riddersholm1/Resultify/releases)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Riddersholm.Resultify)](https://www.nuget.org/packages/Riddersholm.Resultify)
[![Stars](https://img.shields.io/github/stars/Riddersholm1/Resultify)](https://github.com/Riddersholm1/Resultify/stargazers)
[![Contributors](https://img.shields.io/github/contributors/Riddersholm1/Resultify)](https://github.com/Riddersholm1/Resultify/graphs/contributors)
[![Last Commit](https://img.shields.io/github/last-commit/Riddersholm1/Resultify)](https://github.com/Riddersholm1/Resultify/commits/main)
[![Commit Activity](https://img.shields.io/github/commit-activity/m/Riddersholm1/Resultify)](https://github.com/Riddersholm1/Resultify/graphs/commit-activity)
[![Issues](https://img.shields.io/github/issues/Riddersholm1/Resultify)](https://github.com/Riddersholm1/Resultify/issues)
[![Release Strategy](https://img.shields.io/badge/release%20strategy-githubflow-orange)](https://githubflow.github.io)

A modern, **immutable** Result pattern library for **.NET 10** and **.NET 11**.

- Zero-allocation success path — `Result` and `Result<TValue>` are `readonly struct`
- Immutable and thread-safe — share instances freely across threads
- Errors with machine-readable codes, structured metadata, and causal chains
- Functional combinators — `Map`, `Bind`, `Ensure`, `Match`, `Switch`, `Tap`, `TapError`
- First-class async — every combinator has an async overload and fluent `Task<Result<T>>` extensions
- Multi-error support for validation aggregation
- **C# 15 union types on .NET 11** — `switch` and `is` over `Customer` / `Failure` directly, checked for
  exhaustiveness by the compiler, allocation-free ([details](#union-types-net-11-c-15))
- AOT and trimming compatible
- Zero runtime dependencies
- .NET 10 (LTS) and .NET 11 / C# 14 and C# 15
- MIT licensed

## Installation

```sh
dotnet add package Riddersholm.Resultify
```

The package carries a `net10.0` and a `net11.0` assembly; NuGet picks the right one. Everything
works on both, except union pattern matching, which needs the .NET 11 runtime.

## Upgrading from 2.x

**On .NET 10 nothing changes.** The `net10.0` assembly has the same API and behaviour as 2.0.

**On .NET 11, `Result` and `Result<TValue>` are now C# 15 union types** (see
[Union types](#union-types-net-11-c-15)). That is purely additive for code that uses the members —
no member was removed or re-signed, and package validation checks that against 2.0 — but being a union
changes how the compiler and the runtime see the type, in two places existing code can observe. That
is why this is a major version.

**1. A type pattern naming the result's own type no longer compiles.** Patterns on a union test its
*case*, so the type itself is no longer a valid pattern:

```csharp
Result<int> result = GetCount();

if (result is Result<int> r) { }        // 2.x: always true.  3.0 on .NET 11: CS8121
if (result is var r) { }                // the equivalent that works everywhere
if (result is { IsSuccess: true } r) { } // property patterns are unaffected
```

Only the pointless form breaks: `obj is Result<int> r` where `obj` is an `object`, a generic `T` or
an interface still works, as do property (`{ IsSuccess: true }`), positional (`(true, var v, _)`) and
empty (`{ }`) patterns, which keep binding to the result itself.

**2. System.Text.Json no longer serializes results by reflection.** System.Text.Json in .NET 11
handles union types itself and expects public single-parameter constructors, which results
deliberately lack, so `JsonSerializer.Serialize(result)` now throws `InvalidOperationException`. It
never worked well: 2.x dumped every public property, including `Value`, which throws on a failure.
Map results to DTOs (or `Match` them into an HTTP response) before serializing, or register your own
`JsonConverter` — converters still take precedence.

A project that compiles with `LangVersion` 14 or lower against the `net11.0` assembly sees neither
change: the compiler ignores the union marking.

## Upgrading from 1.x

The public API is unchanged — no member was added, removed or re-signed — but three
behaviours changed. All three are fixes, and all three can be observed by existing
code, so this is a major version.

**1. `Error.ToString()` is now `sealed`.** A `record` synthesises its own `ToString()`
unless the base declares a sealed one, so in 1.x every built-in error subtype silently
replaced the `[Code] Message` format with the generated record dump — including
`Metadata`, `Causes` and, for `ExceptionalError`, a full exception with stack trace.
Sealing fixes all of them at once and extends the guarantee to your own error records.

```csharp
// 1.x
Result.Failure(new NotFoundError("Customer", 42)).ToString();
// Result: Failure (NotFoundError { Code = Customer.NotFound, Message = ...,
//   Metadata = System.Collections.Immutable.ImmutableDictionary`2[...], ... })

// 2.0
// Result: Failure ([Customer.NotFound] Customer with id '42' was not found.)
```

If you override `ToString()` on a custom error type, that no longer compiles
(`CS0239`) and an assembly compiled against 1.x will fail to load the type. Put the
extra detail in `Metadata` or `Causes` instead — both are included in the output.

**2. Log output changed for the five built-in error types.** Anything asserting on or
parsing those strings needs updating. Match on `Code` rather than message text.

**3. `Errors` is no longer castable to `Error[]`.** It was always typed
`IReadOnlyList<Error>`, but multi-error failures were backed by a raw array, so
`((Error[])result.Errors)[0] = ...` silently rewrote a result the README calls
immutable — and since `Result` is a struct, every copy shares that one list. The list
is now a read-only view; that cast throws `InvalidCastException`. Copy it if you need
a mutable collection: `result.Errors.ToArray()`.

## Quick start

```csharp
using Resultify;
using Resultify.Errors;

// Success / failure
Result<Customer> ok   = Result<Customer>.Success(customer);
Result<Customer> bad  = Result<Customer>.Failure("Customer.NotFound", "Customer does not exist");

// Null-safe creation — non-null becomes Success, null becomes Failure(Error.NullValue)
Result<Customer> r1 = customer;                          // implicit conversion
Result<Customer> r2 = Result<Customer>.Create(customer); // explicit

// Conditional factories
Result a = Result.SuccessIf(age >= 18, "Must be at least 18");
Result b = Result.FailureIf(string.IsNullOrEmpty(name), "Name is required");
```

## Errors

Errors are immutable `record` types with a machine-readable `Code` and a
human-readable `Message`. Codes are useful for i18n, structured logs, and API responses.

```csharp
// Full form
var error = new Error("Payment.InsufficientFunds", "Insufficient funds for the transaction");

// Convenience — message only, empty code
var error = new Error("Something went wrong");

// Well-known sentinels
Error.None        // ("", "")
Error.NullValue   // ("General.NullValue", ...)
Error.Unknown     // ("General.Unknown",  ...)
```

### Metadata and causes

```csharp
var error = new Error("Payment.Failed", "Payment gateway rejected the transaction")
    .WithMetadata("TransactionId", txId)
    .WithMetadata("Amount", amount)
    .CausedBy(new Error("Gateway.Timeout", "Gateway did not respond"))
    .CausedBy(httpRequestException);
```

### Domain error registries (DDD pattern)

Group your domain errors as `static readonly` fields:

```csharp
public static class CustomerErrors
{
    public static readonly Error NotFound = new(
        "Customer.NotFound", "The specified customer was not found.");

    public static readonly Error EmailAlreadyInUse = new(
        "Customer.EmailAlreadyInUse", "This email is already registered.");

    public static Error InvalidAge(int age) => new(
        "Customer.InvalidAge", $"Age {age} is outside the valid range.");
}

if (existing is not null)
    return Result<Customer>.Failure(CustomerErrors.EmailAlreadyInUse);
```

### Built-in error types

Five subtypes ship with sensible default codes:

| Type | Default Code | Use case |
|------|-------------|----------|
| `ValidationError` | `Validation.Invalid` or `Validation.{Property}` | Input / business-rule validation |
| `NotFoundError` | `NotFound` or `{Entity}.NotFound` | Lookup misses (HTTP 404) |
| `ConflictError` | `Conflict` | Concurrency / duplicate conflicts (HTTP 409) |
| `ForbiddenError` | `Forbidden` | Insufficient permissions (HTTP 403) |
| `ExceptionalError` | `Exception.{TypeName}` | Wrapped exceptions from `Try` / `TryAsync` |

### Custom error types

```csharp
public sealed record InsufficientFundsError : Error
{
    public decimal Required { get; }
    public decimal Available { get; }

    public InsufficientFundsError(decimal required, decimal available)
        : base("Payment.InsufficientFunds",
               $"Insufficient funds: required {required:C}, available {available:C}")
    {
        Required = required;
        Available = available;
    }
}
```

## Combinators

### Map — transform the value

```csharp
Result<string> name = Result<Customer>.Success(customer).Map(c => c.FullName);
```

A `null` mapped value becomes a failure with `Error.NullValue`.

### Bind — chain dependent operations

```csharp
Result<Order> result = GetCustomer(id)
    .Bind(customer => CreateOrder(customer))
    .Bind(order    => ValidateOrder(order));
```

### Ensure — add validation gates

```csharp
Result<int> result = Result<int>.Success(age)
    .Ensure(a => a >= 0,   "Age cannot be negative")
    .Ensure(a => a <= 150, "Age seems unrealistic");
```

### Match — collapse into a value

```csharp
IActionResult response = result.Match(
    onSuccess: value  => Ok(value),
    onFailure: errors => BadRequest(errors[0].Message));
```

### Switch — side effects based on outcome

Like `Match` but returns `void` (or `Task` for the async overload).

```csharp
result.Switch(
    onSuccess: value  => logger.LogInformation("Got {Value}", value),
    onFailure: errors => logger.LogWarning("Failed: {Errors}", errors));
```

### Tap — side effect on success

```csharp
var result = GetCustomer(id)
    .Tap(c  => logger.LogInformation("Found customer {Id}", c.Id))
    .Bind(c => CreateOrder(c));
```

### TapError — side effect on failure

```csharp
var result = GetCustomer(id)
    .TapError(errors => logger.LogWarning("Lookup failed: {Errors}", errors));
```

## Union types (.NET 11, C# 15)

On .NET 11, `Result<TValue>` is a C# 15 union of `TValue` and `Failure`, and `Result` a union of
`Success` and `Failure`. Patterns test the case directly, and the compiler checks that a `switch`
handles both — no discard arm needed:

```csharp
IResult response = GetCustomer(id) switch
{
    Customer customer => TypedResults.Ok(customer),
    Failure failure   => TypedResults.BadRequest(failure.Errors),
};

IResult deleted = DeleteCustomer(id) switch
{
    Success         => TypedResults.NoContent(),
    Failure failure => TypedResults.Problem(failure.FirstError.Message),
};
```

`Failure` carries the result's `Errors` and `FirstError`, so nested and list patterns reach into them:

```csharp
string message = result switch
{
    Customer customer                          => $"Hello {customer.Name}",
    Failure { FirstError: NotFoundError }      => "No such customer",
    Failure { Errors: [ValidationError v, ..] } => $"Invalid {v.PropertyName}",
    Failure failure                            => failure.FirstError.Message,
};
```

### Early return, `await` and all

Combinators take lambdas, and a lambda can't `return` from your method or `await` cheaply. Union
patterns work in ordinary statements instead. A `Failure` converts implicitly to **any** `Result` or
`Result<T>`, so a failed step propagates across value types with a plain `return` — the error list is
handed over, not copied:

```csharp
public async Task<Result<OrderId>> PlaceOrder(PlaceOrderCommand command, CancellationToken ct)
{
    Result<Customer> lookup = await FindCustomer(command.CustomerId, ct);
    if (lookup is Failure failure)
    {
        return failure; // a Result<Customer> failure, returned as a Result<OrderId>
    }

    Order order = await orders.Create(lookup.Value, command, ct);
    return order.Id;
}
```

Use whichever reads better: the combinators and the union patterns work on the same values and mix
freely. On an awaited pipeline, parenthesise the `await` — `(await pipeline) switch { … }` — since
`await pipeline switch { … }` would switch on the task.

### What stays the same

- Property, positional and empty patterns still bind to the result itself: `{ IsSuccess: true }`,
  `{ Value: var v }`, `(true, var v, _)` and `{ }` mean what they meant in 2.x.
- Matching is **allocation-free**, value types included. The compiler goes through non-boxing members,
  and `Success` and `Failure` are `readonly struct`s that wrap the result's existing error list.
- `default(Result)` matches `Success` and `default(Result<int>)` matches `0`, as before.
  `default(Result<Customer>)` holds no case, so it matches only `null`; a `switch` without a `null` arm
  throws `SwitchExpressionException` for it, just as `.Value` throws. Don't hand out `default`.

**Known compiler issue (SDK 11.0.100).** Inside a loop, a union `switch` can be reported as not
handling `null` (CS8655) when the loop body *also* produces a `default` struct value — typically
`Foo(id, default)` for a `CancellationToken`. It happens with any C# 15 union, not only Resultify's.
Pass `CancellationToken.None` instead, move the `switch` into a helper method, or add a
`null => throw new UnreachableException()` arm (harmless elsewhere, and true to `default` results).

`Failure` and `Success` only come from matching a result; `default(Failure)` has no errors, and
converting it into a result throws `ArgumentException`. The union contract lives on a nested
`IUnionMembers` interface (C# 15's "member provider"), so it adds nothing to `Result`'s own members —
`Value` stays strongly typed.

## Async pipelines

Nearly every combinator is also an extension method on `Task<Result<T>>` and
`Task<Result>`, so you can chain sync and async steps fluently without intermediate
`await`s:

```csharp
Result<OrderId> result = await GetCustomerAsync(id)
    .Ensure(c        => c.IsActive, CustomerErrors.Inactive)
    .Map(c           => c.Email)
    .BindAsync(email => CreateOrderAsync(email))
    .Tap(order       => logger.LogInformation("Order {Id} created", order.Id))
    .Map(order       => order.Id);
```

Each helper awaits the antecedent task and delegates to the instance method of the
same name, always with `ConfigureAwait(false)`, so behaviour matches the synchronous
form exactly. Two gaps are worth knowing:

- **Three instance members have no task-based counterpart**: `Ensure(predicate, string)`
  on `Task<Result>`, `ToResult<T>(value)` on `Task<Result>`, and `ToResult()` on
  `Task<Result<T>>`. Await first: `(await pipeline).ToResult()`.
- **On a `Task<Result<T>>` receiver, members that need an explicit type argument can't
  be called fluently.** The extension block contributes its own type parameter and C#
  won't infer only some of them, so `pipeline.HasError<ValidationError>()` fails to
  compile (CS1929). Either await first — `(await pipeline).HasError<ValidationError>()` —
  or let inference do the work by typing the lambda:
  `pipeline.HasError((ValidationError e) => e.PropertyName == "Email")`.
  `HasErrorCode` takes no type argument and works everywhere, as do all of these on a
  `Task<Result>` receiver.

Null arguments are rejected with `ArgumentNullException` throughout. On `async` members
that surfaces as a faulted task rather than a synchronous throw — same exception, same
parameter name, observed as soon as you await.

## Try — catch exceptions as errors

```csharp
Result        a = Result.Try(() => riskyOperation());
Result<int>   b = Result<int>.Try(() => int.Parse(input));

// Async
Result<int>   c = await Result<int>.TryAsync(() => httpClient.GetFromJsonAsync<int>(url));

// Custom exception handler
Result<Data>  d = Result<Data>.Try(
    () => LoadData(),
    ex => new Error("DataLoad.Failed", "Data load failed").CausedBy(ex));
```

`OperationCanceledException` and `TaskCanceledException` are **never** caught —
they propagate as-is in both sync and async variants. This means `Try` is safe
to use inside `using var cts = new CancellationTokenSource()` patterns:
cancellation always reaches your outer handler instead of being silently
converted into a failure result.

`Result<T>.Try` and `Result<T>.TryAsync` route a `null` return value through
`Create(...)`, so it becomes a failure with `Error.NullValue` rather than an
`Exception.ArgumentNullException`:

```csharp
Result<string> result = Result<string>.Try(() => LookupName(id)); // may return null
// If LookupName returns null: result.IsFailure && result.FirstError == Error.NullValue
```

Wrapped exceptions get a stable code like `Exception.InvalidOperationException`,
so you can query by exception type:

```csharp
if (result.HasException<TimeoutException>()) { /* retry */ }
```

## Merge

Combine multiple results:

```csharp
// Non-generic — params ReadOnlySpan, combines all errors
Result merged = Result.Merge(result1, result2, result3);

// Extension on IEnumerable<Result>
Result merged = results.Merge();

// Extension on IEnumerable<Result<<T>> — either all values or all errors
Result<IReadOnlyList<int>> merged = new[]
{
    Result<int>.Success(1),
    Result<int>.Success(2),
    Result<int>.Success(3)
}.Merge();
// merged.Value == [1, 2, 3]
```

When any element fails, the typed `Merge` discards collected values and returns
a failure aggregating every observed error in input order.

## Error querying

```csharp

if (result.HasError<ValidationError>())                               // by type
if (result.HasError<ValidationError>(e => e.PropertyName == "Email")) // by type + predicate
if (result.HasErrorCode("Customer.NotFound"))                         // by code
if (result.HasException<TimeoutException>())                          // wrapped exception
```

## Deconstruction

```csharp
var (isSuccess, errors)        = Result.Failure("err");
var (isSuccess, value, errors) = Result<int>.Success(42);
```

## Implicit conversions

```csharp
Result<string> r = "hello";           // Success (via Create)
Result<string> r = (string?)null;     // Failure with Error.NullValue
Result         r = new Error("fail"); // Failure
Result<int>    r = new Error("fail"); // Failure
```

`Result<T>` declares conversions from both `T` and `Error`, which overlap for some
type arguments:

```csharp
Result<object> r = new Error("fail"); // Failure — the Error conversion is more specific and wins
Result<Error>  r = new Error("fail"); // Does not compile: CS0457, ambiguous user defined conversions
```

For `Result<Error>` — and for storing an error *as a value* in a `Result<object>` —
use the explicit factories: `Result<Error>.Success(error)`, `Result<Error>.Failure(error)`.

## Equality

`Result` and `Result<T>` implement `IEquatable<T>` and the `==` / `!=` operators, so
they compare by value and work as dictionary keys:

- All successes of `Result` are equal to each other.
- Two `Result<T>` successes are equal when their values are (via `EqualityComparer<T>.Default`).
- Two failures are equal when their error sequences are equal, in order.

`Error` is a record with value equality that also accounts for `Metadata` and `Causes`.
Equality is type-sensitive: a `NotFoundError` never equals a plain `Error` with the same
code and message. `ExceptionalError` additionally requires the *same exception instance*,
since two exceptions with equal messages are not interchangeable.

## Logging

`Error.ToString()` renders as `[Code] Message`, with ` (caused by: …)` appended when the
error has causes. It is **sealed**, so every error — the built-in subtypes and your own —
renders the same way; without that, each derived `record` would substitute the compiler's
generated format and dump `Metadata`, `Causes` and entire exception stack traces into your
logs. Carry extra detail in `Metadata` rather than by overriding `ToString`.

```csharp
Result.Failure(new NotFoundError("Customer", 42)).ToString();
// Result: Failure ([Customer.NotFound] Customer with id '42' was not found.)
```

## Thread safety

`Result`, `Result<T>`, `Error`, and all built-in error subtypes are **immutable**.
Instances can be shared across threads without any synchronization:

- `Result` / `Result<T>` are `readonly struct` — fields cannot change after construction.
- `Error.Code`, `Error.Message`, `Error.Metadata`, and `Error.Causes` are init-only.
  `WithMetadata` / `CausedBy` return *new* instances rather than mutating.
- The `Errors` list is a defensive copy exposed through a read-only view, so neither
  mutating the collection you passed to `Failure(...)` nor casting `.Errors` back to
  `Error[]` can change a result after construction. Since results are structs, every
  copy shares that one list — which is exactly why it must be unwritable.
- Successful results share a single empty `IReadOnlyList<Error>` instance — reading
  `.Errors` on a success never allocates and is safe under concurrent readers.
- On .NET 11, the union cases `Success` and `Failure` are `readonly struct`s as well; a
  `Failure` shares its result's read-only error list rather than copying it.

The library declares no static, mutable state and no global configuration.

## Clean Architecture / CQS integration

```csharp
public sealed class CreateOrderHandler
{
    public async Task<Result<OrderId>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        return await ValidateCommand(command)
            .BindAsync(cmd      => FindCustomer(cmd.CustomerId, ct))
            .Ensure   (customer => customer.IsActive, CustomerErrors.Inactive)
            .BindAsync(customer => CreateOrder(customer, command, ct))
            .Tap      (order    => logger.LogInformation("Order {Id} created", order.Id))
            .Map      (order    => order.Id);
    }
}
```

## FAQ

**Why structs instead of classes?**
A class-based result allocates on every call. Structs make the success path
zero-alloc, which matters in tight loops and high-throughput handlers.

**What happens with `default(Result<string>)`?**
Because `Result<T>` is a `readonly struct`, the runtime can produce `default`
instances that no factory validated — an uninitialised field, an array element, a
`default` switch arm. Such a value carries no errors, so it reports
`IsSuccess = true`, and what happens next depends on `T`:

- For a value type, `default(Result<int>)` is a success carrying `0` — a legitimate
  value, and it flows through every combinator normally.
- For a reference type, `default(Result<string>)` has a null value. The factories
  guarantee a success is never null, so rather than hand you a null the library fails
  loudly: `.Value` throws `InvalidOperationException`, and so does any combinator that
  passes the value to your callback (`Map`, `Bind`, `Tap`, `Ensure`, `Match`, `Switch`,
  and `Merge` over a sequence containing one).

Prefer the factory methods (`Success`, `Failure`, `Create`) and never hand out
`default`. On the read side, `TryGetValue(out T value)` and `ValueOrDefault` are total
— neither throws for any state, including `default`. As a union on .NET 11, a
`default(Result<string>)` matches only the `null` pattern.

**Why no `IResult` interface?**
An interface would box the struct, defeating the zero-allocation goal.
Pattern-match or use generics constrained to the concrete types instead. (On .NET 11 the
results do implement the runtime's `IUnion`, so union-aware code can read their case as
an `object` — that boxes too, which is why the compiler's own pattern matching avoids it.)

**Do I still need this library now that C# 15 has union types?**
Unions give you the *shape*, not the *behaviour*. `public union Result<T>(T, Error);` is
a type that is either a `T` or an `Error`, with exhaustive `switch`es over it — and that
is all. Everything else in this README you would write and maintain yourself:

- the combinators (`Map`, `Bind`, `Ensure`, `Tap`, `TapError`, `Match`, `Switch`) and
  their async and fluent `Task<Result<T>>` forms;
- `Try` / `TryAsync`, including the rule that cancellation is never swallowed;
- the error model — codes, metadata, causal chains, the built-in error types and one
  stable log format;
- multi-error failures, `Merge` and validation aggregation;
- the guarantee that a success never carries `null`.

It would also cost you the zero-allocation success path: a `union` declaration stores
its case in an `object` field, so `Result<int>` would box every successful value.

So unions *supplement* the library rather than replace it. On .NET 11 Resultify's results
**are** unions, so you get both: the language's native, exhaustive pattern matching and
early `return`, and the library's behaviour — on the same values, without boxing.

**Does Resultify use .NET 11's runtime async?**
Not in the published package, for two independent reasons:

1. **It would break apps.** A package ships one `net11.0` assembly to every .NET 11
   runtime, and Mono — which runs Blazor WebAssembly and .NET MAUI on Android and iOS —
   cannot execute runtime-async methods ("Runtime Async is not supported on this
   platform"). Microsoft builds Mono's own base library without it for that reason.
2. **It doesn't pay off for this library.** In a five-step fluent pipeline it saved ~20%
   of allocations when the source completed synchronously, but cost ~50% more when it
   truly suspended — the I/O case that matters. Each fluent step is handed the previous
   step's `Task`, and bridging back to a real `Task` at every step outweighs the state
   machine it replaces.

Your own code can still opt into runtime async (`<Features>runtime-async=on</Features>`);
it interoperates with Resultify as-is. CI also runs the whole test suite against a
runtime-async build of the library, so it is ready should either reason go away. To
measure it yourself, build with `-p:ResultifyRuntimeAsync=true` (packing such a build is
refused).

**Can I use this with FluentValidation?**
Yes. Collect `ValidationFailure` results into `ValidationError` instances
and pass them to `Result.Failure(errors)`.

## License

[MIT](LICENSE) © 2026 Jesper Bruhn Riddersholm
