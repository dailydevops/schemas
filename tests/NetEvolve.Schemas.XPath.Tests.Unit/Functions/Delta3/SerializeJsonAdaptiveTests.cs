namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:serialize</c> with the json and adaptive methods, the <c>indent</c> and <c>item-separator</c> parameters, and the
/// character maps of the text-like methods (XSLT and XQuery Serialization 3.1, 9 and 10; the expected values follow the QT3 cases
/// <c>serialize-json-*</c> and <c>serialize-adaptive-*</c>).
/// </summary>
public class SerializeJsonAdaptiveTests
{
    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";

    private static readonly XdmSequence Json = Options(("method", Str("json")));
    private static readonly XdmSequence Adaptive = Options(("method", Str("adaptive")));

    [Test]
    public async Task Json_EmptyArrayAndEmptyMap_AreEmptyContainers(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Array(), Json)).IsEqualTo("[]");
        await Assert.That(Serialize(XdmMap.Empty.ToSequence(), Json)).IsEqualTo("{}");
    }

    [Test]
    public async Task Json_EmptySequence_IsNull(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(XdmSequence.Empty, Json)).IsEqualTo("null");
    }

    [Test]
    public async Task Json_ArrayMembers_AreSerializedRecursively(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var array = Array(
            Ints(1),
            Ints(2),
            Array(Ints(3), Ints(4), Ints(5)),
            Str("four"),
            Bool(true),
            Bool(false),
            XdmSequence.Empty
        );

        await Assert.That(Serialize(array, Json)).IsEqualTo("[1,2,[3,4,5],\"four\",true,false,null]");
    }

    [Test]
    public async Task Json_Map_IsAnObject(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = Map(("abc", Ints(23)));
        var nested = Map(("a", Map(("b", Array(Ints(1))))));

        await Assert.That(Serialize(map, Json)).IsEqualTo("{\"abc\":23}");
        await Assert.That(Serialize(nested, Json)).IsEqualTo("{\"a\":{\"b\":[1]}}");
    }

    [Test]
    public async Task Json_MapWithSeveralEntries_WritesEveryEntry(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromInteger(1), Str("a"))
            .Put(XdmItem.FromInteger(10), Str("j"))
            .ToSequence();

        var text = Serialize(map, Json);

        await Assert.That(text).StartsWith("{").And.EndsWith("}");
        await Assert.That(text).Contains("\"1\":\"a\"").And.Contains("\"10\":\"j\"");
    }

    [Test]
    public async Task Json_Strings_AreEscaped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Str("abc\"def"), Json)).IsEqualTo("\"abc\\\"def\"");
        await Assert.That(Serialize(Str("abc\\def"), Json)).IsEqualTo("\"abc\\\\def\"");
        await Assert.That(Serialize(Str("http://x/"), Json)).IsEqualTo("\"http:\\/\\/x\\/\"");
        await Assert.That(Serialize(Str("\b\f\n\r\t"), Json)).IsEqualTo("\"\\b\\f\\n\\r\\t\"");
        await Assert.That(Serialize(Str("\u0001\u007f\u009f"), Json)).IsEqualTo("\"\\u0001\\u007F\\u009F\"");
        await Assert.That(Serialize(Str("é\U0001D11E"), Json)).IsEqualTo("\"é\U0001D11E\"");
    }

    [Test]
    public async Task Json_MapKeys_AreEscaped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Map(("a\"b", Ints(1))), Json)).IsEqualTo("{\"a\\\"b\":1}");
    }

    [Test]
    public async Task Json_Numbers_UseTheirLexicalForm(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Ints(12), Json)).IsEqualTo("12");
        await Assert.That(Serialize(One(XdmItem.FromDouble(12.5)), Json)).IsEqualTo("12.5");
        await Assert.That(Serialize(One(XdmItem.FromDouble(12.34e-30)), Json)).IsEqualTo("1.234E-29");
        await Assert.That(Serialize(One(XdmItem.FromDouble(-0.0)), Json)).IsEqualTo("-0");
    }

    [Test]
    [Arguments(double.NaN)]
    [Arguments(double.PositiveInfinity)]
    [Arguments(double.NegativeInfinity)]
    public async Task Json_NotANumberAndInfinity_RaiseSere0020(double value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", One(XdmItem.FromDouble(value)), Json))
            .IsEqualTo("SERE0020");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Array(One(XdmItem.FromDouble(value))), Json))
            .IsEqualTo("SERE0020");
    }

    [Test]
    [Arguments(float.NaN)]
    [Arguments(float.PositiveInfinity)]
    [Arguments(float.NegativeInfinity)]
    public async Task Json_NonFiniteFloat_RaisesSere0020(float value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", One(XdmItem.FromFloat(value)), Json))
            .IsEqualTo("SERE0020");
        await Assert.That(Serialize(One(XdmItem.FromFloat(1.5f)), Json)).IsEqualTo("1.5");
    }

    [Test]
    public async Task EmptyParameterValues_KeepTheDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var empty = XdmSequence.Empty;
        var parameters = Options(
            ("method", Str("json")),
            ("indent", empty),
            ("allow-duplicate-names", empty),
            ("item-separator", empty),
            ("json-node-output-method", empty),
            ("use-character-maps", empty)
        );

        await Assert.That(Serialize(Array(Ints(1)), parameters)).IsEqualTo("[1]");
    }

    [Test]
    public async Task Json_OtherAtomicValues_AreStrings(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Array(Ints(0), One(XdmItem.FromUntypedAtomic("abcd")), One(XdmItem.FromAnyUri("http://a/")));

        await Assert.That(Serialize(items, Json)).IsEqualTo("[0,\"abcd\",\"http:\\/\\/a\\/\"]");
    }

    [Test]
    public async Task Json_SequenceOfSeveralItems_RaisesSere0023(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var several = Delta3Harness.Ints(1, 2, 3);

        await Assert.That(Delta3Harness.ErrorOf("serialize", several, Json)).IsEqualTo("SERE0023");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    several,
                    Options(("method", Str("json")), ("item-separator", Str("|")))
                )
            )
            .IsEqualTo("SERE0023");
        await Assert.That(Delta3Harness.ErrorOf("serialize", Map(("a", several)), Json)).IsEqualTo("SERE0023");
        await Assert.That(Delta3Harness.ErrorOf("serialize", Array(several), Json)).IsEqualTo("SERE0023");
    }

    [Test]
    public async Task Json_DuplicateKeys_RaiseSere0022_UnlessAllowed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromString("foo"), Ints(1))
            .Put(XdmItem.FromQName(new XdmQName(new XsdQName(null, "foo"), null)), Ints(2))
            .ToSequence();
        var allowed = Options(("method", Str("json")), ("allow-duplicate-names", Bool(true)));

        await Assert.That(Delta3Harness.ErrorOf("serialize", map, Json)).IsEqualTo("SERE0022");
        await Assert.That(Serialize(map, allowed)).Contains("\"foo\":");
    }

    [Test]
    public async Task Json_Nodes_AreStringsSerializedByTheNodeMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root("<a>b</a>");
        var text = Options(("method", Str("json")), ("json-node-output-method", Str("text")));

        await Assert.That(Serialize(element, Json)).IsEqualTo("\"<a>b<\\/a>\"");
        await Assert.That(Serialize(element, text)).IsEqualTo("\"b\"");
        await Assert.That(Serialize(Array(element), Json)).IsEqualTo("[\"<a>b<\\/a>\"]");
        _ = Root("<a><!--c--></a>")[0].TryGetNode(out var parent);
        await Assert
            .That(Serialize(Delta3Harness.Nodes(Delta3Harness.Child(parent, 0)), Json))
            .IsEqualTo("\"<!--c-->\"");
    }

    [Test]
    public async Task Json_AttributeNode_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a x=\"1\"/>")[0].TryGetNode(out var element);

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Delta3Harness.Nodes(element.FirstAttribute()), Json))
            .IsEqualTo("SENR0001");
    }

    [Test]
    public async Task Json_FunctionItemThatIsNeitherMapNorArray_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var function = FunctionItem("fn:abs#1");

        await Assert.That(Delta3Harness.ErrorOf("serialize", function, Json)).IsEqualTo("SENR0001");
    }

    [Test]
    public async Task Json_Indent_AddsWhitespaceOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Array(Map(("a", Array(Ints(1), Ints(2)))), XdmMap.Empty.ToSequence(), Array());
        var indented = Options(("method", Str("json")), ("indent", Bool(true)));
        var plain = Options(("method", Str("json")), ("indent", Bool(false)));

        var pretty = Serialize(value, indented);

        await Assert.That(Serialize(value, plain)).IsEqualTo("[{\"a\":[1,2]},{},[]]");
        await Assert.That(pretty).Contains("\n");
        await Assert.That(Strip(pretty)).IsEqualTo("[{\"a\":[1,2]},{},[]]");
        await Assert.That(Serialize(Map(("a", Ints(1))), indented)).IsEqualTo("{\n  \"a\": 1\n}");
    }

    [Test]
    public async Task Indent_WithAWrongType_RaisesXpty0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var array = Array(Ints(1));

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", array, Options(("method", Str("json")), ("indent", Ints(23)))))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", array, Options(("method", Str("json")), ("indent", Str("true")))))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    array,
                    Options(
                        ("method", Str("json")),
                        ("indent", XdmSequence.Create([XdmItem.FromBoolean(true), XdmItem.FromBoolean(false)]))
                    )
                )
            )
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Json_ParameterElement_IsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"json\"/><output:indent value=\"yes\"/></output:serialization-parameters>"
        );

        await Assert.That(Serialize(Map(("a", Ints(1))), parameters)).IsEqualTo("{\n  \"a\": 1\n}");
    }

    [Test]
    public async Task Json_CharacterMap_ReplacesCharactersBeforeEscaping(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var maps = Map(("x", Str("<X>")), ("\"", Str("Q")));
        var parameters = Options(("method", Str("json")), ("use-character-maps", maps));

        await Assert.That(Serialize(Str("ax\"b/"), parameters)).IsEqualTo("\"a<X>Qb\\/\"");
    }

    [Test]
    public async Task Adaptive_AtomicValues_FollowTheItemRules(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var separated = Options(("method", Str("adaptive")), ("item-separator", Str(";")));

        await Assert.That(Serialize(Delta3Harness.Ints(1, 2, 3), separated)).IsEqualTo("1;2;3");
        await Assert.That(Serialize(Delta3Harness.Ints(1, 2, 3), Adaptive)).IsEqualTo("1\n2\n3");
        await Assert.That(Serialize(XdmSequence.Empty, Adaptive)).IsEqualTo(string.Empty);
        await Assert.That(Serialize(Str("a\"b"), Adaptive)).IsEqualTo("\"a\"\"b\"");
        await Assert.That(Serialize(One(XdmItem.FromUntypedAtomic("u")), Adaptive)).IsEqualTo("\"u\"");
        await Assert.That(Serialize(One(XdmItem.FromAnyUri("a:b")), Adaptive)).IsEqualTo("\"a:b\"");
        await Assert.That(Serialize(Bool(true), Adaptive)).IsEqualTo("true()");
        await Assert.That(Serialize(Bool(false), Adaptive)).IsEqualTo("false()");
    }

    [Test]
    [Arguments(1.5, "1.5e0")]
    [Arguments(100.0, "1.0e2")]
    [Arguments(0.001, "1.0e-3")]
    [Arguments(0.0, "0.0e0")]
    [Arguments(-12345.678, "-1.2345678e4")]
    [Arguments(double.NaN, "NaN")]
    [Arguments(double.PositiveInfinity, "INF")]
    [Arguments(double.NegativeInfinity, "-INF")]
    public async Task Adaptive_Doubles_UseTheFormatNumberPicture(
        double value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(One(XdmItem.FromDouble(value)), Adaptive)).IsEqualTo(expected);
    }

    [Test]
    public async Task Adaptive_FloatAndQName_UseTheirSyntax(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(One(XdmItem.FromFloat(1.5f)), Adaptive)).IsEqualTo("xs:float(\"1.5\")");
        await Assert.That(Serialize(QName("local", "urn:x"), Adaptive)).IsEqualTo("Q{urn:x}local");
    }

    [Test]
    public async Task Adaptive_Nodes_AreXmlAndAttributesAreNameValuePairs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var separated = Options(("method", Str("adaptive")), ("item-separator", Str(";")));
        _ = Root("<a x=\"1&amp;\"/>")[0].TryGetNode(out var element);
        var items = XdmSequence.Create([XdmItem.FromNode(in element), XdmItem.FromNode(element.FirstAttribute())]);

        await Assert.That(Serialize(items, separated)).IsEqualTo("<a x=\"1&amp;\"/>;x=\"1&amp;\"");
    }

    [Test]
    public async Task Adaptive_MapsAndArrays_UseTheConstructorSyntax(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromInteger(1), Bool(true)).ToSequence();
        var array = Array(Ints(1), Delta3Harness.Ints(2, 3), XdmSequence.Empty, Str("s"), Array(Ints(4)));

        await Assert.That(Serialize(map, Adaptive)).IsEqualTo("map{1:true()}");
        await Assert.That(Serialize(XdmMap.Empty.ToSequence(), Adaptive)).IsEqualTo("map{}");
        await Assert.That(Serialize(Map(("k", Delta3Harness.Ints(1, 2))), Adaptive)).IsEqualTo("map{\"k\":(1,2)}");
        await Assert.That(Serialize(array, Adaptive)).IsEqualTo("[1,(2,3),(),\"s\",[4]]");
    }

    [Test]
    public async Task Adaptive_Function_IsItsNameAndArity(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(FunctionItem("fn:abs#1"), Adaptive)).IsEqualTo("fn:abs#1");
        await Assert.That(Serialize(FunctionItem("function($a) { $a }"), Adaptive)).IsEqualTo("(anonymous-function)#1");
    }

    [Test]
    public async Task Adaptive_CharacterMap_AppliesToQuotedStrings(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Options(("method", Str("adaptive")), ("use-character-maps", Map(("a", Str("[A]")))));

        await Assert.That(Serialize(Str("bab"), parameters)).IsEqualTo("\"b[A]b\"");
    }

    [Test]
    public async Task ItemSeparator_ReplacesTheSpaceOfTheXmlAndTextMethods(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = Options(("method", Str("text")), ("item-separator", Str("|")));
        var xml = Options(("item-separator", Str("-")));
        _ = Root("<a/>")[0].TryGetNode(out var element);
        var mixed = XdmSequence.Create([
            XdmItem.FromNode(in element),
            XdmItem.FromNode(in element),
            XdmItem.FromInteger(1),
        ]);

        await Assert.That(Serialize(Delta3Harness.Ints(1, 2, 3), text)).IsEqualTo("1|2|3");
        await Assert.That(Serialize(mixed, xml)).IsEqualTo("<a/>-<a/>-1");
    }

    [Test]
    public async Task Text_CharacterMap_ReplacesCharacters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Options(
            ("method", Str("text")),
            ("use-character-maps", Map(("x", Str("<j>")), ("m", Str("so"))))
        );

        await Assert.That(Serialize(Str("xamx"), parameters)).IsEqualTo("<j>aso<j>");
    }

    [Test]
    public async Task CharacterMap_WithAKeyOfSeveralCharacters_RaisesSepm0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Options(("method", Str("text")), ("use-character-maps", Map(("xy", Str("z")))));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Str("a"), parameters)).IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task CharacterMap_ParameterElement_IsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"text\"/><output:use-character-maps><output:character-map character=\"a\" map-string=\"[A]\"/></output:use-character-maps></output:serialization-parameters>"
        );

        await Assert.That(Serialize(Str("bab"), parameters)).IsEqualTo("b[A]b");
    }

    [Test]
    public async Task XmlIndent_PutsElementOnlyContentOnSeparateLines(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var indent = Options(("indent", Bool(true)));

        await Assert
            .That(Serialize(Root("<a><b/><c><d>t</d></c><!--x--></a>"), indent))
            .IsEqualTo("<a>\n  <b/>\n  <c>\n    <d>t</d>\n  </c>\n  <!--x-->\n</a>");
    }

    [Test]
    public async Task XmlIndent_LeavesMixedContentUntouched(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var indent = Options(("indent", Bool(true)));

        await Assert
            .That(Serialize(Root("<a><p>one <b><i/><i/></b> two</p><q/></a>"), indent))
            .IsEqualTo("<a>\n  <p>one <b><i/><i/></b> two</p>\n  <q/>\n</a>");
    }

    [Test]
    public async Task XmlSuppressIndentation_LeavesTheListedElementAndItsDescendantsUntouched(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = Options(("indent", Bool(true)), ("suppress-indentation", QName("c", string.Empty)));

        await Assert
            .That(Serialize(Root("<a><b/><c><d><e/></d></c></a>"), options))
            .IsEqualTo("<a>\n  <b/>\n  <c><d><e/></d></c>\n</a>");
    }

    [Test]
    public async Task XmlCdataSectionElements_WritesTextChildrenAsCdata(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = Options(("cdata-section-elements", QName("c", string.Empty)));

        await Assert
            .That(Serialize(Root("<a><b>x&lt;</b><c>x&lt;y]]&gt;</c></a>"), options))
            .IsEqualTo("<a><b>x&lt;</b><c><![CDATA[x<y]]]]><![CDATA[>]]></c></a>");
    }

    [Test]
    public async Task XmlCdataSectionElements_MatchesTheNamespaceAndWorksWithIndent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = Options(("indent", Bool(true)), ("cdata-section-elements", QName("c", "urn:u")));

        await Assert
            .That(Serialize(Root("<a xmlns:u=\"urn:u\"><u:c>&amp;</u:c><c>&amp;</c></a>"), options))
            .IsEqualTo("<a xmlns:u=\"urn:u\">\n  <u:c><![CDATA[&]]></u:c>\n  <c>&amp;</c>\n</a>");
    }

    [Test]
    public async Task XmlCdataSectionElementsAndSuppressIndentation_ReadTheParameterElement(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\" xmlns:p=\"urn:p\">"
                + "<output:indent value=\"yes\"/><output:cdata-section-elements value=\"c Q{urn:p}d p:e\"/>"
                + "<output:suppress-indentation value=\"s\"/></output:serialization-parameters>"
        );
        _ = Root("<a><c>&amp;</c><s><x/></s></a>")[0].TryGetNode(out var element);

        await Assert
            .That(Serialize(XdmSequence.Create(XdmItem.FromNode(in element)), parameters))
            .IsEqualTo("<a>\n  <c><![CDATA[&]]></c>\n  <s><x/></s>\n</a>");
    }

    [Test]
    public async Task XmlCdataSectionElements_WithAWrongType_RaisesXpty0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = Options(("cdata-section-elements", Str("c")));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), options)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task XmlIndent_SeparatesTopLevelItemsByNewlines(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var indent = Options(("indent", Bool(true)));
        _ = Root("<a><b/></a>")[0].TryGetNode(out var element);
        var items = XdmSequence.Create([XdmItem.FromNode(in element), XdmItem.FromNode(in element)]);

        await Assert.That(Serialize(items, indent)).IsEqualTo("<a>\n  <b/>\n</a>\n<a>\n  <b/>\n</a>");
    }

    [Test]
    public async Task XmlIndent_False_AddsNoWhitespace(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Root("<a><b/></a>"), Options(("indent", Bool(false))))).IsEqualTo("<a><b/></a>");
    }

    [Test]
    public async Task XhtmlIndent_UsesTheXhtmlForms(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Options(("method", Str("xhtml")), ("indent", Bool(true)));

        await Assert
            .That(Serialize(Root("<div xmlns=\"http://www.w3.org/1999/xhtml\"><br/><p>t</p></div>"), parameters))
            .IsEqualTo("<div xmlns=\"http://www.w3.org/1999/xhtml\">\n  <br />\n  <p>t</p>\n</div>");
    }

    [Test]
    [Arguments(1e20, "1.0e20")]
    [Arguments(1.5e-7, "1.5e-7")]
    [Arguments(-0.0, "-0.0e0")]
    public async Task Adaptive_DoublesInExponentNotation_KeepTheirExponent(
        double value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(One(XdmItem.FromDouble(value)), Adaptive)).IsEqualTo(expected);
    }

    [Test]
    public async Task Adaptive_AttributeValues_AreEscaped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a x=\"&lt;&quot;&#9;&#10;&#13;\"/>")[0].TryGetNode(out var element);

        await Assert
            .That(Serialize(Delta3Harness.Nodes(element.FirstAttribute()), Adaptive))
            .IsEqualTo("x=\"&lt;&quot;&#9;&#10;&#13;\"");
    }

    [Test]
    public async Task Adaptive_OtherAtomicTypes_UseTheConstructorSyntax(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Serialize(FunctionItem("xs:date('2015-07-17')"), Adaptive))
            .IsEqualTo("xs:date(\"2015-07-17\")");
        await Assert
            .That(Serialize(FunctionItem("xs:dayTimeDuration('PT1H')"), Adaptive))
            .IsEqualTo("xs:dayTimeDuration(\"PT1H\")");
        await Assert.That(Serialize(FunctionItem("xs:hexBinary('0F')"), Adaptive)).IsEqualTo("xs:hexBinary(\"0F\")");
    }

    [Test]
    public async Task Adaptive_DocumentNode_IsItsMarkup(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<a><b/></a>"));

        await Assert.That(Serialize(document, Adaptive)).IsEqualTo("<a><b/></a>");
    }

    [Test]
    public async Task XmlIndent_WritesProcessingInstructionsAndCommentsOnTheirOwnLines(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var indent = Options(("indent", Bool(true)));

        await Assert
            .That(Serialize(Root("<a><?p d?><!--c--><b x=\"1\" xmlns:n=\"urn:n\"/></a>"), indent))
            .IsEqualTo("<a>\n  <?p d?>\n  <!--c-->\n  <b xmlns:n=\"urn:n\" x=\"1\"/>\n</a>");
    }

    [Test]
    public async Task ParameterElements_ReadTheJsonAndSeparatorParameters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var json = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"json\"/><output:json-node-output-method value=\"text\"/><output:allow-duplicate-names value=\"yes\"/></output:serialization-parameters>"
        );
        var separated = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"text\"/><output:item-separator value=\", \"/></output:serialization-parameters>"
        );

        await Assert.That(Serialize(Root("<a>b</a>"), json)).IsEqualTo("\"b\"");
        await Assert.That(Serialize(Delta3Harness.Ints(1, 2), separated)).IsEqualTo("1, 2");
    }

    [Test]
    public async Task InvalidParameters_RaiseTheirErrors(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string Wrap(string child) =>
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\">{child}</output:serialization-parameters>";

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Str("a"), Root(Wrap("<output:indent value=\"maybe\"/>"))))
            .IsEqualTo("SEPM0016");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Str("a"), Root(Wrap("<output:indent/>"))))
            .IsEqualTo("SEPM0016");
        await Assert
            .That(
                Delta3Harness.ErrorOf("serialize", Str("a"), Root(Wrap("<output:allow-duplicate-names value=\"x\"/>")))
            )
            .IsEqualTo("SEPM0016");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Str("a"),
                    Root(Wrap("<output:json-node-output-method value=\"json\"/>"))
                )
            )
            .IsEqualTo("SESU0013");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Str("a"),
                    Root(
                        Wrap(
                            "<output:use-character-maps><output:character-map character=\"ab\" map-string=\"x\"/></output:use-character-maps>"
                        )
                    )
                )
            )
            .IsEqualTo("SEPM0016");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Str("a"),
                    Root(
                        Wrap(
                            "<output:use-character-maps><output:character-map character=\"a\"/></output:use-character-maps>"
                        )
                    )
                )
            )
            .IsEqualTo("SEPM0016");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Str("a"), Options(("item-separator", Ints(1)))))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Str("a"), Options(("use-character-maps", Ints(1)))))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Str("a"), Options(("use-character-maps", Map(("a", Ints(1)))))))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Str("a"), Options(("json-node-output-method", Str("json")))))
            .IsEqualTo("SESU0013");
    }

    [Test]
    public async Task Json_NestingBeyondTheRecursionLimit_IsRejected(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Ints(1);
        for (var i = 0; i < 250; i++)
        {
            value = Array(value);
        }

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", value, Json))
            .IsEqualTo("{urn:netevolve:schemas:xpath}XP0003");
        await Assert
            .That(Delta3Harness.ErrorOf("serialize", value, Adaptive))
            .IsEqualTo("{urn:netevolve:schemas:xpath}XP0003");
    }

    // The result of an evaluation is valid until the context is disposed, so the function item is copied out first.
    private static XdmSequence FunctionItem(string expression)
    {
        var compiled = FunctionItemFixture.TryCompile(expression, new FunctionItemFixture.Probe(), out _)
            ?? throw new InvalidOperationException(expression);
        using var context = new XPathEvaluationContext();
        return compiled.Evaluate(context).Materialize();
    }

    private static string Strip(string text) =>
        text.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal)
            .Replace("\r", string.Empty, StringComparison.Ordinal);

    private static string Serialize(XdmSequence items, XdmSequence parameters)
    {
        _ = Delta3Harness.Call("serialize", items, parameters)[0].TryGetString(out var text);
        return text!;
    }

    private static XdmSequence Str(string value) => Delta3Harness.Str(value);

    private static XdmSequence Ints(long value) => Delta3Harness.Ints(value);

    private static XdmSequence Bool(bool value) => One(XdmItem.FromBoolean(value));

    private static XdmSequence One(XdmItem item) => XdmSequence.Create(item);

    private static XdmSequence Array(params XdmSequence[] members) =>
        XdmSequence.Create(XdmArray.Create(members).ToItem());

    private static XdmSequence Map(params (string Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), value);
        }

        return map.ToSequence();
    }

    // The serialization parameters as a map, the values being whole sequences.
    private static XdmSequence Options(params (string Key, XdmSequence Value)[] entries) => Map(entries);

    private static XdmSequence QName(string local, string uri) =>
        One(XdmItem.FromQName(new XdmQName(new XsdQName(uri, local), null)));

    // The document element of the parsed text.
    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }
}
