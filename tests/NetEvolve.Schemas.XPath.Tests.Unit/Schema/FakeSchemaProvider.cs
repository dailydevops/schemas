namespace NetEvolve.Schemas.XPath.Tests.Unit.Schema;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>A schema provider with a few simple types: percent (0 to 100), a smaller percent, a three-letter code, and a list type.</summary>
internal sealed class FakeSchemaProvider : IXPathSchemaProvider
{
    public const string Ns = "urn:example:types";
    public const string Xs = "http://www.w3.org/2001/XMLSchema";

    private readonly Dictionary<XPathQName, FakeType> _types = new()
    {
        [new XPathQName(Ns, "Percent")] = new("Percent", "integer", Xs, XPathSchemaTypeVariety.Atomic, (text, _) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v <= 100
        ),
        [new XPathQName(Ns, "SmallPercent")] = new(
            "SmallPercent",
            "Percent",
            Ns,
            XPathSchemaTypeVariety.Atomic,
            (text, _) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v <= 10
        ),
        [new XPathQName(Ns, "Day")] = new("Day", "date", Xs, XPathSchemaTypeVariety.Atomic, (_, _) => true),
        [new XPathQName(Ns, "Code")] = new(
            "Code",
            "string",
            Xs,
            XPathSchemaTypeVariety.Atomic,
            (text, _) => Regex.IsMatch(text, "^[A-Z]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1)),
            collapse: true
        ),
        [new XPathQName(Ns, "Codes")] = new(
            "Codes",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.List,
            (text, _) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(IsCode),
            collapse: true,
            itemType: new XPathQName(Ns, "Code")
        ),
        // A list of percent values with a facet on the whole list: at most three items.
        [new XPathQName(Ns, "Percents")] = new(
            "Percents",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.List,
            (text, _) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3,
            collapse: true,
            itemType: new XPathQName(Ns, "Percent")
        ),
        [new XPathQName(Ns, "Either")] = new(
            "Either",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.Union,
            (text, _) =>
                IsCode(text)
                || (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v <= 100),
            members: [new XPathQName(Ns, "Percent"), new XPathQName(Ns, "Code")]
        ),
        [new XPathQName(Ns, "IntFirst")] = new(
            "IntFirst",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.Union,
            (_, _) => true,
            members: [new XPathQName(Xs, "integer"), new XPathQName(Xs, "string")]
        ),
        [new XPathQName(Ns, "StrFirst")] = new(
            "StrFirst",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.Union,
            (_, _) => true,
            members: [new XPathQName(Xs, "string"), new XPathQName(Xs, "integer")]
        ),
        [new XPathQName(Ns, "Nested")] = new(
            "Nested",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.Union,
            (_, _) => true,
            members: [new XPathQName(Ns, "Either"), new XPathQName(Xs, "boolean")]
        ),
        [new XPathQName(Ns, "BadList")] = new(
            "BadList",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.List,
            (_, _) => true,
            itemType: new XPathQName(Ns, "Missing")
        ),
        [new XPathQName(Ns, "BadUnion")] = new(
            "BadUnion",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.Union,
            (_, _) => true,
            members: [new XPathQName(Ns, "Percent"), new XPathQName(Ns, "Missing")]
        ),
        [new XPathQName(Ns, "LoopUnion")] = new(
            "LoopUnion",
            "anySimpleType",
            Xs,
            XPathSchemaTypeVariety.Union,
            (_, _) => true,
            members: [new XPathQName(Ns, "LoopUnion")]
        ),
        [new XPathQName(Ns, "Loop")] = new("Loop", "Loop", Ns, XPathSchemaTypeVariety.Atomic, (_, _) => true),
    };

    // shape <- circle <- ring is a transitive substitution group; stone blocks substitution; label has an unrelated type.
    private readonly Dictionary<XPathQName, FakeElement> _elements = new()
    {
        [new XPathQName(Ns, "shape")] = new("shape", "Percent"),
        [new XPathQName(Ns, "circle")] = new("circle", "SmallPercent", head: "shape"),
        [new XPathQName(Ns, "ring")] = new("ring", "SmallPercent", head: "circle"),
        [new XPathQName(Ns, "stone")] = new("stone", "Percent", blocks: true),
        [new XPathQName(Ns, "pebble")] = new("pebble", "Percent", head: "stone"),
        [new XPathQName(Ns, "label")] = new("label", "Code"),
        [new XPathQName(Ns, "slot")] = new("slot", "Percent", nillable: true),
        [new XPathQName(Ns, "loopA")] = new("loopA", "Percent", head: "loopB"),
        [new XPathQName(Ns, "loopB")] = new("loopB", "Percent", head: "loopA"),
    };

    private static bool IsCode(string text) =>
        Regex.IsMatch(text, "^[A-Z]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1));

    public int Lookups { get; private set; }

    public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
    {
        var found = _elements.TryGetValue(name, out var element);
        declaration = element;
        return found;
    }

    public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
    {
        var found = name == new XPathQName(Ns, "level");
        declaration = found ? new FakeAttribute() : null;
        return found;
    }

    private sealed class FakeAttribute : IXPathAttributeDeclaration
    {
        public XPathQName Name { get; } = new(Ns, "level");

        public XPathQName TypeName { get; } = new(Ns, "Percent");
    }

    private sealed class FakeElement(
        string local,
        string type,
        string? head = null,
        bool blocks = false,
        bool nillable = false
    ) : IXPathElementDeclaration
    {
        public XPathQName Name { get; } = new(Ns, local);

        public XPathQName TypeName { get; } = new(Ns, type);

        public bool IsNillable => nillable;

        public XPathQName? SubstitutionGroupHead { get; } = head is null ? null : new XPathQName(Ns, head);

        public bool BlocksSubstitution => blocks;
    }

    public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
    {
        Lookups++;
        var found = _types.TryGetValue(name, out var fake);
        type = fake;
        return found;
    }

    private sealed class FakeType(
        string local,
        string baseLocal,
        string baseNamespace,
        XPathSchemaTypeVariety variety,
        Func<string, object?, bool> valid,
        bool collapse = false,
        XPathQName? itemType = null,
        XPathQName[]? members = null
    ) : IXPathSchemaType
    {
        public XPathQName Name { get; } = new(Ns, local);

        public XPathSchemaTypeVariety Variety => variety;

        public XPathQName BaseTypeName { get; } = new(baseNamespace, baseLocal);

        public XPathQName? ItemTypeName { get; } = itemType;

        public IReadOnlyList<XPathQName> MemberTypeNames { get; } = members ?? [];

        public bool TryValidate(string lexical, out string normalized)
        {
            normalized = collapse
                ? string.Join(' ', lexical.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                : lexical;
            return valid(normalized, null);
        }
    }
}
