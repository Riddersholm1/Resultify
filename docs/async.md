# Async pipelines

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

## Example: a CQS command handler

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
