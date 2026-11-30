#if NET11_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Resultify.Errors;

namespace Resultify;

/// <example>
/// <para>
/// <b>On .NET 11 this is a C# 15 union type</b> with two cases: <typeparamref name="TValue"/> itself and
/// <see cref="Resultify.Failure"/>. Patterns, <c>is</c> and <c>switch</c> test the case directly, and the compiler
/// checks that a <c>switch</c> covers both:
/// </para>
/// <code>
/// IResult response = GetCustomer(id) switch
/// {
///     Customer customer => TypedResults.Ok(customer),
///     Failure failure   => TypedResults.BadRequest(failure.Errors),
/// };
///
/// if (GetCustomer(id) is Customer customer) { ... }
/// </code>
/// <para>
/// Matching is allocation-free, also for value types. Property and positional patterns
/// (<c>{ IsSuccess: true }</c>, <c>{ Value: var v }</c>, <c>(var ok, var value, var errors)</c>) still apply
/// to the result itself, as before.
/// </para>
/// <para>
/// A type pattern that names the result's own type — <c>result is Result&lt;int&gt; r</c> where
/// <c>result</c> is already a <c>Result&lt;int&gt;</c> — no longer compiles (CS8121), because the pattern
/// now tests the union's case. It was always true; write <c>result is var r</c> instead.
/// </para>
/// <para>
/// <c>default(Result&lt;TValue&gt;)</c> over a reference type holds no case at all, so it matches only
/// <c>null</c>; a <c>switch</c> that has no <c>null</c> arm throws <see cref="SwitchExpressionException"/>
/// for it, in line with <see cref="Value"/> throwing.
/// </para>
/// </example>
[Union]
public readonly partial struct Result<TValue> : Result<TValue>.IUnionMembers
{
    /// <summary>
    /// The members through which the C# compiler treats <see cref="Result{TValue}"/> as a union type. You
    /// do not normally call these yourself: the compiler calls them for pattern matching and union
    /// conversions.
    /// </summary>
    /// <remarks>
    /// They live on a nested interface — the C# 15 "union member provider" — rather than on
    /// <see cref="Result{TValue}"/> itself, because the union contract's <c>object? Value</c> would clash
    /// with the result's own strongly typed <see cref="Result{TValue}.Value"/>.
    /// </remarks>
    [SuppressMessage(
        "Design",
        "CA1000:Do not declare static members on generic types",
        Justification = "The C# 15 union pattern requires the creation members to be static members of the member provider.")]
    public interface IUnionMembers : IUnion
    {
        /// <summary>
        /// Union conversion from <typeparamref name="TValue"/>. Behaves exactly like the implicit conversion
        /// from a value — which takes precedence wherever both apply: non-null becomes a success, null a
        /// failure with <see cref="Error.NullValue"/>.
        /// </summary>
        /// <param name="value">The value to wrap. May be null.</param>
        /// <returns>A success carrying <paramref name="value"/>, or a failure with <see cref="Error.NullValue"/>.</returns>
        static Result<TValue> Create(TValue value) =>
            Result<TValue>.Create(value);

        /// <summary>
        /// Union conversion from <see cref="Resultify.Failure"/>: produces a failed result carrying the same errors,
        /// whichever result type they came from. The error list is shared, not copied — it is already sealed.
        /// </summary>
        /// <param name="failure">The failure case, as matched from another result.</param>
        /// <returns>A failed result carrying <paramref name="failure"/>'s errors.</returns>
        /// <exception cref="ArgumentException">Thrown for <c>default(Failure)</c>, which has no errors.</exception>
        static Result<TValue> Create(Failure failure) =>
            FailureUnchecked(failure.ErrorsForResult(nameof(failure)));

        /// <summary>
        /// Whether the union holds a case. False only for <c>default(Result&lt;TValue&gt;)</c> over a
        /// reference type, whose value is null.
        /// </summary>
        bool HasValue { get; }

        /// <summary>Non-boxing test for the success case.</summary>
        /// <param name="value">The non-null success value, when this method returns true.</param>
        /// <returns>True for a success carrying a value.</returns>
        bool TryGetValue([MaybeNullWhen(false)] out TValue value);

        /// <summary>Non-boxing test for the failure case.</summary>
        /// <param name="value">The failure case, carrying all errors, when this result failed.</param>
        /// <returns>True when this result failed.</returns>
        bool TryGetValue(out Failure value);
    }

    // IUnionMembers.TryGetValue(out TValue) is implemented by the public TryGetValue, whose contract —
    // true exactly when this is a success carrying a non-null value — is the union's success test.

    /// <summary>
    /// The boxing view of the union, for code that only knows <see cref="IUnion"/>. Pattern matching does
    /// not use it — it goes through the non-boxing <c>TryGetValue</c> members.
    /// </summary>
    object? IUnion.Value =>
        IsFailure
            ? new Failure(_errors)
            : ValueOrDefault;

    bool IUnionMembers.HasValue =>
        IsFailure || ValueOrDefault is not null;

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
