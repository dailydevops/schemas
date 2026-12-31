namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using NetEvolve.Schemas.XPath.Casting.Core;

/// <summary>Infers the type of a set of strings (Functions and Operators 4.0, "Inferring a data type").</summary>
internal struct TypeInference
{
    private bool _notDouble;
    private bool _notInteger;
    private bool _notDecimal;
    private bool _notBoolean;
    private bool _leadingZero;

    internal readonly ScalarType Result =>
        !_notDouble
            ? !_notInteger
                ? _leadingZero
                    ? ScalarType.String
                    : ScalarType.Integer
                : !_notDecimal
                    ? ScalarType.Decimal
                    : ScalarType.Double
            : !_notBoolean
                ? ScalarType.Boolean
                : ScalarType.String;

    internal void Add(string value)
    {
        var text = ElementNames.Trim(value);
        _notBoolean |= text is not ("0" or "1" or "true" or "false");
        if (
            PrimitiveConversions.ToDouble(text.AsSpan(), out var number) != CastStatus.Ok
            || double.IsNaN(number)
            || double.IsInfinity(number)
        )
        {
            _notDouble = true;
            return;
        }

        // A valid double without an exponent is a decimal, and without a point either an integer.
        _notDecimal |= text.AsSpan().IndexOfAny('e', 'E') >= 0;
        _notInteger |= text.AsSpan().IndexOfAny('e', 'E') >= 0 || text.AsSpan().IndexOf('.') >= 0;
        _leadingZero |= text.Length > 1 && text[0] == '0' && char.IsDigit(text[1]);
    }
}
