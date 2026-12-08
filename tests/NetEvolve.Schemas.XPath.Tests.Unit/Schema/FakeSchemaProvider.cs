namespace NetEvolve.Schemas.XPath.Tests.Unit.Schema;

using System;
using System.Collections.Generic;
using System.Globalization;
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
        [new XPathQName(Ns, "Code")] = new(
            "Code",
            "string",
            Xs,
            XPathSchemaTypeVariety.Atomic,
            (text, _) => Regex.IsMatch(text, "^[A-Z]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1)),
            collapse: true
        ),
        [new XPathQName(Ns, "Codes")] = new("Codes", "string", Xs, XPathSchemaTypeVariety.List, (_, _) => true),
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
        bool collapse = false
    ) : IXPathSchemaType
    {
        public XPathQName Name { get; } = new(Ns, local);

        public XPathSchemaTypeVariety Variety => variety;

        public XPathQName BaseTypeName { get; } = new(baseNamespace, baseLocal);

        public bool TryValidate(string lexical, out string normalized)
        {
            normalized = collapse
                ? string.Join(' ', lexical.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                : lexical;
            return valid(normalized, null);
        }
    }
}
