using Resultify.Errors;

namespace Resultify.Tests;

/// <summary>
/// Every form of <c>EnsureAsync</c> on a <c>Result&lt;T&gt;</c>: three kinds of error, on the result
/// itself and on a pipeline. All run through the same tests, so no form can drift from the others.
/// </summary>
public sealed class TypedEnsureAsyncTests
{
    public delegate Task<Result<int>> Gate(Result<int> result, Func<int, Task<bool>> predicate);

    public static TheoryData<string, Gate> Forms() => new()
    {
        { "Error", (r, predicate) => r.EnsureAsync(predicate, new Error("gated")) },
        { "message", (r, predicate) => r.EnsureAsync(predicate, "gated") },
        { "factory", (r, predicate) => r.EnsureAsync(predicate, _ => new Error("gated")) },
        { "pipeline, Error", (r, predicate) => Task.FromResult(r).EnsureAsync(predicate, new Error("gated")) },
        { "pipeline, message", (r, predicate) => Task.FromResult(r).EnsureAsync(predicate, "gated") },
        { "pipeline, factory", (r, predicate) => Task.FromResult(r).EnsureAsync(predicate, _ => new Error("gated")) },
    };

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task WhenThePredicatePasses_ShouldKeepTheValue(string form, Gate gate)
    {
        Result<int> result = await gate(Result<int>.Success(5), v => Task.FromResult(v == 5));

        Assert.True(result.IsSuccess, form);
        Assert.Equal(5, result.Value);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task WhenThePredicateFails_ShouldFailWithTheError(string form, Gate gate)
    {
        Result<int> result = await gate(Result<int>.Success(5), v => Task.FromResult(v != 5));

        Assert.True(result.IsFailure, form);
        Assert.Equal("gated", Assert.Single(result.Errors).Message);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task OnAFailure_ShouldKeepTheErrorsAndNotRunThePredicate(string form, Gate gate)
    {
        var ran = false;

        Result<int> result = await gate(Result<int>.Failure("earlier"), _ => { ran = true; return Task.FromResult(true); });

        Assert.False(ran, form);
        Assert.Equal("earlier", Assert.Single(result.Errors).Message);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task ShouldWaitForAPredicateThatHasNotFinished(string form, Gate gate)
    {
        TaskCompletionSource<bool> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<Result<int>> pending = gate(Result<int>.Success(5), _ => answer.Task);
        Assert.False(pending.IsCompleted, form);
        answer.SetResult(false);

        Assert.Equal("gated", (await pending).FirstError.Message);
    }

    /// <summary>The exception is on the returned task even when the predicate throws before returning one.</summary>
    [Theory]
    [MemberData(nameof(Forms))]
    public async Task WhenThePredicateThrows_ShouldFaultTheReturnedTask(string form, Gate gate)
    {
        Task<Result<int>> faulted = gate(Result<int>.Success(5), _ => throw new TimeoutException(form));

        Assert.Equal(form, (await Assert.ThrowsAsync<TimeoutException>(() => faulted)).Message);
    }

    /// <summary>A cancelled check is neither a pass nor a failure of the gate.</summary>
    [Theory]
    [MemberData(nameof(Forms))]
    public async Task WhenThePredicateIsCancelled_ShouldCancelTheReturnedTask(string form, Gate gate)
    {
        Task<Result<int>> cancelled = gate(Result<int>.Success(5), _ => Task.FromCanceled<bool>(new CancellationToken(canceled: true)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        Assert.True(cancelled.IsCanceled, form);
    }

    [Fact]
    public async Task TheFactory_ShouldRunOnlyWhenThePredicateFails_AndSeeTheValue()
    {
        var calls = 0;
        Error Create(int value)
        {
            calls++;
            return new Error($"{value} is taken");
        }

        await Result<int>.Success(5).EnsureAsync(_ => Task.FromResult(true), Create);
        await Task.FromResult(Result<int>.Success(5)).EnsureAsync(_ => Task.FromResult(true), Create);
        Assert.Equal(0, calls);

        Assert.Equal("5 is taken", (await Result<int>.Success(5).EnsureAsync(_ => Task.FromResult(false), Create)).FirstError.Message);
        Assert.Equal("6 is taken", (await Task.FromResult(Result<int>.Success(6)).EnsureAsync(_ => Task.FromResult(false), Create)).FirstError.Message);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ShouldReadAsOneChainWithTheOtherCombinators()
    {
        Result<string> result = await Result<int>.Success(5)
            .EnsureAsync(v => Task.FromResult(v > 0), "too small")
            .Ensure(v => v < 10, "too large")
            .EnsureAsync(v => Task.FromResult(v != 7), "unlucky")
            .Map(v => $"v={v}");

        Assert.Equal("v=5", result.Value);
    }
}

/// <summary>The same for a <c>Result</c> without a value.</summary>
public sealed class EnsureAsyncTests
{
    public delegate Task<Result> Gate(Result result, Func<Task<bool>> predicate);

    public static TheoryData<string, Gate> Forms() => new()
    {
        { "Error", (r, predicate) => r.EnsureAsync(predicate, new Error("gated")) },
        { "message", (r, predicate) => r.EnsureAsync(predicate, "gated") },
        { "factory", (r, predicate) => r.EnsureAsync(predicate, () => new Error("gated")) },
        { "pipeline, Error", (r, predicate) => Task.FromResult(r).EnsureAsync(predicate, new Error("gated")) },
        { "pipeline, message", (r, predicate) => Task.FromResult(r).EnsureAsync(predicate, "gated") },
        { "pipeline, factory", (r, predicate) => Task.FromResult(r).EnsureAsync(predicate, () => new Error("gated")) },
    };

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task ShouldGateOnTheAnswer(string form, Gate gate)
    {
        Assert.True((await gate(Result.Success(), () => Task.FromResult(true))).IsSuccess, form);

        Result failed = await gate(Result.Success(), () => Task.FromResult(false));
        Assert.Equal("gated", Assert.Single(failed.Errors).Message);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task OnAFailure_ShouldKeepTheErrorsAndNotRunThePredicate(string form, Gate gate)
    {
        var ran = false;

        Result result = await gate(Result.Failure("earlier"), () => { ran = true; return Task.FromResult(true); });

        Assert.False(ran, form);
        Assert.Equal("earlier", Assert.Single(result.Errors).Message);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task ShouldWaitForAPredicateThatHasNotFinished(string form, Gate gate)
    {
        TaskCompletionSource<bool> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<Result> pending = gate(Result.Success(), () => answer.Task);
        Assert.False(pending.IsCompleted, form);
        answer.SetResult(false);

        Assert.Equal("gated", (await pending).FirstError.Message);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task WhenThePredicateThrows_ShouldFaultTheReturnedTask(string form, Gate gate)
    {
        Task<Result> faulted = gate(Result.Success(), () => throw new TimeoutException(form));

        Assert.Equal(form, (await Assert.ThrowsAsync<TimeoutException>(() => faulted)).Message);
    }

    [Fact]
    public async Task TheFactory_ShouldNotRunWhenThePredicatePasses()
    {
        var calls = 0;
        Error Create()
        {
            calls++;
            return new Error("never");
        }

        await Result.Success().EnsureAsync(() => Task.FromResult(true), Create);
        await Task.FromResult(Result.Success()).EnsureAsync(() => Task.FromResult(true), Create);

        Assert.Equal(0, calls);
    }
}
