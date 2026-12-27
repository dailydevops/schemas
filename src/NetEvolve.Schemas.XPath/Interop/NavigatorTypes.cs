namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Xml;
using System.Xml.Schema;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Maps the types and typed values of the data model to the System.Xml schema objects and CLR values that <c>XPathNavigator</c> exposes (decision D2).</summary>
internal static class NavigatorTypes
{
    private static readonly NameTable Table = new();

    /// <summary>Gets the built-in schema type that stands for a data model type: the type itself, or the nearest built-in ancestor of a user-defined type.</summary>
    /// <param name="id">The annotation.</param>
    /// <returns>A built-in simple type, or <c>xs:anyType</c>; <see langword="null"/> for <c>xs:untyped</c> and a handle the table does not know.</returns>
    internal static XmlSchemaType? SchemaTypeOf(XdmTypeId id)
    {
        id = XdmUserTypes.BuiltInAncestor(id);
        for (var depth = 0; depth < 64 && id.Value > 0; depth++)
        {
            var name = XdmTypes.NameOf(id);
            if (name is null or "untyped")
            {
                return null;
            }

            if (name == "anyType")
            {
                return XmlSchemaType.GetBuiltInComplexType(XmlTypeCode.Item);
            }

            var type = XmlSchemaType.GetBuiltInSimpleType(new XmlQualifiedName(name, XdmTypes.SchemaNamespace))
                ?? (
                    name switch
                    {
                        "untypedAtomic" => XmlSchemaType.GetBuiltInSimpleType(XmlTypeCode.UntypedAtomic),
                        "anyAtomicType" => XmlSchemaType.GetBuiltInSimpleType(XmlTypeCode.AnyAtomicType),
                        "yearMonthDuration" => XmlSchemaType.GetBuiltInSimpleType(XmlTypeCode.YearMonthDuration),
                        "dayTimeDuration" => XmlSchemaType.GetBuiltInSimpleType(XmlTypeCode.DayTimeDuration),
                        _ => null,
                    }
                );
            if (type is not null)
            {
                return type;
            }

            // A type the base class library does not know (xs:dateTimeStamp): its nearest known ancestor.
            id = XdmTypes.ParentOf(id);
        }

        return null;
    }

    /// <summary>Tells whether the annotation does not name a specific type: <c>xs:anySimpleType</c> and <c>xs:anyType</c> annotate lists, unions, and invalid nodes alike.</summary>
    /// <param name="id">The annotation.</param>
    /// <returns><see langword="true"/> for those two types.</returns>
    internal static bool IsGeneric(XdmTypeId id) => XdmTypes.NameOf(id) is "anySimpleType" or "anyType";

    /// <summary>Converts a typed value to the CLR value of the base class library: the scalar of one item, an array of several, and an empty array for an empty list.</summary>
    /// <param name="values">The typed value.</param>
    /// <param name="annotation">The annotation of the node.</param>
    /// <param name="datatype">The datatype of the first item, which converts the value (<see cref="XmlSchemaDatatype.ChangeType(object, Type)"/>).</param>
    /// <returns>The value.</returns>
    internal static object ToValue(in XdmSequence values, XdmTypeId annotation, out XmlSchemaDatatype? datatype)
    {
        datatype = null;
        if (values.Count == 0)
        {
            return IsGeneric(annotation) ? Array.CreateInstance(typeof(object), 0) : string.Empty;
        }

        if (values.Count == 1)
        {
            return ToValue(values[0], out datatype);
        }

        var converted = new object[values.Count];
        var common = default(Type);
        for (var i = 0; i < converted.Length; i++)
        {
            converted[i] = ToValue(values[i], out var itemType);
            datatype ??= itemType;
            var clr = converted[i].GetType();
            common = i == 0 || common == clr ? clr : typeof(object);
        }

        var array = Array.CreateInstance(common!, converted.Length);
        Array.Copy(converted, array, converted.Length);
        return array;
    }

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
        SchemaTypeOf(annotation)?.Datatype?.ValueType ?? typeof(string);

    private static object ToValue(in XdmItem item, out XmlSchemaDatatype? datatype)
    {
        datatype = null;
        if (item.TryGetQName(out var qname) && qname is not null)
        {
            datatype = XmlSchemaType.GetBuiltInSimpleType(XmlTypeCode.QName)?.Datatype;
            return new XmlQualifiedName(qname.Name.LocalName, qname.Name.NamespaceName ?? string.Empty);
        }

        var lexical = Lexical(in item);
        datatype = SchemaTypeOf(item.TypeId)?.Datatype;
        if (datatype is null)
        {
            return lexical;
        }

        try
        {
            return datatype.ParseValue(lexical, Table, null) ?? lexical;
        }
        catch (Exception exception) when (exception is XmlSchemaException or FormatException or OverflowException)
        {
            // A lexical form that the base class library does not take, which a derived type of a later XSD version can have.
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
}
