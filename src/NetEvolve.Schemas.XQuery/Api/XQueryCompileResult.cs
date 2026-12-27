namespace NetEvolve.Schemas.XQuery.Api;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>The outcome of a compilation: the query, or the diagnostic.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct XQueryCompileResult : IEquatable<XQueryCompileResult>
{
    internal XQueryCompileResult(XQueryExpression? expression, XPathDiagnostic diagnostic)
    {
        Expression = expression;
        Diagnostic = diagnostic;
    }

    /// <summary>Gets a value indicating whether the compilation succeeded.</summary>
    public bool Success => Expression is not null;

    /// <summary>Gets the compiled query, <see langword="null"/> on failure.</summary>
    public XQueryExpression? Expression { get; }

    /// <summary>Gets the diagnostic, <see langword="default"/> on success.</summary>
    public XPathDiagnostic Diagnostic { get; }

    /// <inheritdoc />
    public bool Equals(XQueryCompileResult other) =>
        ReferenceEquals(Expression, other.Expression) && Diagnostic == other.Diagnostic;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XQueryCompileResult other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        unchecked((RuntimeHelpers.GetHashCode(Expression) * 31) + Diagnostic.GetHashCode());

    /// <summary>Determines whether two results are equal.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XQueryCompileResult left, XQueryCompileResult right) => left.Equals(right);

    /// <summary>Determines whether two results differ.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XQueryCompileResult left, XQueryCompileResult right) => !left.Equals(right);
}
