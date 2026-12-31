namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Xml;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Maps the typed values of the data model to the CLR values that <c>XPathNavigator.TypedValue</c> exposes. The mapping follows the CLR types of the
/// base class library for the built-in types and needs none of its schema objects: the package never references <c>System.Xml.Schema</c>.
/// </summary>
internal static class NavigatorTypes
{
    private enum Clr : byte
    {
        Text,
        Boolean,
        SByte,
        Byte,
        Int16,
        UInt16,
        Int32,
        UInt32,
        Int64,
        UInt64,
        Decimal,
        Single,
        Double,
        DateTime,
        TimeSpan,
        QName,
        Uri,
        Hex,
        Base64,
    }

    /// <summary>Tells whether the annotation does not name a specific type: <c>xs:anySimpleType</c> and <c>xs:anyType</c> annotate lists, unions, and invalid nodes alike.</summary>
    /// <param name="id">The annotation.</param>
    /// <returns><see langword="true"/> for those two types.</returns>
    internal static bool IsGeneric(XdmTypeId id) => XdmTypes.NameOf(id) is "anySimpleType" or "anyType";

    /// <summary>Converts a typed value to a CLR value: the scalar of one item, an array of several, and an empty array for an empty list.</summary>
    /// <param name="values">The typed value.</param>
    /// <param name="annotation">The annotation of the node.</param>
    /// <returns>The value; a lexical string for a value that its CLR type cannot hold.</returns>
    internal static object ToValue(in XdmSequence values, XdmTypeId annotation)
    {
        if (values.Count == 0)
        {
            return IsGeneric(annotation) ? Array.CreateInstance(typeof(object), 0) : string.Empty;
        }

        if (values.Count == 1)
        {
            return ToValue(values[0]);
        }

        var converted = new object[values.Count];
        var common = default(Type);
        for (var i = 0; i < converted.Length; i++)
        {
            converted[i] = ToValue(values[i]);
            var clr = converted[i].GetType();
            common = i == 0 || common == clr ? clr : typeof(object);
        }

        var array = Array.CreateInstance(common!, converted.Length);
        Array.Copy(converted, array, converted.Length);
        return array;
    }

    /// <summary>Gets the lexical form of the first item of a typed value, the text that a conversion to a string reports.</summary>
    /// <param name="values">The typed value.</param>
    /// <returns>The lexical form; empty without an item.</returns>
    internal static string Lexical(in XdmSequence values) => values.Count == 0 ? string.Empty : Lexical(values[0]);

    /// <summary>Tells whether a CLR type is one of the numeric types that a typed value takes.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> for the integral types, <see cref="float"/>, <see cref="double"/>, and <see cref="decimal"/>.</returns>
    internal static bool IsNumeric(Type type) =>
        Type.GetTypeCode(type)
            is TypeCode.SByte
                or TypeCode.Byte
                or TypeCode.Int16
                or TypeCode.UInt16
                or TypeCode.Int32
                or TypeCode.UInt32
                or TypeCode.Int64
                or TypeCode.UInt64
                or TypeCode.Single
                or TypeCode.Double
                or TypeCode.Decimal;

    /// <summary>Gets the CLR type of the value of a type, for a nilled element.</summary>
    /// <param name="annotation">The annotation.</param>
    /// <returns>The type.</returns>
    internal static Type ValueTypeOf(XdmTypeId annotation) =>
        ClrOf(annotation) switch
        {
            Clr.Boolean => typeof(bool),
            Clr.SByte => typeof(sbyte),
            Clr.Byte => typeof(byte),
            Clr.Int16 => typeof(short),
            Clr.UInt16 => typeof(ushort),
            Clr.Int32 => typeof(int),
            Clr.UInt32 => typeof(uint),
            Clr.Int64 => typeof(long),
            Clr.UInt64 => typeof(ulong),
            Clr.Decimal => typeof(decimal),
            Clr.Single => typeof(float),
            Clr.Double => typeof(double),
            Clr.DateTime => typeof(DateTime),
            Clr.TimeSpan => typeof(TimeSpan),
            Clr.QName => typeof(XmlQualifiedName),
            Clr.Uri => typeof(Uri),
            Clr.Hex or Clr.Base64 => typeof(byte[]),
            _ => typeof(string),
        };

