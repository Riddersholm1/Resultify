#if NET11_0_OR_GREATER
using System.Runtime.CompilerServices;

namespace Resultify;

/// <example>
/// <para>
/// <b>On .NET 11 this is a C# 15 union type</b> with two cases, <see cref="Resultify.Success"/> and
/// <see cref="Resultify.Failure"/>. Patterns, <c>is</c> and <c>switch</c> test the case directly, and the
/// compiler checks that a <c>switch</c> covers both:
/// </para>
/// <code>
/// IResult response = DeleteCustomer(id) switch
/// {
///     Success         => TypedResults.NoContent(),
///     Failure failure => TypedResults.BadRequest(failure.Errors),
/// };
/// </code>
/// <para>
/// Matching is allocation-free. Property and positional patterns (<c>{ IsSuccess: true }</c>,
/// <c>(var ok, var errors)</c>) still apply to the result itself, as before. Since <c>default(Result)</c>
/// is a success, it matches <see cref="Resultify.Success"/>.
/// </para>
/// </example>
[Union]
public readonly partial struct Result : Result.IUnionMembers
{
    /// <summary>
    /// The members through which the C# compiler treats <see cref="Result"/> as a union type. You do not
    /// normally call these yourself: the compiler calls them for pattern matching and union conversions.
    /// </summary>
    /// <remarks>
    /// They live on a nested interface — the C# 15 "union member provider" — rather than on
    /// <see cref="Result"/> itself, so the union contract adds nothing to the result's own members.
    /// </remarks>
    public interface IUnionMembers : IUnion
    {
        /// <summary>Union conversion from <see cref="Resultify.Success"/>: produces a successful result.</summary>
        /// <param name="success">The success case.</param>
        /// <returns>A successful result.</returns>
        static Result Create(Success success) =>
            Result.Success();

        /// <summary>
        /// Union conversion from <see cref="Resultify.Failure"/>: produces a failed result carrying the same
        /// errors. The error list is shared, not copied — it is already sealed.
        /// </summary>
        /// <param name="failure">The failure case, as matched from another result.</param>
        /// <returns>A failed result carrying <paramref name="failure"/>'s errors.</returns>
        /// <exception cref="ArgumentException">Thrown for <c>default(Failure)</c>, which has no errors.</exception>
        static Result Create(Failure failure) =>
            FailureUnchecked(failure.ErrorsForResult(nameof(failure)));

        /// <summary>Whether the union holds a case. Always true: a result is a success or a failure.</summary>
        bool HasValue { get; }

        /// <summary>Non-boxing test for the success case.</summary>
        /// <param name="value">The success case when this result is successful.</param>
        /// <returns>True when this result is successful.</returns>
        bool TryGetValue(out Success value);

        /// <summary>Non-boxing test for the failure case.</summary>
        /// <param name="value">The failure case, carrying all errors, when this result failed.</param>
        /// <returns>True when this result failed.</returns>
        bool TryGetValue(out Failure value);
    }

    /// <summary>
    /// One boxed <see cref="Resultify.Success"/> shared by every <see cref="IUnion.Value"/> read on a
    /// success. It has no fields, so sharing it is safe and saves an allocation per read.
    /// </summary>
    private static readonly object BoxedSuccess = new Success();

    /// <summary>
    /// The boxing view of the union, for code that only knows <see cref="IUnion"/>. Pattern matching does
    /// not use it — it goes through the non-boxing <c>TryGetValue</c> members.
    /// </summary>
    object? IUnion.Value =>
        IsFailure
            ? new Failure(_errors)
            : BoxedSuccess;

    bool IUnionMembers.HasValue =>
        true;

    bool IUnionMembers.TryGetValue(out Success value)
    {
        value = default(Success);
        return IsSuccess;
    }

    bool IUnionMembers.TryGetValue(out Failure value)
    {
        if (IsFailure)
        {
            value = new Failure(_errors);
            return true;
        }

        value = default(Failure);
        return false;
    }
}
#endif
