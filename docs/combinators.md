# Combinators

## Creating results

```csharp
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


## Map — transform the value

```csharp
Result<string> name = Result<Customer>.Success(customer).Map(c => c.FullName);
```

A `null` mapped value becomes a failure with `Error.NullValue`.

## Bind — chain dependent operations

```csharp
Result<Order> result = GetCustomer(id)
    .Bind(customer => CreateOrder(customer))
    .Bind(order    => ValidateOrder(order));
```

## Ensure — add validation gates

```csharp
Result<int> result = Result<int>.Success(age)
    .Ensure(a => a >= 0,   "Age cannot be negative")
    .Ensure(a => a <= 150, "Age seems unrealistic");
```

When the check has to wait for something, such as a database, use `EnsureAsync`:

```csharp
Result<Customer> result = await Validate(command)
    .EnsureAsync(c => IsEmailFreeAsync(c.Email), CustomerErrors.EmailTaken);
```

Both take the error as an `Error`, a message, or a factory that runs only when the check fails. An
exception from the check is not turned into a failure; only `Try` and `TryAsync` do that.

## Match — collapse into a value

```csharp
IActionResult response = result.Match(
    onSuccess: value  => Ok(value),
    onFailure: errors => BadRequest(errors[0].Message));
```

## Switch — side effects based on outcome

Like `Match` but returns `void` (or `Task` for the async overload).

```csharp
result.Switch(
    onSuccess: value  => logger.LogInformation("Got {Value}", value),
    onFailure: errors => logger.LogWarning("Failed: {Errors}", errors));
```

## Tap — side effect on success

```csharp
var result = GetCustomer(id)
    .Tap(c  => logger.LogInformation("Found customer {Id}", c.Id))
    .Bind(c => CreateOrder(c));
```

## TapError — side effect on failure

```csharp
var result = GetCustomer(id)
    .TapError(errors => logger.LogWarning("Lookup failed: {Errors}", errors));
```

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

// Extension on IEnumerable<Result<T>> — either all values or all errors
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
