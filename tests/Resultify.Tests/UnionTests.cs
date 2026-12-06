#if NET11_0_OR_GREATER
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Resultify.Errors;

namespace Resultify.Tests;

/// <summary>
/// On .NET 11, <see cref="Result"/> and <see cref="Result{TValue}"/> are C# 15 union types. These tests pin
/// what that adds — case patterns, exhaustive switches, union conversions, allocation-free matching — and,
/// just as importantly, what it leaves alone: property and positional patterns keep binding to the result.
/// </summary>
/// <remarks>
/// Every <c>switch</c> here deliberately has no discard arm. CI builds with <c>-warnaserror</c>, so if the
/// compiler ever stopped treating the two cases as exhaustive, the build would fail on CS8509.
/// </remarks>
public sealed class UnionTests
{
    private sealed record Customer(string Name);

    private static Result<Customer> Found() => Result<Customer>.Success(new Customer("Ada"));

    private static Result<Customer> Missing() => Result<Customer>.Failure(new NotFoundError("Customer", 42));

    private static string Describe(Result<Customer> result) =>
        result switch
        {
            Customer customer => $"found {customer.Name}",
            Failure failure => $"failed {failure.FirstError.Code}",
        };

    private static string Describe(Result<int> result) =>
        result switch
        {
            int value => $"value {value}",
            Failure failure => $"failed {failure.FirstError.Code}",
        };

    private static string Describe(Result result) =>
        result switch
        {
            Success => "success",
            Failure failure => $"failed {failure.FirstError.Code}",
        };

    // ── Case patterns and exhaustive switches ────────────────

    [Fact]
    public void Switch_OnReferenceTypeResult_ShouldSelectTheMatchingCase()
    {
        Assert.Equal("found Ada", Describe(Found()));
        Assert.Equal("failed Customer.NotFound", Describe(Missing()));
    }

    [Fact]
    public void Switch_OnValueTypeResult_ShouldSelectTheMatchingCase()
    {
        Assert.Equal("value 42", Describe(Result<int>.Success(42)));
        Assert.Equal("failed Bad", Describe(Result<int>.Failure("Bad", "bad")));
    }

    [Fact]
    public void Switch_OnNonGenericResult_ShouldSelectTheMatchingCase()
    {
        Assert.Equal("success", Describe(Result.Success()));
        Assert.Equal("failed Bad", Describe(Result.Failure("Bad", "bad")));
    }

    [Fact]
    public void IsPattern_ShouldTestAndBindTheCase()
    {
        Assert.True(Found() is Customer { Name: "Ada" });
        Assert.False(Found() is Failure);
        Assert.True(Missing() is Failure { FirstError: NotFoundError { EntityId: 42 } });
        Assert.False(Missing() is Customer);
    }

    [Fact]
    public void NonGenericResult_ShouldMatchExactlyOneCaseAndNeverNull()
    {
        Assert.False(Result.Success() is Failure);
        Assert.False(Result.Failure("x") is Success);
        Assert.False(Result.Success() is null);
        Assert.False(Result.Failure("x") is null);
        Assert.False(default(Result) is null);
    }

    [Fact]
    public void ConstantPattern_ShouldTestTheValue()
    {
        Assert.True(Result<int>.Success(5) is 5);
        Assert.False(Result<int>.Success(5) is 6);
        Assert.False(Result<int>.Failure("x") is 0);
    }

    [Fact]
    public void FailurePattern_ShouldExposeAllErrorsForListPatterns()
    {
        Result<int> result = Result<int>.Failure([new ValidationError("Name", "required"), new ValidationError("Age", "too young")]);

        bool matched = result is Failure { Errors: [ValidationError { PropertyName: "Name" }, ValidationError { PropertyName: "Age" }] };

        Assert.True(matched);
    }

    [Fact]
    public void FailurePositionalPattern_ShouldBindTheErrors()
    {
        Result result = Result.Failure("boom");

        Assert.True(result is Failure(var errors) && errors.Count == 1 && errors[0].Message == "boom");
    }

    [Fact]
    public async Task Switch_OnAwaitedPipeline_ShouldSelectTheMatchingCase()
    {
        // `await x switch { … }` would switch on the task; the await has to be parenthesised.
        string outcome = (await Task.FromResult(Found()).Map(c => c.Name.Length)) switch
        {
            int length => $"length {length}",
            Failure => "failed",
        };

        Assert.Equal("length 3", outcome);
    }

