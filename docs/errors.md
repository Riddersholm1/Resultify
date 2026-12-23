# Errors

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

## Metadata and causes

```csharp
var error = new Error("Payment.Failed", "Payment gateway rejected the transaction")
    .WithMetadata("TransactionId", txId)
    .WithMetadata("Amount", amount)
    .CausedBy(new Error("Gateway.Timeout", "Gateway did not respond"))
    .CausedBy(httpRequestException);
```

## Domain error registries (DDD pattern)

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

## Built-in error types

Five subtypes ship with sensible default codes:

| Type | Default Code | Use case |
|------|-------------|----------|
| `ValidationError` | `Validation.Invalid` or `Validation.{Property}` | Input / business-rule validation |
| `NotFoundError` | `NotFound` or `{Entity}.NotFound` | Lookup misses (HTTP 404) |
| `ConflictError` | `Conflict` | Concurrency / duplicate conflicts (HTTP 409) |
| `ForbiddenError` | `Forbidden` | Insufficient permissions (HTTP 403) |
| `ExceptionalError` | `Exception.{TypeName}` | Wrapped exceptions from `Try` / `TryAsync` |

## Custom error types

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

## Error querying

```csharp
if (result.HasError<ValidationError>())                               // by type
if (result.HasError<ValidationError>(e => e.PropertyName == "Email")) // by type + predicate
if (result.HasErrorCode("Customer.NotFound"))                         // by code
if (result.HasException<TimeoutException>())                          // wrapped exception
```

These look at the result's own errors, not at each error's `Causes`. None of them allocates.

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

## Integrating with validation libraries

Map each validation failure to a `ValidationError` and pass the collection to `Failure`, which
keeps every error. With FluentValidation, for example:

```csharp
ValidationResult validation = validator.Validate(command);
if (!validation.IsValid)
{
    return Result.Failure(validation.Errors.Select(f => new ValidationError(f.PropertyName, f.ErrorMessage)));
}
```