    // The built-in type that stands for an annotation: the type itself, or the nearest built-in ancestor of a user-defined type or of a
    // type with no counterpart in the base class library (xs:dateTimeStamp is a xs:dateTime).
    private static Clr ClrOf(XdmTypeId id)
    {
        id = XdmUserTypes.BuiltInAncestor(id);
        for (var depth = 0; depth < 64 && id.Value > 0; depth++)
        {
            switch (XdmTypes.NameOf(id))
            {
                case null:
                    return Clr.Text;
                case "boolean":
                    return Clr.Boolean;
                case "byte":
                    return Clr.SByte;
                case "unsignedByte":
                    return Clr.Byte;
                case "short":
                    return Clr.Int16;
                case "unsignedShort":
                    return Clr.UInt16;
                case "int":
                    return Clr.Int32;
                case "unsignedInt":
                    return Clr.UInt32;
                case "long":
                    return Clr.Int64;
                case "unsignedLong":
                    return Clr.UInt64;
                case "decimal"
                or "integer"
                or "nonPositiveInteger"
                or "negativeInteger"
                or "nonNegativeInteger"
                or "positiveInteger":
                    return Clr.Decimal;
                case "float":
                    return Clr.Single;
                case "double":
                    return Clr.Double;
                case "dateTime" or "date" or "time" or "gYear" or "gYearMonth" or "gMonth" or "gMonthDay" or "gDay":
                    return Clr.DateTime;
                case "duration" or "yearMonthDuration" or "dayTimeDuration":
                    return Clr.TimeSpan;
                case "QName" or "NOTATION":
                    return Clr.QName;
                case "anyURI":
                    return Clr.Uri;
                case "hexBinary":
                    return Clr.Hex;
                case "base64Binary":
                    return Clr.Base64;
                case "string" or "untypedAtomic" or "anySimpleType" or "anyAtomicType" or "anyType" or "untyped":
                    return Clr.Text;
            }

            id = XdmTypes.ParentOf(id);
        }

        return Clr.Text;
    }

    private static object ToValue(in XdmItem item)
    {
        if (item.TryGetQName(out var qname) && qname is not null)
        {
            return new XmlQualifiedName(qname.Name.LocalName, qname.Name.NamespaceName ?? string.Empty);
        }

        var lexical = Lexical(in item);
        try
        {
            return ClrOf(item.TypeId) switch
            {
                Clr.Boolean => XmlConvert.ToBoolean(lexical),
                Clr.SByte => XmlConvert.ToSByte(lexical),
                Clr.Byte => XmlConvert.ToByte(lexical),
                Clr.Int16 => XmlConvert.ToInt16(lexical),
                Clr.UInt16 => XmlConvert.ToUInt16(lexical),
                Clr.Int32 => XmlConvert.ToInt32(lexical),
                Clr.UInt32 => XmlConvert.ToUInt32(lexical),
                Clr.Int64 => XmlConvert.ToInt64(lexical),
                Clr.UInt64 => XmlConvert.ToUInt64(lexical),
                Clr.Decimal => XmlConvert.ToDecimal(lexical),
                Clr.Single => XmlConvert.ToSingle(lexical),
                Clr.Double => XmlConvert.ToDouble(lexical),
                Clr.DateTime => XmlConvert.ToDateTime(lexical, XmlDateTimeSerializationMode.RoundtripKind),
                Clr.TimeSpan => XmlConvert.ToTimeSpan(lexical),
                Clr.Uri => new Uri(lexical, UriKind.RelativeOrAbsolute),
                Clr.Hex => DecodeHex(lexical),
                Clr.Base64 => Convert.FromBase64String(lexical),
                _ => lexical,
            };
        }
        catch (Exception exception)
            when (exception is FormatException or OverflowException or ArgumentException or UriFormatException)
        {
            // A value its CLR type cannot hold (an xs:integer beyond decimal, 24:00:00, a year above 9999, a lexical form of a later XSD version): the lexical form stands for it.
            return lexical;
        }
    }

    private static string Lexical(in XdmItem item)
    {
        if (item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text) || item.TryGetAnyUri(out text))
        {
            return text!;
        }

        return
            CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var result) == CastStatus.Ok
            && result.TryGetString(out text)
            ? text!
            : string.Empty;
    }

    private static byte[] DecodeHex(string text)
    {
        if (text.Length % 2 != 0)
        {
            throw new FormatException("A hexBinary value has an even number of digits.");
        }

        var bytes = new byte[text.Length / 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(text.Substring(2 * i, 2), 16);
        }

        return bytes;
    }
}
