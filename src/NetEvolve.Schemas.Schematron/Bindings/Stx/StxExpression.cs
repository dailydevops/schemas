namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>A parsed expression of the streamable STX subset; values are <see cref="string"/>, <see cref="double"/>, <see cref="bool"/>, or <see langword="null"/> for the empty sequence.</summary>
internal sealed class StxExpression
{
    private readonly Func<StxEvaluationContext, object?> _evaluate;

    internal StxExpression(Func<StxEvaluationContext, object?> evaluate) => _evaluate = evaluate;

    /// <summary>Evaluates the expression.</summary>
    /// <param name="context">The context.</param>
    /// <returns>The value.</returns>
    internal object? Evaluate(StxEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _evaluate(context);
    }

    /// <summary>Evaluates the expression to its effective boolean value, as a predicate or a test does.</summary>
    /// <param name="context">The context.</param>
    /// <returns>The effective boolean value.</returns>
    internal bool EvaluateBoolean(StxEvaluationContext context) => ToBoolean(Evaluate(context));

    internal static bool ToBoolean(object? value) =>
        value switch
        {
            bool b => b,
            double d => d != 0 && !double.IsNaN(d),
            string s => s.Length > 0,
            _ => false,
        };

    internal static string ToText(object? value) =>
        value switch
        {
            string s => s,
            bool b => b ? "true" : "false",
            double d => double.IsNaN(d) ? "NaN"
            : double.IsPositiveInfinity(d) ? "INF"
            : double.IsNegativeInfinity(d) ? "-INF"
            : d.ToString("R", CultureInfo.InvariantCulture),
            _ => string.Empty,
        };

    // ponytail: the empty sequence converts to NaN here (XPath 2.0 would yield the empty sequence); revisit with typed sequences.
    internal static double ToNumber(object? value) =>
        value switch
        {
            double d => d,
            bool b => b ? 1 : 0,
            string s => ParseNumber(s.AsSpan().Trim()),
            _ => double.NaN,
        };

    /// <summary>Parses a lexical double with the exact XSD converter; anything else is NaN.</summary>
    internal static double ParseNumber(ReadOnlySpan<char> lexical)
    {
        var parsed = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);
        return parsed.Success ? parsed.Value : double.NaN;
    }

    /// <summary>General comparison; an empty operand never compares.</summary>
    internal static bool Compare(string op, object? left, object? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        if ((left is bool || right is bool) && op is "=" or "!=")
        {
            return (ToBoolean(left) == ToBoolean(right)) == (op == "=");
        }

        int order;
        if (left is string a && right is string b)
        {
            order = Math.Sign(string.CompareOrdinal(a, b));
        }
        else
        {
            double x = ToNumber(left),
                y = ToNumber(right);
            if (double.IsNaN(x) || double.IsNaN(y))
            {
                return op == "!=";
            }

            order = x.CompareTo(y);
        }

        return op switch
        {
            "=" => order == 0,
            "!=" => order != 0,
            "<" => order < 0,
            "<=" => order <= 0,
            ">" => order > 0,
            _ => order >= 0,
        };
    }
}
