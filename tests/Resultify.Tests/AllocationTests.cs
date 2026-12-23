using Resultify.Errors;

namespace Resultify.Tests;

/// <summary>
/// The library promises a success path without allocations. These members broke it without any test
/// noticing: the error queries went through LINQ, which allocates an iterator before it looks at the
/// (empty) list, and <c>Ensure(predicate, string)</c> built its error before running the predicate.
/// </summary>
public sealed class AllocationTests
{
    private static readonly Result Ok = Result.Success();
    private static readonly Result<int> OkInt = Result<int>.Success(1);

    // Nothing matches, so every query walks the whole list.
    private static readonly Result Failed = Result.Failure([new Error("a", "x"), new NotFoundError("b", 1), new Error("c", "z")]);
    private static readonly Result<int> FailedInt = Result<int>.Failure(Failed.Errors);

    public static TheoryData<string, Func<bool>> Cases() => new()
    {
        { "Result.HasError<T> on a success", static () => !Ok.HasError<ConflictError>() },
        { "Result.HasError<T>(predicate) on a success", static () => !Ok.HasError<Error>(static _ => true) },
        { "Result.HasErrorCode on a success", static () => !Ok.HasErrorCode("missing") },
        { "Result.HasException<T> on a success", static () => !Ok.HasException<TimeoutException>() },
        { "Result.Ensure(predicate, string) on a success", static () => Ok.Ensure(static () => true, "bad").IsSuccess },
        { "Result<T>.HasError<T> on a success", static () => !OkInt.HasError<ConflictError>() },
        { "Result<T>.HasError<T>(predicate) on a success", static () => !OkInt.HasError<Error>(static _ => true) },
        { "Result<T>.HasErrorCode on a success", static () => !OkInt.HasErrorCode("missing") },
        { "Result<T>.HasException<T> on a success", static () => !OkInt.HasException<TimeoutException>() },
        { "Result<T>.Ensure(predicate, string) on a success", static () => OkInt.Ensure(static x => x > 0, "bad").IsSuccess },
        { "Result.HasError<T> on a failure", static () => !Failed.HasError<ConflictError>() },
        { "Result.HasErrorCode on a failure", static () => !Failed.HasErrorCode("missing") },
        { "Result<T>.HasError<T> on a failure", static () => !FailedInt.HasError<ConflictError>() },
        { "Result<T>.HasException<T> on a failure", static () => !FailedInt.HasException<TimeoutException>() },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Member_ShouldNotAllocate(string name, Func<bool> act)
    {
        Assert.True(act(), name); // also runs static initialisers and caches the lambdas

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            act();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