    [Fact]
    public void NullableResult_ShouldMatchTheCaseOfTheWrappedResult()
    {
        Result<int>? present = Result<int>.Failure("x");
        Result<int>? absent = null;

        Assert.True(present is Failure);
        Assert.False(absent is Failure);
        Assert.False(absent is int);
    }

    // ── What union matching leaves alone ─────────────────────

    [Fact]
    public void PropertyPatterns_ShouldStillBindToTheResultItself()
    {
        Result<int> success = Result<int>.Success(7);
        Result<int> failure = Result<int>.Failure("x");

        Assert.True(success is { IsSuccess: true, Value: 7 });
        Assert.True(failure is { IsFailure: true, Errors.Count: 1 });
        Assert.True(Result.Success() is { IsSuccess: true });
    }

    [Fact]
    public void PositionalPatterns_ShouldStillUseTheResultsDeconstruct()
    {
        Assert.True(Result<int>.Success(7) is (true, 7, { Count: 0 }));
        Assert.True(Result.Failure("x") is (false, { Count: 1 }));
    }

    [Fact]
    public void BoolPropertySwitch_ShouldStillBeExhaustive()
    {
        string outcome = Result<int>.Success(1) switch
        {
            { IsSuccess: true } => "ok",
            { IsSuccess: false } => "failed",
        };

        Assert.Equal("ok", outcome);
    }

    [Fact]
    public void TryGetValue_WithOutVar_ShouldStillBindTheValue()
    {
        // The union contract adds a TryGetValue(out Failure) overload. It is implemented explicitly so
        // that this existing call shape does not become ambiguous.
        Assert.True(Result<int>.Success(3).TryGetValue(out var value));
        Assert.Equal(3, value);
    }

    // ── default values ───────────────────────────────────────

    [Fact]
    public void DefaultNonGenericResult_ShouldMatchSuccess()
    {
        Assert.Equal("success", Describe(default(Result)));
    }

    [Fact]
    public void DefaultValueTypeResult_ShouldMatchItsDefaultValue()
    {
        // Consistent with the rest of the library: default(Result<int>) is a success carrying 0.
        Assert.Equal("value 0", Describe(default(Result<int>)));
    }

    [Fact]
    public void DefaultReferenceTypeResult_ShouldMatchOnlyNull()
    {
        Result<Customer> result = default;

        Assert.True(result is null);
        Assert.False(result is Customer);
        Assert.False(result is Failure);
        Assert.Throws<SwitchExpressionException>(() => Describe(result));
    }

    // ── Union conversions ────────────────────────────────────

    [Fact]
    public void Failure_ShouldConvertToAResultOfAnotherValueType()
    {
        Result<Customer> lookup = Missing();
        Result<int> converted = Result<int>.Failure("unused");

        if (lookup is Failure failure)
        {
            converted = failure;
        }

        Assert.True(converted.IsFailure);
        Assert.Same(lookup.Errors, converted.Errors);
    }

    [Fact]
    public void Failure_ShouldConvertBetweenGenericAndNonGenericResults()
    {
        Result<int> typed = Result<int>.Failure("typed");
        Result untyped = Result.Failure("untyped");

        Result fromTyped = typed is Failure f1 ? f1 : Result.Success();
        Result<int> fromUntyped = untyped is Failure f2 ? f2 : Result<int>.Success(0);

        Assert.Same(typed.Errors, fromTyped.Errors);
        Assert.Same(untyped.Errors, fromUntyped.Errors);
    }

    [Fact]
    public void Failure_ShouldPropagateFromAnEarlyReturn()
    {
        static Result<int> NameLength(Result<Customer> lookup)
        {
            if (lookup is Failure failure)
            {
                return failure;
            }

            return lookup.Value.Name.Length;
        }

        Assert.Equal(3, NameLength(Found()).Value);
        Assert.True(NameLength(Missing()).HasError<NotFoundError>());
    }

