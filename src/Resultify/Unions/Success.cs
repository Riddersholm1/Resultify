#if NET11_0_OR_GREATER
namespace Resultify;

/// <summary>
/// The success case of the non-generic <see cref="Result"/> when it is matched as a C# 15 union type.
/// It carries nothing: a successful <see cref="Result"/> has no value, only the fact that it succeeded.
/// </summary>
/// <remarks>
/// <code>
/// IResult response = DeleteCustomer(id) switch
/// {
///     Success           => TypedResults.NoContent(),
///     Failure failure   => TypedResults.BadRequest(failure.Errors),
/// };
/// </code>
/// <para>
/// <see cref="Result{TValue}"/> has no use for this type: its success case is the value itself.
/// All instances are equal, and a <see cref="Success"/> converts implicitly to a successful
/// <see cref="Result"/>.
/// </para>
/// </remarks>
public readonly struct Success : IEquatable<Success>
{
    /// <summary>All successes are equal.</summary>
    /// <param name="other">The success to compare with.</param>
    /// <returns>Always true.</returns>
    public bool Equals(Success other) =>
        true;

    /// <inheritdoc />
    public override bool Equals(object? obj) =>
        obj is Success;

    /// <inheritdoc />
    public override int GetHashCode() =>
        0;

    /// <summary>Equality operator — all successes are equal.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>Always true.</returns>
    public static bool operator ==(Success left, Success right) =>
        left.Equals(right);

    /// <summary>Inequality operator — all successes are equal.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>Always false.</returns>
    public static bool operator !=(Success left, Success right) =>
        !left.Equals(right);

    /// <summary>Returns <c>"Success"</c>.</summary>
    /// <returns><c>"Success"</c>.</returns>
    public override string ToString() =>
        "Success";
}
#endif
