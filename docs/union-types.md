# Union types (.NET 11, C# 15)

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

## Early return, `await` and all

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

## What stays the same

- Property, positional and empty patterns still bind to the result itself: `{ IsSuccess: true }`,
  `{ Value: var v }`, `(true, var v, _)` and `{ }` mean what they meant in 2.x.
- Matching is **allocation-free**, value types included. The compiler goes through non-boxing members,
  and `Success` and `Failure` are `readonly struct`s that wrap the result's existing error list.
- `default(Result)` matches `Success` and `default(Result<int>)` matches `0`, as before.
  `default(Result<Customer>)` holds no case, so it matches only `null`; a `switch` without a `null` arm
  throws `SwitchExpressionException` for it, just as `.Value` throws. Don't hand out `default`.

**Known compiler issue (SDK 11.0.100 and 11.0.101).** Inside a loop, a union `switch` can be reported as not
handling `null` (CS8655) when the loop body *also* produces a `default` struct value — typically
`Foo(id, default)` for a `CancellationToken`. It happens with any C# 15 union, not only Resultify's.
Pass `CancellationToken.None` instead, move the `switch` into a helper method, or add a
`null => throw new UnreachableException()` arm (harmless elsewhere, and true to `default` results).

`Failure` and `Success` only come from matching a result; `default(Failure)` has no errors, and
converting it into a result throws `ArgumentException`. The union contract lives on a nested
`IUnionMembers` interface (C# 15's "member provider"), so it adds nothing to `Result`'s own members —
`Value` stays strongly typed.
