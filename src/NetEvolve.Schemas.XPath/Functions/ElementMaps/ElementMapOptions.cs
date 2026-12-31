namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The options of <c>fn:element-to-map</c> (Functions and Operators 4.0), read from the option map. Every error of the plan is
/// XPTY0004; an entry whose key is no plan key is ignored.
/// </summary>
internal sealed class ElementMapOptions
{
    private readonly Dictionary<string, ElementPlan> _elements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ScalarType?> _attributes = new(StringComparer.Ordinal);

    internal string AttributeMarker { get; private set; } = "@";

    internal string ContentKey { get; private set; } = "#content";

    internal NameFormat NameFormat { get; private set; }

    internal bool EscapeNames { get; private set; }

    internal bool Liberal { get; private set; }

    /// <summary>Gets the fallback entry, the one with the key <c>*</c>.</summary>
    internal ElementPlan? Fallback { get; private set; }

    internal bool TryGetElement(string name, out ElementPlan plan) => _elements.TryGetValue(name, out plan!);

    internal bool HasAttribute(string name) => _attributes.ContainsKey(name);

    internal ScalarType? AttributeType(string name) => _attributes.TryGetValue(name, out var type) ? type : null;

    /// <summary>Reads the option map; the empty sequence gives the defaults.</summary>
    /// <exception cref="XPathException">An option or the plan is invalid (XPTY0004).</exception>
    internal static ElementMapOptions Read(in XdmSequence argument)
    {
        var options = new ElementMapOptions();
        if (argument.IsEmpty)
        {
            return options;
        }

        foreach (var entry in Map(in argument).Entries())
        {
            switch (TextOf(entry.Key))
            {
                case "attribute-marker":
                    options.AttributeMarker = Text(entry.Value);
                    break;
                case "content-key":
                    options.ContentKey = Text(entry.Value);
                    break;
                case "name-format":
                    options.NameFormat = Text(entry.Value) switch
                    {
                        "default" => NameFormat.Default,
                        "lexical" => NameFormat.Lexical,
                        "local" => NameFormat.Local,
                        "eqname" => NameFormat.EQName,
                        _ => throw Invalid(),
                    };
                    break;
                case "escape-names":
                    options.EscapeNames = Flag(entry.Value);
                    break;
                case "liberal":
                    options.Liberal = Flag(entry.Value);
                    break;
                case "plan":
                    options.ReadPlan(Map(entry.Value));
                    break;
                default:
                    // The option parameter conventions: only an xs:QName in a namespace may be unknown.
                    if (!entry.Key.TryGetQName(out var name) || string.IsNullOrEmpty(name!.Name.NamespaceName))
                    {
                        throw Invalid();
                    }

                    break;
            }
        }

        return options;
    }

    private void ReadPlan(XdmMap plan)
    {
        foreach (var entry in plan.Entries())
        {
            var key = TextOf(entry.Key);
            if (key is null)
            {
                continue;
            }

            if (key == "*")
            {
                Fallback = ReadElement(Map(entry.Value));
            }
            else if (key.Length > 1 && key[0] == '@' && IsName(key.Substring(1)))
            {
                _attributes[key.Substring(1)] = ReadAttribute(Map(entry.Value));
            }
            else if (IsName(key))
            {
                _elements[key] = ReadElement(Map(entry.Value));
            }
        }
    }

    private static ElementPlan ReadElement(XdmMap record)
    {
        ElementLayout? layout = null;
        string? child = null;
        ScalarType? type = null;
        foreach (var field in record.Entries())
        {
            var value = field.Value;
            switch (TextOf(field.Key))
            {
                case "layout":
                    layout = Text(value) switch
                    {
                        "empty" => ElementLayout.Empty,
                        "empty-plus" => ElementLayout.EmptyPlus,
                        "simple" => ElementLayout.Simple,
                        "simple-plus" => ElementLayout.SimplePlus,
                        "list" => ElementLayout.List,
                        "list-plus" => ElementLayout.ListPlus,
                        "record" => ElementLayout.Record,
                        "sequence" => ElementLayout.Sequence,
                        "mixed" => ElementLayout.Mixed,
                        "xml" => ElementLayout.Xml,
                        "error" => ElementLayout.Error,
                        "deep-skip" => ElementLayout.DeepSkip,
                        _ => throw Invalid(),
                    };
                    break;
                case "child":
                    child = value.IsEmpty ? null : Text(value);
                    break;
                case "type":
                    type = value.IsEmpty ? null : Scalar(Text(value));
                    break;
                default:
                    throw Invalid();
            }
        }

        var list = layout is ElementLayout.List or ElementLayout.ListPlus;
        var simple = layout is ElementLayout.Simple or ElementLayout.SimplePlus;
        return
            layout is { } selected
            && list == (child is not null)
            && (child is null || IsName(child))
            && (type is null || (simple && type != ScalarType.Skip))
            ? new ElementPlan(selected, child, type)
            : throw Invalid();
    }

    private static ScalarType? ReadAttribute(XdmMap record)
    {
        ScalarType? type = null;
        foreach (var field in record.Entries())
        {
            type =
                TextOf(field.Key) != "type" ? throw Invalid()
                : field.Value.IsEmpty ? null
                : Scalar(Text(field.Value));
        }

        return type;
    }

    private static ScalarType Scalar(string name) =>
        name switch
        {
            "integer" => ScalarType.Integer,
            "decimal" => ScalarType.Decimal,
            "double" => ScalarType.Double,
            "boolean" => ScalarType.Boolean,
            "string" => ScalarType.String,
            "skip" => ScalarType.Skip,
            _ => throw Invalid(),
        };

    // local-name or Q{uri}local-name.
    private static bool IsName(string name)
    {
        if (name.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = name.AsSpan().IndexOf('}');
            if (close <= 2)
            {
                return false;
            }

            name = name.Substring(close + 1);
        }

        return XsdQName.Scan(name.AsSpan(), out var colon, out _) == DatatypeError.None && colon < 0;
    }

    private static XdmMap Map(in XdmSequence value) => XdmMap.TryRead(in value, out var map) ? map! : throw Invalid();

    private static string Text(in XdmSequence value) =>
        value.Count == 1 && TextOf(value[0]) is { } text ? text : throw Invalid();

    private static bool Flag(in XdmSequence value) =>
        value.Count == 1 && value[0].TryGetBoolean(out var flag) ? flag : throw Invalid();

    // The string of an xs:string, xs:untypedAtomic, or xs:anyURI item; null for any other item.
    private static string? TextOf(in XdmItem item) =>
        item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text) || item.TryGetAnyUri(out text)
            ? text
            : null;

    private static XPathException Invalid() => XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
