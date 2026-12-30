namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Schema;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Interop;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using XmlNode = NetEvolve.Schemas.Xml.Contracts.XmlNode;

/// <summary>Type annotations and typed values through the navigator (#2702, slice 2), pinned against the validated <see cref="XmlDocument"/> navigator of the base class library.</summary>
public class XPathTreeNavigatorTypedTests
{
    // A synthetic schema: every kind of typed value the navigator maps.
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns:t="urn:t" elementFormDefault="qualified">
          <xs:simpleType name="ints"><xs:list itemType="xs:int"/></xs:simpleType>
          <xs:simpleType name="u"><xs:union memberTypes="xs:int xs:date"/></xs:simpleType>
          <xs:element name="r"><xs:complexType><xs:sequence>
            <xs:element name="i" type="xs:int"/>
            <xs:element name="n" type="xs:integer"/>
            <xs:element name="d" type="xs:decimal"/>
            <xs:element name="dt" type="xs:date"/>
            <xs:element name="q" type="xs:QName"/>
            <xs:element name="l" type="t:ints"/>
            <xs:element name="l1" type="t:ints"/>
            <xs:element name="l0" type="t:ints"/>
            <xs:element name="nil" type="xs:int" nillable="true"/>
            <xs:element name="def" type="xs:int" default="7"/>
            <xs:element name="b" type="xs:boolean"/>
            <xs:element name="str" type="xs:string"/>
          </xs:sequence><xs:attribute name="a" type="xs:long"/></xs:complexType></xs:element>
        </xs:schema>
        """;

    private const string Instance =
        "<t:r xmlns:t=\"urn:t\" xmlns:x=\"urn:x\" a=\"5\"><t:i>1</t:i><t:n>2</t:n><t:d>3.50</t:d><t:dt>2020-01-02</t:dt>"
        + "<t:q>x:foo</t:q><t:l>1 2 3</t:l><t:l1>4</t:l1><t:l0/>"
        + "<t:nil xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\"/><t:def/><t:b>true</t:b><t:str>hi</t:str></t:r>";

    private static readonly int[] ListOneTwoThree = [1, 2, 3];

    private static readonly string[] AtomicNames = ["i", "n", "d", "dt", "b", "str", "@a"];

    private static XPathNavigator Validated()
    {
        var document = new XmlDocument { XmlResolver = null! };
        document.LoadXml(Instance);
        using var text = new StringReader(Schema);
        using var reader = XmlReader.Create(
            text,
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }
        );
        document.Schemas.Add(XmlSchema.Read(reader, null)!);
        document.Validate((_, e) => throw e.Exception);
        return document.CreateNavigator()!;
    }

    private static XPathNavigator Element(XPathNavigator root, string name)
    {
        var cursor = root.Clone();
        cursor.MoveToRoot();
        cursor.MoveToFirstChild();
        if (name.Length == 0)
        {
            return cursor;
        }

        if (name[0] == '@')
        {
            cursor.MoveToAttribute(name.Substring(1), string.Empty);
            return cursor;
        }

        cursor.MoveToChild(name, "urn:t");
        return cursor;
    }

    // The fake typed document: annotations by the local name of the element (or attribute).
    private sealed class Entry(XdmTypeId type, XdmSequence values, bool nilled = false, bool hasTypedValue = true)
    {
        internal XdmTypeId Type { get; } = type;

        internal XdmSequence Values { get; } = values;

        internal bool Nilled { get; } = nilled;

        internal bool HasTypedValue { get; } = hasTypedValue;
    }

    private sealed class FakeTypedDocument(Dictionary<string, Entry> entries) : IXPathTypedDocument
    {
        private bool TryEntry(in XPathNode node, out Entry entry)
        {
            entry = null!;
            return node.Kind is XdmNodeKind.Element or XdmNodeKind.Attribute
                && entries.TryGetValue(node.Node.Tree!.Names.GetString(node.Node.Name.Local), out entry!);
        }

        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            if (TryEntry(in node, out var entry))
            {
                type = entry.Type;
                return true;
            }

            type = node.TypeAnnotation;
            return false;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            if (TryEntry(in node, out var entry))
            {
                typedValue = entry.Values;
                return true;
            }

            typedValue = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => !TryEntry(in node, out var entry) || entry.HasTypedValue;

        public bool IsNilled(in XPathNode node) => TryEntry(in node, out var entry) && entry.Nilled;
    }

    private sealed class Prefixes : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            namespaceName = prefix.SequenceEqual("x") ? "urn:x" : null;
            return namespaceName is not null;
        }
    }

    private static XdmItem Item(string lexical, XdmTypeId type)
    {
        var status = CastingCatalog.Default.Table.TryCast(
            XdmItem.FromString(lexical),
            type,
            new Prefixes(),
            out var item
        );
        return status == CastStatus.Ok ? item : throw new InvalidOperationException(lexical);
    }

    private static XdmTypeId Type(string name) => XdmTypes.Get(name);

    private static Entry One(string lexical, string type) =>
        new(Type(type), XdmSequence.Create(Item(lexical, Type(type))));

    private static XPathNavigator Typed(Dictionary<string, Entry> entries, string xml = Instance) =>
        XmlDocumentLoader
            .Load(xml.AsSpan(), null, null)
            .CreateNavigator(XPathNavigatorOptions.Default.WithTypedDocument(new FakeTypedDocument(entries)));

    private static Dictionary<string, Entry> Annotated() =>
        new()
        {
            ["i"] = One("1", "int"),
            ["n"] = One("2", "integer"),
            ["d"] = One("3.50", "decimal"),
            ["dt"] = One("2020-01-02", "date"),
            ["b"] = One("true", "boolean"),
            ["str"] = One("hi", "string"),
            ["a"] = One("5", "long"),
            ["def"] = One("7", "int"),
            ["nil"] = new Entry(Type("int"), XdmSequence.Empty, nilled: true),
            ["l"] = new Entry(
                Type("anySimpleType"),
                XdmSequence.Create([Item("1", Type("int")), Item("2", Type("int")), Item("3", Type("int"))])
            ),
            ["l1"] = new Entry(Type("anySimpleType"), XdmSequence.Create(Item("4", Type("int")))),
            ["l0"] = new Entry(Type("anySimpleType"), XdmSequence.Empty),
            ["r"] = new Entry(Type("anyType"), XdmSequence.Empty, hasTypedValue: false),
        };

    // ----- The base class library, pinned (the reference of the rules below) -----

    [Test]
    public async Task Bcl_TypedValues_ArePinned()
    {
        var bcl = Validated();

        await Assert.That(Element(bcl, "i").TypedValue).IsEqualTo(1);
        await Assert.That(Element(bcl, "i").ValueType).IsEqualTo(typeof(int));

        // xs:integer is a decimal in the CLR mapping of the base class library, not a long.
        await Assert.That(Element(bcl, "n").ValueType).IsEqualTo(typeof(decimal));
        await Assert.That(Element(bcl, "d").TypedValue).IsEqualTo(3.50m);
        await Assert.That(Element(bcl, "dt").ValueType).IsEqualTo(typeof(DateTime));
        await Assert.That(Element(bcl, "q").TypedValue).IsEqualTo(new XmlQualifiedName("foo", "urn:x"));
        await Assert.That((bool)Element(bcl, "b").TypedValue).IsTrue();
        await Assert.That(Element(bcl, "@a").TypedValue).IsEqualTo(5L);

        // A list is an array, whatever its length.
        await Assert.That(Element(bcl, "l").ValueType).IsEqualTo(typeof(int[]));
        await Assert.That(((int[])Element(bcl, "l1").TypedValue).Length).IsEqualTo(1);
        await Assert.That(((int[])Element(bcl, "l0").TypedValue).Length).IsEqualTo(0);

        // Validation writes the default into the DOM, so the string value of the base class library is the default too. The library tree is immutable:
        // it keeps the empty element, and the typed value carries the default.
        await Assert.That(Element(bcl, "def").Value).IsEqualTo("7");
        await Assert.That(Element(bcl, "def").TypedValue).IsEqualTo(7);

        // Element-only content has the string value as its typed value; a nilled element has no typed value (the base class library fails with a conversion exception, which varies).
        await Assert.That(Element(bcl, string.Empty).TypedValue).IsEqualTo(Element(bcl, string.Empty).Value);
        var threw = false;
        try
        {
            _ = Element(bcl, "nil").TypedValue;
        }
        catch (Exception exception) when (exception is FormatException or XmlSchemaException)
        {
            threw = true;
        }

        await Assert.That(threw).IsTrue();
        await Assert.That(Element(bcl, "nil").SchemaInfo!.IsNil).IsTrue();
    }

    // ----- The options -----

    [Test]
    public async Task Options_Default_HasNoTypedDocument()
    {
        await Assert.That(XPathNavigatorOptions.Default.TypedDocument).IsNull();
        await Assert.That(XPathNavigatorOptions.Default).IsSameReferenceAs(XPathNavigatorOptions.Default);
    }

    [Test]
    public async Task Options_WithTypedDocument_ReturnsACopy_AndTheSameInstanceWhenUnchanged()
    {
        var typed = new FakeTypedDocument([]);
        var options = XPathNavigatorOptions.Default.WithTypedDocument(typed);

        await Assert.That(options).IsNotSameReferenceAs(XPathNavigatorOptions.Default);
        await Assert.That(options.TypedDocument).IsSameReferenceAs(typed);
        await Assert.That(options.WithTypedDocument(typed)).IsSameReferenceAs(options);
        await Assert.That(options.WithTypedDocument(null)).IsNotSameReferenceAs(options);
        await Assert.That(options.WithTypedDocument(null).TypedDocument).IsNull();
        await Assert
            .That(XPathNavigatorOptions.Default.WithTypedDocument(null))
            .IsSameReferenceAs(XPathNavigatorOptions.Default);
    }

    [Test]
    public async Task CreateNavigator_WithoutOptions_IsUntyped()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, null);
        var navigator = tree.CreateNavigator();
        var element = Element(navigator, "i");

        await Assert.That(element.SchemaInfo).IsNull();
        await Assert.That(element.TypedValue).IsEqualTo("1");
        await Assert.That(element.ValueType).IsEqualTo(typeof(string));
        await Assert.That(element.ValueAsInt).IsEqualTo(1);
        await Assert.That(((XPathTreeNavigator)element).TypeAnnotation).IsEqualTo(XdmTypeId.Untyped);
    }

    [Test]
    public async Task CreateNavigator_FromANode_TakesTheOptions()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, null);
        var options = XPathNavigatorOptions.Default.WithTypedDocument(new FakeTypedDocument(Annotated()));
        var node = new XPathNode(tree.Document);
        var element = Element(node.CreateNavigator(options), "i");

        await Assert.That(element.TypedValue).IsEqualTo(1);
    }

    // ----- Our navigator, with a typed document -----

    [Test]
    public async Task TypedValue_OfTheAtomicTypes_EqualsTheBaseClassLibrary()
    {
        var bcl = Validated();
        var ours = Typed(Annotated());

        foreach (var name in AtomicNames)
        {
            await Assert.That(Element(ours, name).TypedValue).IsEqualTo(Element(bcl, name).TypedValue);
            await Assert.That(Element(ours, name).ValueType).IsEqualTo(Element(bcl, name).ValueType);
        }
    }

    [Test]
    public async Task TypedValue_OfAQName_IsAnXmlQualifiedName()
    {
        var entries = Annotated();
        entries["q"] = One("x:foo", "QName");

        var element = Element(Typed(entries), "q");

        await Assert.That(element.TypedValue).IsEqualTo(new XmlQualifiedName("foo", "urn:x"));
        await Assert.That(element.ValueType).IsEqualTo(typeof(XmlQualifiedName));
    }

    [Test]
    public async Task TypedValue_OfAList_IsAnArray_AndOfASingleItemTheScalar()
    {
        var ours = Typed(Annotated());

        await Assert.That(Element(ours, "l").TypedValue).IsEquivalentTo(ListOneTwoThree);
        await Assert.That(Element(ours, "l").ValueType).IsEqualTo(typeof(int[]));

        // Limitation: a list of one item cannot be told from an atomic value, so it is the scalar (the base class library gives an array).
        await Assert.That(Element(ours, "l1").TypedValue).IsEqualTo(4);
        await Assert.That(Element(ours, "l1").ValueType).IsEqualTo(typeof(int));

        // An empty list is an empty array.
        await Assert.That(((Array)Element(ours, "l0").TypedValue).Length).IsEqualTo(0);
    }

    [Test]
    public async Task TypedValue_OfAUnion_IsTheValueOfTheAcceptingMember()
    {
        var entries = Annotated();
        entries["i"] = new Entry(Type("anySimpleType"), XdmSequence.Create(Item("2020-01-02", Type("date"))));

        var element = Element(Typed(entries), "i");

        await Assert.That(element.TypedValue).IsEqualTo(new DateTime(2020, 1, 2));
        await Assert.That(element.ValueType).IsEqualTo(typeof(DateTime));
    }

    [Test]
    public async Task TypedValue_OfADefaultedEmptyElement_IsTheDefault_NotTheStringValue()
    {
        var element = Element(Typed(Annotated()), "def");

        await Assert.That(element.Value).IsEmpty();
        await Assert.That(element.TypedValue).IsEqualTo(7);
        await Assert.That(element.ValueAsInt).IsEqualTo(7);
        await Assert.That(element.ValueAsLong).IsEqualTo(7L);
        await Assert.That(element.ValueAsDouble).IsEqualTo(7d);
    }

    [Test]
    public async Task TypedValue_OfANilledElement_Throws_InvalidOperation_AndIsNilledIsTrue()
    {
        var element = Element(Typed(Annotated()), "nil");

        await Assert.That(() => element.TypedValue).Throws<InvalidOperationException>();
        await Assert.That(() => element.ValueAsInt).Throws<InvalidOperationException>();
        await Assert.That(element.ValueType).IsEqualTo(typeof(int));
        await Assert.That(((XPathTreeNavigator)element).IsNilled).IsTrue();
        await Assert.That(((XPathTreeNavigator)Element(Typed(Annotated()), "i")).IsNilled).IsFalse();
    }

    [Test]
    public async Task TypedValue_OfElementOnlyContent_IsTheStringValue()
    {
        var root = Element(Typed(Annotated()), string.Empty);

        await Assert.That(root.TypedValue).IsEqualTo(root.Value);
        await Assert.That(root.ValueType).IsEqualTo(typeof(string));
        await Assert.That(((XPathTreeNavigator)root).TypeAnnotation).IsEqualTo(Type("anyType"));
    }

    [Test]
    public async Task ValueAs_ConvertsTheTypedValue()
    {
        var element = Element(Typed(Annotated()), "i");

        await Assert.That(element.ValueAs(typeof(long))).IsEqualTo(1L);
        await Assert.That(element.ValueAs(typeof(string))).IsEqualTo("1");
        await Assert.That(element.ValueAs(typeof(int))).IsEqualTo(1);
        await Assert.That(Element(Typed(Annotated()), "b").ValueAsBoolean).IsTrue();
        await Assert.That(Element(Typed(Annotated()), "dt").ValueAsDateTime).IsEqualTo(new DateTime(2020, 1, 2));
        await Assert.That(() => element.ValueAs(typeof(DateTime))).Throws<InvalidCastException>();
    }

    [Test]
    public async Task SchemaInfo_OfATypedNavigator_IsNull_BecauseTheTypeIsExposedThroughTypeAnnotation()
    {
        // The package never references System.Xml.Schema, so SchemaInfo (IXmlSchemaInfo) stays null, annotated or not (#2702, slice 2).
        var ours = Typed(Annotated());

        foreach (var name in AtomicNames)
        {
            await Assert.That(Element(ours, name).SchemaInfo).IsNull();
        }

        await Assert.That(Element(ours, "nil").SchemaInfo).IsNull();
        await Assert.That(Element(ours, "l").SchemaInfo).IsNull();
        await Assert.That(Element(ours, string.Empty).SchemaInfo).IsNull();
    }

    [Test]
    public async Task SchemaInfo_OfAnUntypedAnnotation_IsNull()
    {
        var entries = new Dictionary<string, Entry> { ["i"] = new Entry(XdmTypeId.Untyped, XdmSequence.Empty) };

        await Assert.That(Element(Typed(entries), "i").SchemaInfo).IsNull();
        await Assert.That(Element(Typed(entries), "i").TypedValue).IsEqualTo("1");
    }

    [Test]
    public async Task TypeAnnotation_ReadsTheTypedDocument()
    {
        var ours = Typed(Annotated());

        await Assert.That(((XPathTreeNavigator)Element(ours, "i")).TypeAnnotation).IsEqualTo(Type("int"));
        await Assert.That(((XPathTreeNavigator)Element(ours, "@a")).TypeAnnotation).IsEqualTo(Type("long"));

        var unannotated = Element(ours, "i");
        unannotated.MoveToParent();
        unannotated.MoveToFirstChild();
        unannotated.MoveToNext();
        await Assert.That(((XPathTreeNavigator)unannotated).TypeAnnotation).IsEqualTo(Type("integer"));
    }

    [Test]
    public async Task Typed_NodesWithoutAnnotation_AreUntypedStrings()
    {
        var ours = Typed(new Dictionary<string, Entry>());
        var element = Element(ours, "i");

        await Assert.That(element.SchemaInfo).IsNull();
        await Assert.That(element.TypedValue).IsEqualTo("1");
        await Assert.That(((XPathTreeNavigator)element).TypeAnnotation).IsEqualTo(XdmTypeId.Untyped);
    }

    [Test]
    public async Task TextCommentAndDocumentNodes_AreNeverTyped()
    {
        var ours = Typed(Annotated());
        var text = Element(ours, "i");
        text.MoveToFirstChild();

        await Assert.That(text.NodeType).IsEqualTo(XPathNodeType.Text);
        await Assert.That(text.SchemaInfo).IsNull();
        await Assert.That(text.TypedValue).IsEqualTo("1");
        var root = ours.Clone();
        root.MoveToRoot();
        await Assert.That(root.SchemaInfo).IsNull();
        await Assert.That(root.ValueType).IsEqualTo(typeof(string));
    }

    [Test]
    public async Task SynthesizedXmlNamespaceNode_IsAnUntypedString_AndDoesNotThrow()
    {
        var ours = Typed(Annotated());
        var cursor = Element(ours, "i");
        await Assert.That(cursor.MoveToFirstNamespace(XPathNamespaceScope.All)).IsTrue();
        while (cursor.LocalName != "xml")
        {
            await Assert.That(cursor.MoveToNextNamespace(XPathNamespaceScope.All)).IsTrue();
        }

        await Assert.That(cursor.SchemaInfo).IsNull();
        await Assert.That(cursor.TypedValue).IsEqualTo("http://www.w3.org/XML/1998/namespace");
        await Assert.That(cursor.ValueType).IsEqualTo(typeof(string));
    }

    [Test]
    public async Task Clone_AndMoves_KeepTheTypedDocument()
    {
        var ours = Typed(Annotated());
        var clone = Element(ours, "i").Clone();
        await Assert.That(clone.TypedValue).IsEqualTo(1);

        clone.MoveToParent();
        clone.MoveToFirstChild();
        clone.MoveToNext();
        await Assert.That(clone.TypedValue).IsEqualTo(2m);

        var other = Element(ours, "d");
        await Assert.That(clone.MoveTo(other)).IsTrue();
        await Assert.That(clone.TypedValue).IsEqualTo(3.50m);
    }

    [Test]
    public async Task TryGet_StillUnwrapsTheNode_OfATypedNavigator()
    {
        var ours = Typed(Annotated());

        await Assert.That(XPathTreeNavigator.TryGet(Element(ours, "i"), out var node)).IsTrue();
        await Assert.That(node.Kind).IsEqualTo(XdmNodeKind.Element);
    }

    // ----- Values the CLR types of the base class library cannot hold (the lexical form stands for them) -----

    private static XPathNavigator Single(string lexical, string type)
    {
        var entries = Annotated();
        entries["i"] = One(lexical, type);
        return Element(Typed(entries), "i");
    }

    [Test]
    public async Task TypedValue_OfAnIntegerBeyondDecimal_IsTheLexicalForm()
    {
        var huge = "123456789012345678901234567890123456789";
        var element = Single(huge, "integer");

        await Assert.That(element.TypedValue).IsEqualTo(huge);
        await Assert.That(element.ValueType).IsEqualTo(typeof(string));
        await Assert.That(Single("79228162514264337593543950335", "integer").TypedValue).IsEqualTo(decimal.MaxValue);
    }

    [Test]
    public async Task TypedValue_OfTheSpecialDoubles_IsTheClrValue()
    {
        await Assert.That(Single("INF", "double").TypedValue).IsEqualTo(double.PositiveInfinity);
        await Assert.That(Single("-INF", "double").TypedValue).IsEqualTo(double.NegativeInfinity);
        await Assert.That(double.IsNaN((double)Single("NaN", "double").TypedValue)).IsTrue();
        await Assert.That(Single("1.5", "float").TypedValue).IsEqualTo(1.5f);
        await Assert.That(Single("INF", "float").ValueType).IsEqualTo(typeof(float));
    }

    [Test]
    public async Task TypedValue_OfAYearAboveNine999_IsTheLexicalForm_AndEndOfDayIsTheNextMidnight()
    {
        // 24:00:00 is the end of the day: the base class library parser, which the values use, reads it as midnight of the next day.
        await Assert.That(Single("24:00:00", "time").ValueType).IsEqualTo(typeof(DateTime));
        await Assert.That(((DateTime)Single("24:00:00", "time").TypedValue).TimeOfDay).IsEqualTo(TimeSpan.Zero);
        await Assert.That(Single("12345-01-02", "date").TypedValue).IsEqualTo("12345-01-02");
        await Assert.That(Single("12345-01-02", "date").ValueType).IsEqualTo(typeof(string));
    }

    [Test]
    public async Task TypedValue_OfTheIntegerFamily_UsesTheClrTypeOfTheBaseClassLibrary()
    {
        await Assert.That(Single("-3", "byte").ValueType).IsEqualTo(typeof(sbyte));
        await Assert.That(Single("3", "unsignedByte").ValueType).IsEqualTo(typeof(byte));
        await Assert.That(Single("3", "short").ValueType).IsEqualTo(typeof(short));
        await Assert.That(Single("3", "unsignedShort").ValueType).IsEqualTo(typeof(ushort));
        await Assert.That(Single("3", "unsignedInt").ValueType).IsEqualTo(typeof(uint));
        await Assert.That(Single("3", "unsignedLong").ValueType).IsEqualTo(typeof(ulong));
        await Assert.That(Single("3", "positiveInteger").ValueType).IsEqualTo(typeof(decimal));
        await Assert.That(Single("-3", "negativeInteger").TypedValue).IsEqualTo(-3m);
    }

    [Test]
    public async Task TypedValue_OfDerivedBuiltInTypes_UsesTheTypeOfTheBuiltInAncestor()
    {
        // xs:dateTimeStamp is not a type of the base class library: it maps through its parent xs:dateTime.
        await Assert.That(Single("2020-01-02T03:04:05Z", "dateTimeStamp").ValueType).IsEqualTo(typeof(DateTime));
        await Assert.That(Single("PT1H", "dayTimeDuration").TypedValue).IsEqualTo(TimeSpan.FromHours(1));
        await Assert.That(Single("token", "token").TypedValue).IsEqualTo("token");
        await Assert.That((bool)Single("true", "boolean").TypedValue).IsTrue();
    }

    [Test]
    public async Task TypedValue_OfBinaryAndUriTypes_IsTheClrValue()
    {
        await Assert.That(Single("0FB7", "hexBinary").TypedValue).IsEquivalentTo(new byte[] { 0x0F, 0xB7 });
        await Assert.That(Single("AQID", "base64Binary").TypedValue).IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert
            .That(Single("http://example.org/a", "anyURI").TypedValue)
            .IsEqualTo(new Uri("http://example.org/a"));
    }

    [Test]
    public async Task TypedValue_OfAMixedList_IsAnObjectArray()
    {
        var entries = Annotated();
        entries["i"] = new Entry(
            Type("anySimpleType"),
            XdmSequence.Create([Item("1", Type("int")), Item("2020-01-02", Type("date"))])
        );

        var value = Element(Typed(entries), "i").TypedValue;

        await Assert.That(value).IsTypeOf<object[]>();
        await Assert.That(((object[])value).Length).IsEqualTo(2);
        await Assert.That(((object[])value)[1]).IsEqualTo(new DateTime(2020, 1, 2));
    }

    [Test]
    public async Task ValueAs_String_OfADefaultedElement_IsTheLexicalFormOfTheTypedValue()
    {
        var element = Element(Typed(Annotated()), "def");

        await Assert.That(element.Value).IsEmpty();
        await Assert.That(element.ValueAs(typeof(string))).IsEqualTo("7");
        await Assert.That(element.ValueAs(typeof(decimal))).IsEqualTo(7m);
    }

    [Test]
    public async Task ValueAs_OfAStringValue_ParsesToTheRequestedType_OrFailsWithInvalidCast()
    {
        var entries = Annotated();
        entries["str"] = One("12", "string");
        var element = Element(Typed(entries), "str");

        await Assert.That(element.ValueAsInt).IsEqualTo(12);
        await Assert.That(element.ValueAs(typeof(double))).IsEqualTo(12d);

        entries["str"] = One("twelve", "string");
        var text = Element(Typed(entries), "str");
        await Assert.That(() => text.ValueAsInt).Throws<InvalidCastException>();
        await Assert.That(() => text.ValueAsBoolean).Throws<InvalidCastException>();
    }

    [Test]
    public async Task ValueAs_NumericConversion_IsLossless_OrFailsWithInvalidCast()
    {
        var entries = Annotated();
        entries["i"] = One("3000000000", "long");
        var element = Element(Typed(entries), "i");

        await Assert.That(element.ValueAsLong).IsEqualTo(3000000000L);
        await Assert.That(() => element.ValueAsInt).Throws<InvalidCastException>();
        await Assert.That(() => element.ValueAs(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task TypedValue_OfANodeOfAnotherTree_IsUntyped()
    {
        var other = XmlDocumentLoader.Load("<t:r xmlns:t=\"urn:t\"><t:i>1</t:i></t:r>".AsSpan(), null, null);
        var navigator = other.CreateNavigator(
            XPathNavigatorOptions.Default.WithTypedDocument(new TreeBoundTypedDocument())
        );
        var element = Element(navigator, "i");

        await Assert.That(element.TypedValue).IsEqualTo("1");
        await Assert.That(((XPathTreeNavigator)element).TypeAnnotation).IsEqualTo(XdmTypeId.Untyped);
    }

    // A typed document of its own tree only, like the annotated result of a validation: a node of another tree is not annotated.
    private sealed class TreeBoundTypedDocument() : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = node.TypeAnnotation;
            return false;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }

    [Test]
    public async Task OldOverloads_RemainAvailable_AndUntyped()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, null);

        await Assert.That(XPathNavigatorInterop.CreateNavigator(tree).SchemaInfo).IsNull();
        await Assert.That(XPathNavigatorInterop.CreateNavigator(new XPathNode(tree.Document)).SchemaInfo).IsNull();
        await Assert.That(tree.CreateNavigator(null).NodeType).IsEqualTo(XPathNodeType.Root);
    }

    // ----- Every type of the mapping, as a value and as the type of a nilled element -----

    [Test]
    [Arguments("boolean", "true", typeof(bool))]
    [Arguments("byte", "-1", typeof(sbyte))]
    [Arguments("unsignedByte", "1", typeof(byte))]
    [Arguments("short", "-1", typeof(short))]
    [Arguments("unsignedShort", "1", typeof(ushort))]
    [Arguments("int", "-1", typeof(int))]
    [Arguments("unsignedInt", "1", typeof(uint))]
    [Arguments("long", "-1", typeof(long))]
    [Arguments("unsignedLong", "1", typeof(ulong))]
    [Arguments("decimal", "1.5", typeof(decimal))]
    [Arguments("integer", "1", typeof(decimal))]
    [Arguments("nonPositiveInteger", "-1", typeof(decimal))]
    [Arguments("nonNegativeInteger", "1", typeof(decimal))]
    [Arguments("float", "1.5", typeof(float))]
    [Arguments("double", "1.5", typeof(double))]
    [Arguments("dateTime", "2020-01-02T03:04:05", typeof(DateTime))]
    [Arguments("date", "2020-01-02", typeof(DateTime))]
    [Arguments("time", "03:04:05", typeof(DateTime))]
    [Arguments("gYear", "2020", typeof(DateTime))]
    [Arguments("gYearMonth", "2020-01", typeof(DateTime))]
    [Arguments("gMonth", "--01", typeof(DateTime))]
    [Arguments("gMonthDay", "--01-02", typeof(DateTime))]
    [Arguments("gDay", "---02", typeof(DateTime))]
    [Arguments("duration", "P1DT1H", typeof(TimeSpan))]
    [Arguments("yearMonthDuration", "P1Y", typeof(TimeSpan))]
    [Arguments("dayTimeDuration", "PT1H", typeof(TimeSpan))]
    [Arguments("QName", "x:foo", typeof(XmlQualifiedName))]
    [Arguments("anyURI", "urn:a", typeof(Uri))]
    [Arguments("hexBinary", "0F", typeof(byte[]))]
    [Arguments("base64Binary", "AQ==", typeof(byte[]))]
    [Arguments("string", "a", typeof(string))]
    [Arguments("untypedAtomic", "a", typeof(string))]
    [Arguments("normalizedString", "a", typeof(string))]
    public async Task TypedValue_AndNilledValueType_FollowTheTypeOfTheBaseClassLibrary(
        string type,
        string lexical,
        Type expected
    )
    {
        var element = Single(lexical, type);

        await Assert.That(element.ValueType).IsEqualTo(expected);
        await Assert.That(element.TypedValue.GetType()).IsEqualTo(expected);

        var entries = Annotated();
        entries["i"] = new Entry(Type(type), XdmSequence.Empty, nilled: true);
        await Assert.That(Element(Typed(entries), "i").ValueType).IsEqualTo(expected);
    }

    [Test]
    [Arguments("hexBinary", "0")]
    [Arguments("hexBinary", "zz")]
    [Arguments("base64Binary", "***")]
    [Arguments("byte", "300")]
    [Arguments("boolean", "maybe")]
    [Arguments("gYear", "20200")]
    public async Task TypedValue_OfALexicalFormTheClrTypeRejects_IsTheLexicalForm(string type, string lexical)
    {
        var entries = Annotated();
        entries["i"] = new Entry(
            Type("anySimpleType"),
            XdmSequence.Create(XdmItem.FromString(lexical).WithTypeId(Type(type)))
        );

        await Assert.That(Element(Typed(entries), "i").TypedValue).IsEqualTo(lexical);
    }

    [Test]
    public async Task ValueAs_StringValue_ToDateAndBoolean_AndTheFailures()
    {
        var entries = Annotated();
        entries["str"] = One("2020-01-02", "string");
        await Assert.That(Element(Typed(entries), "str").ValueAsDateTime).IsEqualTo(new DateTime(2020, 1, 2));

        entries["str"] = One("true", "string");
        await Assert.That(Element(Typed(entries), "str").ValueAsBoolean).IsTrue();
        await Assert.That(() => Element(Typed(entries), "str").ValueAs(typeof(Guid))).Throws<InvalidCastException>();
        await Assert.That(() => Element(Typed(entries), "str").ValueAsInt).Throws<InvalidCastException>();

        entries["str"] = One("99999999999", "string");
        await Assert.That(() => Element(Typed(entries), "str").ValueAsInt).Throws<InvalidCastException>();
    }

    [Test]
    public async Task ValueAs_OfAList_ToStringIsTheStringValue_AndToANumberFails()
    {
        var element = Element(Typed(Annotated()), "l");

        await Assert.That(element.ValueAs(typeof(string))).IsEqualTo(element.Value);
        await Assert.That(() => element.ValueAsInt).Throws<InvalidCastException>();
        await Assert.That(element.ValueAs(typeof(int[]))).IsEquivalentTo(ListOneTwoThree);
    }

    [Test]
    public async Task ValueAs_OfADate_ToANumber_Fails_AndOfElementOnlyContent_ToStringIsTheValue()
    {
        await Assert.That(() => Element(Typed(Annotated()), "dt").ValueAsInt).Throws<InvalidCastException>();

        var root = Element(Typed(Annotated()), string.Empty);
        await Assert.That(root.ValueAs(typeof(string))).IsEqualTo(root.Value);
        await Assert.That(() => root.ValueAsInt).Throws<InvalidCastException>();
    }

    [Test]
    public async Task IsNilled_IsFalse_OnUntypedNavigators_AttributesAndTheXmlNamespaceNode()
    {
        var untyped = XmlDocumentLoader.Load(Instance.AsSpan(), null, null).CreateNavigator();
        await Assert.That(((XPathTreeNavigator)Element(untyped, "nil")).IsNilled).IsFalse();

        var typed = Typed(Annotated());
        await Assert.That(((XPathTreeNavigator)Element(typed, "@a")).IsNilled).IsFalse();
        var cursor = Element(typed, "nil");
        cursor.MoveToFirstNamespace(XPathNamespaceScope.All);
        await Assert.That(((XPathTreeNavigator)cursor).IsNilled).IsFalse();
    }

    [Test]
    public async Task TypeAnnotation_OfAnUnannotatedNodeInATypedNavigator_IsTheUntypedDefault()
    {
        var cursor = Element(Typed(new Dictionary<string, Entry>()), "i");

        await Assert.That(((XPathTreeNavigator)cursor).TypeAnnotation).IsEqualTo(XdmTypeId.Untyped);
    }

    [Test]
    public async Task ValueAs_OfAnUntypedNode_FollowsTheBaseClassLibrary()
    {
        var untyped = XmlDocumentLoader.Load(Instance.AsSpan(), null, null).CreateNavigator();
        var typed = Typed(new Dictionary<string, Entry>());

        await Assert.That(Element(untyped, "i").ValueAs(typeof(int))).IsEqualTo(1);
        await Assert.That(Element(typed, "i").ValueAs(typeof(int))).IsEqualTo(1);
        await Assert.That(Element(typed, "i").ValueAs(typeof(string))).IsEqualTo("1");
    }

    [Test]
    public async Task ValueAsMembers_OfTheTypedValue_ConvertAndOfUntypedNodes_ParseTheString()
    {
        var typed = Typed(Annotated());
        var untyped = Typed(new Dictionary<string, Entry>());

        await Assert.That(Element(typed, "b").ValueAsBoolean).IsTrue();
        await Assert.That(Element(typed, "dt").ValueAsDateTime).IsEqualTo(new DateTime(2020, 1, 2));
        await Assert.That(Element(typed, "d").ValueAsDouble).IsEqualTo(3.5d);
        await Assert.That(Element(typed, "i").ValueAsInt).IsEqualTo(1);
        await Assert.That(Element(typed, "@a").ValueAsLong).IsEqualTo(5L);

        await Assert.That(Element(untyped, "b").ValueAsBoolean).IsTrue();
        await Assert.That(Element(untyped, "dt").ValueAsDateTime).IsEqualTo(new DateTime(2020, 1, 2));
        await Assert.That(Element(untyped, "d").ValueAsDouble).IsEqualTo(3.5d);
        await Assert.That(Element(untyped, "i").ValueAsInt).IsEqualTo(1);
        await Assert.That(Element(untyped, "@a").ValueAsLong).IsEqualTo(5L);
    }

    [Test]
    public async Task ValueAs_WithoutAReturnType_Throws()
    {
        var element = Element(Typed(Annotated()), "i");

        await Assert.That(() => element.ValueAs(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task ValueAs_OfANilledElement_Throws_InvalidOperation()
    {
        var element = Element(Typed(Annotated()), "nil");

        await Assert.That(() => element.ValueAs(typeof(int))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task TypedValue_OfAnEmptyValueOfASpecificType_IsAnEmptyString()
    {
        var entries = Annotated();
        entries["i"] = new Entry(Type("int"), XdmSequence.Empty);

        var element = Element(Typed(entries), "i");

        await Assert.That(element.TypedValue).IsEqualTo(string.Empty);
        await Assert.That(element.ValueType).IsEqualTo(typeof(string));
    }

    [Test]
    public async Task TypedValue_OfAnAnnotationWithoutAName_IsTheLexicalForm()
    {
        var entries = Annotated();
        entries["i"] = new Entry(new XdmTypeId(int.MaxValue), XdmSequence.Create(Item("1", Type("int"))));

        var element = Element(Typed(entries), "i");

        await Assert.That(element.ValueType).IsEqualTo(typeof(int));
        await Assert.That(element.TypedValue).IsEqualTo(1);
    }

    [Test]
    public async Task ValueType_OfANilledElementWithAnUnknownAnnotation_IsString()
    {
        var entries = Annotated();
        entries["nil"] = new Entry(new XdmTypeId(int.MaxValue), XdmSequence.Empty, nilled: true);
        entries["i"] = new Entry(new XdmTypeId(0), XdmSequence.Empty, nilled: true);

        var typed = Typed(entries);

        await Assert.That(Element(typed, "nil").ValueType).IsEqualTo(typeof(string));
        await Assert.That(Element(typed, "i").ValueType).IsEqualTo(typeof(string));
    }

    [Test]
    public async Task CreateNavigator_WithNullOptions_IsUntyped()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, null);

        var fromTree = Element(tree.CreateNavigator(null), "i");
        var fromNode = Element(new XPathNode(tree.Document).CreateNavigator(null), "i");

        await Assert.That(fromTree.TypedValue).IsEqualTo("1");
        await Assert.That(fromNode.TypedValue).IsEqualTo("1");
        await Assert.That(() => ((XmlTree)null!).CreateNavigator(null)).Throws<ArgumentNullException>();
        await Assert.That(() => default(XPathNode).CreateNavigator(null)).Throws<ArgumentNullException>();
    }
}
