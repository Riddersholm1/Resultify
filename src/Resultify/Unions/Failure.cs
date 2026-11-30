#if NET11_0_OR_GREATER
using Resultify.Errors;

namespace Resultify;

/// <summary>
/// The failure case of <see cref="Result"/> and <see cref="Result{TValue}"/> when they are matched as
/// C# 15 union types: the errors a failed result carries.
/// </summary>
/// <remarks>
/// <para>
/// You get one by pattern matching a failed result, never by constructing it:
/// </para>
/// <code>
/// IResult response = GetCustomer(id) switch
/// {
///     Customer customer => TypedResults.Ok(customer),
///     Failure failure   => TypedResults.BadRequest(failure.Errors),
/// };
/// </code>
/// <para>
/// A failure converts implicitly to <em>any</em> <see cref="Result"/> or <see cref="Result{TValue}"/>,
/// so a failed step can be returned as-is from a method with a different value type. The error list is
/// handed over, not copied or revalidated:
/// </para>
/// <code>
/// Result&lt;Order&gt; PlaceOrder(int customerId)
/// {
///     Result&lt;Customer&gt; lookup = GetCustomer(customerId);
///     if (lookup is Failure failure)
///     {
///         return failure; // a Result&lt;Customer&gt; failure, returned as a Result&lt;Order&gt;
///     }
///
///     return CreateOrder(lookup.Value);
/// }
/// </code>
/// <para>
/// A <c>readonly struct</c>, so matching a failure never allocates. Like any struct it has a
/// <c>default</c> value that no result produced; that value carries no errors, and converting it into a
/// result throws <see cref="ArgumentException"/>, because a failure without errors does not exist.
/// </para>
/// </remarks>
public readonly struct Failure : IEquatable<Failure>
{
    private readonly IReadOnlyList<Error>? _errors;

    /// <summary>Wraps the sealed error list of a failed result. No copy: see <c>ResultHelper.Seal</c>.</summary>
    internal Failure(IReadOnlyList<Error> errors) =>
        _errors = errors;

    /// <summary>All errors of the failed result, in order.</summary>
    /// <value>
    /// The same read-only, immutable list the result exposes as <c>Errors</c>. Never empty for a failure
    /// obtained from a result; empty only for <c>default(Failure)</c>.
    /// </value>
    public IReadOnlyList<Error> Errors => _errors ?? ResultHelper.EmptyErrors;

    /// <summary>The first error; <see cref="Error.None"/> only for <c>default(Failure)</c>.</summary>
    public Error FirstError =>
        _errors is { Count: > 0 }
            ? _errors[0]
            : Error.None;

    /// <summary>Deconstruct into the errors, so a positional pattern can bind them: <c>Failure(var errors)</c>.</summary>
    /// <param name="errors">All errors of the failed result.</param>
    public void Deconstruct(out IReadOnlyList<Error> errors) =>
        errors = Errors;

    /// <summary>
    /// The error list to build a failed result from, for the union conversions into
    /// <see cref="Result"/> and <see cref="Result{TValue}"/>.
    /// </summary>
    /// <param name="paramName">The parameter to name if this is <c>default(Failure)</c>.</param>
    /// <exception cref="ArgumentException">Thrown for <c>default(Failure)</c>, which has no errors.</exception>
    internal IReadOnlyList<Error> ErrorsForResult(string paramName) =>
        _errors is { Count: > 0 } errors
            ? errors
            : throw new ArgumentException("A default Failure carries no errors and cannot become a failed result.", paramName);

    /// <summary>Two failures are equal when their error sequences are equal, in order.</summary>
    /// <param name="other">The failure to compare with.</param>
    /// <returns>True when both carry equal errors in the same order.</returns>
    public bool Equals(Failure other) =>
        Errors.SequenceEqual(other.Errors);

    /// <inheritdoc />
    public override bool Equals(object? obj) =>
        obj is Failure other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hc = new HashCode();
        foreach (Error e in Errors)
        {
            hc.Add(e);
        }

        return hc.ToHashCode();
    }

    /// <summary>Equality operator — true when both carry equal errors in the same order.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>True when the two failures are equal.</returns>
    public static bool operator ==(Failure left, Failure right) =>
        left.Equals(right);

    /// <summary>Inequality operator — negation of <c>==</c>.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>True when the two failures differ.</returns>
    public static bool operator !=(Failure left, Failure right) =>
        !left.Equals(right);

    /// <summary>Returns a human-readable representation for logs and debugging.</summary>
    /// <returns><c>"Failure (…)"</c> listing every error, in the same format results use.</returns>
    public override string ToString() =>
        $"Failure ({string.Join("; ", Errors)})";
}
#endif
