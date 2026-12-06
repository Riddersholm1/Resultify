# Riddersholm.Resultify

[![Build](https://img.shields.io/github/actions/workflow/status/Riddersholm1/Resultify/pipeline.yml?branch=main&logo=github&label=build)](https://github.com/Riddersholm1/Resultify/actions/workflows/pipeline.yml)
[![Coverage](https://img.shields.io/codecov/c/github/Riddersholm1/Resultify?logo=codecov&label=coverage)](https://codecov.io/gh/Riddersholm1/Resultify)
[![NuGet](https://img.shields.io/nuget/v/Riddersholm.Resultify?logo=nuget&label=nuget)](https://www.nuget.org/packages/Riddersholm.Resultify)
[![Downloads](https://img.shields.io/nuget/dt/Riddersholm.Resultify?logo=nuget&label=downloads)](https://www.nuget.org/packages/Riddersholm.Resultify)
[![.NET](https://img.shields.io/badge/.NET-10%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download)
[![License](https://img.shields.io/github/license/Riddersholm1/Resultify?label=license)](https://github.com/Riddersholm1/Resultify/blob/main/LICENSE)

An immutable, allocation-free Result pattern for .NET 10 and .NET 11.

```csharp
Result<OrderId> result = await GetCustomer(id)
    .Ensure(c => c.IsActive, CustomerErrors.Inactive)
    .BindAsync(c => CreateOrder(c, ct))
    .Map(order => order.Id);
```

## Features

- **Zero-allocation success path** — `Result` and `Result<TValue>` are `readonly struct`s.
- **Immutable and thread-safe** — share instances freely across threads.
- **Rich errors** — machine-readable codes, structured metadata and causal chains.
- **Functional combinators** — `Map`, `Bind`, `Ensure`, `Match`, `Switch`, `Tap`, `TapError`, `Try`, `Merge`.
- **First-class async** — every combinator has an async overload and a fluent `Task<Result<T>>` extension.
- **C# 15 union types on .NET 11** — exhaustive `switch` over `TValue` / `Failure`, allocation-free.
- **AOT- and trim-compatible**, with zero dependencies.

## Installation

```sh
dotnet add package Riddersholm.Resultify
```

The package targets `net10.0` and `net11.0`. Union pattern matching needs .NET 11; everything else
works on both.

## Quick start

Define errors once, and return either a value or an error — both convert implicitly:

```csharp
using Resultify;
using Resultify.Errors;

public static class CustomerErrors
{
    public static readonly Error NotFound = new("Customer.NotFound", "The customer was not found.");
    public static readonly Error Inactive = new("Customer.Inactive", "The customer is inactive.");
}

public Result<Customer> Find(int id) =>
    customers.TryGetValue(id, out var customer) ? customer : CustomerErrors.NotFound;
```

Compose with combinators, or — on .NET 11 — with native union pattern matching:

```csharp
IResult response = Find(id)
    .Ensure(c => c.IsActive, CustomerErrors.Inactive)
    .Match(
        onSuccess: customer => Results.Ok(customer),
        onFailure: errors   => Results.BadRequest(errors));

IResult matched = Find(id) switch
{
    Customer customer => Results.Ok(customer),
    Failure failure   => Results.BadRequest(failure.Errors),
};
```

## Documentation

| Topic | Description |
|---|---|
| [Errors](https://github.com/Riddersholm1/Resultify/blob/main/docs/errors.md) | Codes, metadata, causes, built-in and custom error types |
| [Combinators](https://github.com/Riddersholm1/Resultify/blob/main/docs/combinators.md) | `Map`, `Bind`, `Ensure`, `Match`, `Try`, `Merge`, conversions and equality |
| [Async pipelines](https://github.com/Riddersholm1/Resultify/blob/main/docs/async.md) | Fluent `Task<Result<T>>` chains and their limits |
| [Union types](https://github.com/Riddersholm1/Resultify/blob/main/docs/union-types.md) | C# 15 pattern matching and early return on .NET 11 |
| [Design decisions](https://github.com/Riddersholm1/Resultify/blob/main/docs/design-decisions.md) | Why structs, `default` results, thread safety, runtime async |
| [Changelog](https://github.com/Riddersholm1/Resultify/blob/main/CHANGELOG.md) | Release notes and upgrade guides |

## Contributing

Contributions are welcome — see [CONTRIBUTING.md](https://github.com/Riddersholm1/Resultify/blob/main/CONTRIBUTING.md).
Please report security issues privately, as described in [SECURITY.md](https://github.com/Riddersholm1/Resultify/blob/main/SECURITY.md).
This project follows a [Code of Conduct](https://github.com/Riddersholm1/Resultify/blob/main/CODE_OF_CONDUCT.md).

## License

[MIT](https://github.com/Riddersholm1/Resultify/blob/main/LICENSE) © 2026 Jesper Bruhn Riddersholm