    [Fact]
    public void Success_ShouldConvertToASuccessfulResult()
    {
        Result result = new Success();

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void DefaultFailure_ShouldBeRejectedWhenConvertedToAResult()
    {
        ArgumentException typed = Assert.Throws<ArgumentException>(() => (Result<int>)default(Failure));
        ArgumentException untyped = Assert.Throws<ArgumentException>(() => (Result)default(Failure));

        Assert.Equal("failure", typed.ParamName);
        Assert.Equal("failure", untyped.ParamName);
    }

    [Fact]
    public void ValueUnionFactory_ShouldBehaveLikeTheImplicitConversion()
    {
        Result<string> fromValue = Result<string>.IUnionMembers.Create("hi");
        Result<string> fromNull = Result<string>.IUnionMembers.Create(null!);

        Assert.Equal("hi", fromValue.Value);
        Assert.Equal(Error.NullValue, fromNull.FirstError);
    }

    [Fact]
    public void ImplicitValueConversion_ShouldStillWinOverTheUnionConversion()
    {
        // Both apply to a string; the user-defined conversion keeps its null-to-failure behaviour.
        Result<string> result = (string?)null;

        Assert.Equal(Error.NullValue, result.FirstError);
    }

    // ── Boxing view (IUnion.Value) ───────────────────────────

    [Fact]
    public void IUnionValue_ShouldExposeTheCaseAsObject()
    {
        Assert.Equal(42, ((IUnion)Result<int>.Success(42)).Value);
        Assert.IsType<Failure>(((IUnion)Result<int>.Failure("x")).Value);
        Assert.Null(((IUnion)default(Result<string>)).Value);
        Assert.IsType<Success>(((IUnion)Result.Success()).Value);
        Assert.IsType<Failure>(((IUnion)Result.Failure("x")).Value);
    }

    // ── Allocation ───────────────────────────────────────────

    [Fact]
    public void Matching_ShouldNotAllocate()
    {
        // Only an optimised library build can be held to zero: unoptimised JIT code keeps the box that a
        // null test on an unconstrained TValue emits, which the optimiser removes for value types. The
        // package ships a Release build, and CI tests one, so this measures what consumers get.
        bool optimised = typeof(Result).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled != true;
        Assert.SkipUnless(optimised, "Allocation is only meaningful against an optimised (Release) build of Resultify.");

        Result<int> valueResult = Result<int>.Success(1);
        Result<int> failedValueResult = Result<int>.Failure("x");
        Result success = Result.Success();
        Result failed = Result.Failure("x");

        static int Run(Result<int> a, Result<int> b, Result c, Result d)
        {
            int sum = 0;
            sum += a switch { int v => v, Failure => 0 };
            sum += b switch { int v => v, Failure f => f.Errors.Count };
            sum += c switch { Success => 1, Failure => 0 };
            sum += d switch { Success => 1, Failure f => f.Errors.Count };
            return sum;
        }

        for (int i = 0; i < 1_000; i++)
        {
            Run(valueResult, failedValueResult, success, failed); // warm up past tiered compilation
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        int total = 0;
        for (int i = 0; i < 1_000; i++)
        {
            total += Run(valueResult, failedValueResult, success, failed);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(4_000, total);
        Assert.Equal(0, allocated);
    }

    // ── Failure and Success values ───────────────────────────

    [Fact]
    public void Failure_ShouldExposeTheResultsErrors()
    {
        Result<int> result = Result<int>.Failure([new Error("A", "first"), new Error("B", "second")]);

        Failure failure = result is Failure f ? f : default;

        Assert.Same(result.Errors, failure.Errors);
        Assert.Equal("A", failure.FirstError.Code);
        Assert.Equal("Failure ([A] first; [B] second)", failure.ToString());
    }

    [Fact]
    public void DefaultFailure_ShouldBeEmpty()
    {
        Failure failure = default;

        Assert.Empty(failure.Errors);
        Assert.Equal(Error.None, failure.FirstError);
    }

    [Fact]
    public void Failure_ShouldCompareByErrorSequence()
    {
        Failure a = Result.Failure("A", "x") is Failure fa ? fa : default;
        Failure b = Result<int>.Failure("A", "x") is Failure fb ? fb : default;
        Failure c = Result.Failure("C", "x") is Failure fc ? fc : default;

        Assert.True(a == b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a != c);
        Assert.False(a.Equals((object)c));
    }

    [Fact]
    public void Success_ShouldAlwaysBeEqual()
    {
        Success a = default;
        Success b = new();

        Assert.True(a == b);
        Assert.False(a != b);
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal("Success", a.ToString());
    }

    // ── Known interaction: System.Text.Json ──────────────────

    [Fact]
    public void SystemTextJson_ShouldRejectDefaultSerializationOfAUnionResult()
    {
        // Pins a documented 3.0 behaviour change. System.Text.Json in .NET 11 handles [Union] types itself
        // and expects public single-parameter constructors, which Result deliberately does not have. Before
        // 3.0 it serialized every public property instead — including Value, which throws on a failure.
        // Register a JsonConverter (it takes precedence) or map results to DTOs. If this starts passing a
        // future runtime has changed the rules, and the 3.0.0 upgrade notes in CHANGELOG.md need revisiting.
        Assert.Throws<InvalidOperationException>(() => JsonSerializer.Serialize(Result<int>.Success(1)));
    }
}
#endif
