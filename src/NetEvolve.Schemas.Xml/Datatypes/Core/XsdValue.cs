namespace NetEvolve.Schemas.Xml.Datatypes.Core;

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;
using NetEvolve.Schemas.Xml.Datatypes.Strings;

/// <summary>
/// A tagged value of any datatype shape: one struct with a <see cref="Kind"/> and a typed accessor per kind. <see langword="default"/>
/// holds nothing (<see cref="XsdValueKind.None"/>).
/// </summary>
/// <remarks>
/// <para>
/// Representation: a kind tag, one 64-bit word, one 32-bit word, and a <see cref="TextRange"/> are stored inline. Boolean, single,
/// double, integers that fit 64 bits, decimals whose mantissa fits 64 bits, and the view kinds (string, text, list, union) never
/// allocate. A date and time, a duration, a binary value, and an integer or decimal beyond 64 bits keep one reference payload,
/// so creating such a value holds on to the object that its parse already produced.
/// </para>
/// <para>
/// Equality is structural on the representation: same kind and same content. A view kind compares its ranges, not the text they
/// denote; use the datatype descriptor to compare in the value space.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XsdValue : IEquatable<XsdValue>
{
    private readonly object? _payload;
    private readonly long _bits;
    private readonly TextRange _range;
    private readonly int _aux;
    private readonly XsdValueKind _kind;

    private XsdValue(XsdValueKind kind, long bits = 0, int aux = 0, TextRange range = default, object? payload = null)
    {
        _kind = kind;
        _bits = bits;
        _aux = aux;
        _range = range;
        _payload = payload;
    }

    /// <summary>Gets the kind of value that is held.</summary>
    public XsdValueKind Kind => _kind;

    /// <summary>Creates a boolean value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(bool value) => new(XsdValueKind.Boolean, value ? 1 : 0);

    /// <summary>Creates a single-precision value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(float value) => new(XsdValueKind.Single, BitConverter.DoubleToInt64Bits(value));

    /// <summary>Creates a double-precision value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(double value) => new(XsdValueKind.Double, BitConverter.DoubleToInt64Bits(value));

    /// <summary>Creates an integer value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value, inline when it fits 64 bits.</returns>
    public static XsdValue From(XsdInteger value) =>
        value.Value >= long.MinValue && value.Value <= long.MaxValue
            ? new(XsdValueKind.Integer, (long)value.Value)
            : new(XsdValueKind.Integer, payload: value);

    /// <summary>Creates a decimal value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value, inline when its mantissa fits 64 bits.</returns>
    public static XsdValue From(XsdDecimal value)
    {
        var mantissa = value.Mantissa;
        return mantissa >= long.MinValue && mantissa <= long.MaxValue
            ? new(XsdValueKind.Decimal, (long)mantissa, value.Scale)
            : new(XsdValueKind.Decimal, payload: value);
    }

    /// <summary>Creates a date and time value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(XsdDateTime value) => new(XsdValueKind.DateTime, payload: value);

    /// <summary>Creates a duration value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(XsdDuration value) => new(XsdValueKind.Duration, payload: value);

    /// <summary>Creates a binary value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(XsdBinary value) => new(XsdValueKind.Binary, payload: value);

    /// <summary>Creates a string-like view value.</summary>
    /// <param name="value">The value; its range stays relative to the caller's span.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(XsdString value) => new(XsdValueKind.String, aux: (int)value.Mode, range: value.Range);

    /// <summary>Creates a lexical-only view value.</summary>
    /// <param name="value">The range in the caller's span.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(TextRange value) => new(XsdValueKind.Text, range: value);

    /// <summary>Creates a list value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(XsdList value) => new(XsdValueKind.List, aux: value.ItemCount, range: value.Range);

    /// <summary>Creates a union value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The tagged value.</returns>
    public static XsdValue From(XsdUnion value) => new(XsdValueKind.Union, aux: value.MemberIndex, range: value.Range);

    /// <summary>Gets the boolean value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Boolean"/>.</returns>
    public bool TryGetBoolean(out bool value)
    {
        value = _bits != 0;
        return _kind == XsdValueKind.Boolean;
    }

    /// <summary>Gets the single-precision value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Single"/>.</returns>
    public bool TryGetSingle(out float value)
    {
        value = _kind == XsdValueKind.Single ? (float)BitConverter.Int64BitsToDouble(_bits) : default;
        return _kind == XsdValueKind.Single;
    }

    /// <summary>Gets the double-precision value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Double"/>.</returns>
    public bool TryGetDouble(out double value)
    {
        value = _kind == XsdValueKind.Double ? BitConverter.Int64BitsToDouble(_bits) : default;
        return _kind == XsdValueKind.Double;
    }

    /// <summary>Gets the integer value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Integer"/>.</returns>
    public bool TryGetInteger(out XsdInteger value)
    {
        value =
            _kind != XsdValueKind.Integer ? default
            : _payload is XsdInteger big ? big
            : new XsdInteger(new BigInteger(_bits));
        return _kind == XsdValueKind.Integer;
    }

    /// <summary>Gets the decimal value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Decimal"/>.</returns>
    public bool TryGetDecimal(out XsdDecimal value)
    {
        value =
            _kind != XsdValueKind.Decimal ? default
            : _payload is XsdDecimal big ? big
            : new XsdDecimal(new BigInteger(_bits), _aux);
        return _kind == XsdValueKind.Decimal;
    }

    /// <summary>Gets the date and time value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.DateTime"/>.</returns>
    public bool TryGetDateTime(out XsdDateTime value)
    {
        value = _payload is XsdDateTime payload && _kind == XsdValueKind.DateTime ? payload : default;
        return _kind == XsdValueKind.DateTime;
    }

    /// <summary>Gets the duration value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Duration"/>.</returns>
    public bool TryGetDuration(out XsdDuration value)
    {
        value = _payload is XsdDuration payload && _kind == XsdValueKind.Duration ? payload : default;
        return _kind == XsdValueKind.Duration;
    }

    /// <summary>Gets the binary value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Binary"/>.</returns>
    public bool TryGetBinary(out XsdBinary value)
    {
        value = _payload is XsdBinary payload && _kind == XsdValueKind.Binary ? payload : default;
        return _kind == XsdValueKind.Binary;
    }

    /// <summary>Gets the string-like view value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.String"/>.</returns>
    public bool TryGetString(out XsdString value)
    {
        value = _kind == XsdValueKind.String ? new XsdString(_range, (WhitespaceMode)_aux) : default;
        return _kind == XsdValueKind.String;
    }

    /// <summary>Gets the lexical-only view value.</summary>
    /// <param name="value">The range, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Text"/>.</returns>
    public bool TryGetText(out TextRange value)
    {
        value = _kind == XsdValueKind.Text ? _range : default;
        return _kind == XsdValueKind.Text;
    }

    /// <summary>Gets the list value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.List"/>.</returns>
    public bool TryGetList(out XsdList value)
    {
        value = _kind == XsdValueKind.List ? new XsdList(_range, _aux) : default;
        return _kind == XsdValueKind.List;
    }

    /// <summary>Gets the union value.</summary>
    /// <param name="value">The value, <see langword="default"/> when the kind differs.</param>
    /// <returns><see langword="true"/> when <see cref="Kind"/> is <see cref="XsdValueKind.Union"/>.</returns>
    public bool TryGetUnion(out XsdUnion value)
    {
        value = _kind == XsdValueKind.Union ? new XsdUnion(_range, _aux) : default;
        return _kind == XsdValueKind.Union;
    }

    /// <inheritdoc />
    public bool Equals(XsdValue other) =>
        _kind == other._kind
        && _bits == other._bits
        && _aux == other._aux
        && _range == other._range
        && Equals(_payload, other._payload);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdValue other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = (int)_kind;
            hash = (hash * 397) ^ _bits.GetHashCode();
            hash = (hash * 397) ^ _aux;
            hash = (hash * 397) ^ _range.GetHashCode();
            return (hash * 397) ^ (_payload?.GetHashCode() ?? 0);
        }
    }

    /// <summary>Determines whether two values are equal.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdValue left, XsdValue right) => left.Equals(right);

    /// <summary>Determines whether two values differ.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XsdValue left, XsdValue right) => !left.Equals(right);

    /// <summary>Returns the same value with its view range moved by an offset; other kinds are returned unchanged.</summary>
    internal XsdValue Shift(int offset) =>
        offset == 0
        || _kind is not (XsdValueKind.String or XsdValueKind.Text or XsdValueKind.List or XsdValueKind.Union)
            ? this
            : new XsdValue(_kind, _bits, _aux, new TextRange(_range.Offset + offset, _range.Length), _payload);
}
