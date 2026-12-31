namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:serialize</c> (Functions and Operators 3.1, serializing): the sequence normalized and written with the xml or text method,
/// the parameters read from a map or an <c>output:serialization-parameters</c> element.
/// </summary>
public class SerializeFunctionTests
{
    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task Registry_ResolvesInXPath30AndLater_ButNotInXPath20(int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("serialize", arity, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("serialize", arity, out _, XPathVersion.V30)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("serialize", arity, out _, XPathVersion.V31)).IsTrue();
    }

    [Test]
    public async Task Serialize_Element_WritesMarkupWithoutDeclaration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root("<a x=\"1\"><b>t&amp;&lt;</b><!--c--><?p d?><e/></a>");

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node)))
            .IsEqualTo("<a x=\"1\"><b>t&amp;&lt;</b><!--c--><?p d?><e/></a>");
    }

    [Test]
    public async Task Serialize_DocumentNode_WritesItsChildren(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<a><b/></a>"));

        await Assert.That(Text(Delta3Harness.Call("serialize", document))).IsEqualTo("<a><b/></a>");
    }

    [Test]
    public async Task Serialize_AtomicValues_AreSeparatedBySingleSpaces(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = XdmSequence.Create([
            XdmItem.FromString("a"),
            XdmItem.FromInteger(1),
            XdmItem.FromBoolean(true),
            XdmItem.FromString("<"),
        ]);

        await Assert.That(Text(Delta3Harness.Call("serialize", items))).IsEqualTo("a 1 true &lt;");
    }

    [Test]
    public async Task Serialize_NodesAndAtomicValues_SeparateOnlyAdjacentAtomicValues(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a/>")[0].TryGetNode(out var element);
        var items = XdmSequence.Create([
            XdmItem.FromString("x"),
            XdmItem.FromString("y"),
            XdmItem.FromNode(in element),
            XdmItem.FromString("z"),
        ]);

        await Assert.That(Text(Delta3Harness.Call("serialize", items))).IsEqualTo("x y<a/>z");
    }

    [Test]
    public async Task Serialize_Array_IsFlattened(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var array = XdmArray.Create([Delta3Harness.Ints(1, 2), Delta3Harness.Str("b")]).ToItem();

        await Assert.That(Text(Delta3Harness.Call("serialize", XdmSequence.Create(array)))).IsEqualTo("1 2 b");
    }

    [Test]
    public async Task Serialize_EmptySequence_ReturnsTheEmptyString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(Delta3Harness.Call("serialize", XdmSequence.Empty))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Serialize_TextMethod_WritesStringValuesWithoutEscaping(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a>x<b>&amp;</b></a>")[0].TryGetNode(out var element);
        var items = XdmSequence.Create([XdmItem.FromNode(in element), XdmItem.FromString("<"), XdmItem.FromInteger(2)]);

        await Assert.That(Text(Delta3Harness.Call("serialize", items, Params(("method", "text"))))).IsEqualTo("x&< 2");
    }

    [Test]
    public async Task Serialize_OmitXmlDeclarationFalse_WritesTheDeclaration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = XdmMap
            .Empty.Put(XdmItem.FromString("omit-xml-declaration"), XdmSequence.Create(XdmItem.FromBoolean(false)))
            .ToSequence();

        await Assert
            .That(Text(Delta3Harness.Call("serialize", Root("<a/>"), parameters)))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a/>");
    }

    [Test]
    public async Task Serialize_ParameterElement_IsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"text\"/><output:indent value=\"no\"/></output:serialization-parameters>"
        );

        await Assert.That(Text(Delta3Harness.Call("serialize", Root("<a>t</a>"), parameters))).IsEqualTo("t");
    }

    [Test]
    public async Task Serialize_WithEmptyParameters_UsesTheDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(Delta3Harness.Call("serialize", Root("<a/>"), XdmSequence.Empty))).IsEqualTo("<a/>");
    }

    private const string Xhtml = "http://www.w3.org/1999/xhtml";

    [Test]
    public async Task Serialize_XhtmlMethod_EmptyXhtmlElementsFollowTheMethodRules(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root($"<html xmlns=\"{Xhtml}\"><br/><p/><img src=\"a\"/><x:y xmlns:x=\"urn:u\"/><p>t</p></html>");

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "xhtml")))))
            .IsEqualTo(
                $"<!DOCTYPE html><html xmlns=\"{Xhtml}\"><br /><p></p><img src=\"a\" /><x:y xmlns:x=\"urn:u\"/><p>t</p></html>"
            );
    }

    [Test]
    public async Task Serialize_XhtmlMethod_ElementsOutsideTheXhtmlNamespaceKeepTheXmlForm(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Text(Delta3Harness.Call("serialize", Root("<br><p/></br>"), Params(("method", "xhtml")))))
            .IsEqualTo("<br><p/></br>");
    }

    [Test]
    public async Task Serialize_XhtmlMethod_EscapesAndWritesEveryNodeKind(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a x=\"1&amp;&lt;&quot;\">t&amp;&lt;&gt;<!--c--><?p d?></a>")[0].TryGetNode(out var element);
        var items = XdmSequence.Create([
            XdmItem.FromString("a"),
            XdmItem.FromInteger(1),
            XdmItem.FromNode(in element),
            XdmItem.FromString("<"),
        ]);

        await Assert
            .That(Text(Delta3Harness.Call("serialize", items, Params(("method", "xhtml")))))
            .IsEqualTo("a 1<a x=\"1&amp;&lt;&quot;\">t&amp;&lt;&gt;<!--c--><?p d?></a>&lt;");
    }

    [Test]
    public async Task Serialize_XhtmlMethod_EscapesWhitespaceInAttributesAndCarriageReturnsInText(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root("<a x=\"1&#9;2&#10;3\" y=\"&#13;\">a&#13;&quot;<?p?></a>");

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "xhtml")))))
            .IsEqualTo("<a x=\"1&#9;2&#10;3\" y=\"&#13;\">a&#13;\"<?p?></a>");
    }

    [Test]
    public async Task Serialize_XhtmlMethod_WritesDocumentChildrenAndTheDeclarationOnRequest(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<a><b/></a>"));
        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"xhtml\"/><output:omit-xml-declaration value=\"no\"/></output:serialization-parameters>"
        );

        await Assert
            .That(Text(Delta3Harness.Call("serialize", document, parameters)))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a><b/></a>");
    }

    [Test]
    public async Task Serialize_XhtmlMethod_AttributeNode_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a x=\"1\"/>")[0].TryGetNode(out var element);
        var attribute = Delta3Harness.Nodes(element.FirstAttribute());

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", attribute, Params(("method", "xhtml"))))
            .IsEqualTo("SENR0001");
    }

    [Test]
    public async Task Serialize_HtmlMethod_VoidElementsHaveNoEndTagAndNoSlash(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root("<div><br/><IMG src=\"a\"/><hr></hr><input type=\"text\"/><p/></div>");

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "html")))))
            .IsEqualTo("<div><br><IMG src=\"a\"><hr><input type=\"text\"><p></p></div>");
    }

    [Test]
    public async Task Serialize_HtmlMethod_ElementsAreNeverSelfClosing(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root("<a><b/><c>t</c><x:y xmlns:x=\"urn:u\"/></a>");

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "html")))))
            .IsEqualTo("<a><b></b><c>t</c><x:y xmlns:x=\"urn:u\"></x:y></a>");
    }

    [Test]
    public async Task Serialize_HtmlMethod_XhtmlNamespaceElementsDropPrefixAndDeclaration(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root($"<h:html xmlns:h=\"{Xhtml}\"><h:br/><h:p/></h:html>");

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "html")))))
            .IsEqualTo("<!DOCTYPE html><html><br><p></p></html>");
    }

    [Test]
    public async Task Serialize_HtmlMethod_ScriptAndStyleContentIsRawText(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root(
            "<html><script>if (a &lt; b &amp;&amp; c) {}</script><STYLE>a &gt; b {}</STYLE><p>a &lt; &amp;</p></html>"
        );

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "html")))))
            .IsEqualTo(
                "<!DOCTYPE html><html><script>if (a < b && c) {}</script><STYLE>a > b {}</STYLE><p>a &lt; &amp;</p></html>"
            );
    }

    [Test]
    public async Task Serialize_HtmlMethod_BooleanAttributesAreMinimized(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = Root(
            "<input checked=\"checked\" DISABLED=\"disabled\" readonly=\"yes\" value=\"checked\" title=\"a&lt;b&quot;&amp;\"/>"
        );

        await Assert
            .That(Text(Delta3Harness.Call("serialize", node, Params(("method", "html")))))
            .IsEqualTo("<input checked DISABLED readonly=\"yes\" value=\"checked\" title=\"a<b&quot;&amp;\">");
    }

    [Test]
    public async Task Serialize_HtmlMethod_WritesCommentsAndProcessingInstructionsAndNoDeclaration(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<a><!--c--><?p d?>x</a>"));
        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method value=\"html\"/><output:omit-xml-declaration value=\"no\"/></output:serialization-parameters>"
        );

        await Assert
            .That(Text(Delta3Harness.Call("serialize", document, parameters)))
            .IsEqualTo("<a><!--c--><?p d>x</a>");
    }

    [Test]
    public async Task Serialize_HtmlMethod_WritesAtomicValuesAndEscapesText(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = XdmSequence.Create([XdmItem.FromString("a"), XdmItem.FromInteger(1), XdmItem.FromString("<&\r")]);

        await Assert
            .That(Text(Delta3Harness.Call("serialize", items, Params(("method", "html")))))
            .IsEqualTo("a 1 &lt;&amp;&#13;");
    }

    [Test]
    public async Task Serialize_HtmlMethod_AttributeNode_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a x=\"1\"/>")[0].TryGetNode(out var element);
        var attribute = Delta3Harness.Nodes(element.FirstAttribute());

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", attribute, Params(("method", "html"))))
            .IsEqualTo("SENR0001");
    }

    [Test]
    [Arguments("nonsense")]
    [Arguments("jsonx")]
    public async Task Serialize_UnsupportedMethod_RaisesSesu0013(string method, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), Params(("method", method))))
            .IsEqualTo("SESU0013");
    }

    [Test]
    public async Task Serialize_InvalidParameterValue_RaisesSepm0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), Params(("omit-xml-declaration", "maybe"))))
            .IsEqualTo("SEPM0016");
    }

    [Test]
    [Arguments("<output:cdata-section-elements/>")]
    [Arguments("<output:suppress-indentation/>")]
    [Arguments("<output:cdata-section-elements value=\"zz:e\"/>")]
    [Arguments("<output:suppress-indentation value=\"zz:e\"/>")]
    public async Task Serialize_NameParameterWithoutValueOrWithUnboundPrefix_RaisesSepm0017(
        string parameter,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\">{parameter}</output:serialization-parameters>"
        );

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task Serialize_NameParameterWithUnclosedEqName_IsReadAsLocalName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:cdata-section-elements value=\"Q{{x\"/></output:serialization-parameters>"
        );

        await Assert.That(Text(Delta3Harness.Call("serialize", Root("<a/>"), parameters))).IsEqualTo("<a/>");
    }

    [Test]
    public async Task Serialize_AttributeNode_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a x=\"1\"/>")[0].TryGetNode(out var element);
        var attribute = element.FirstAttribute();

        await Assert.That(Delta3Harness.ErrorOf("serialize", Delta3Harness.Nodes(attribute))).IsEqualTo("SENR0001");
    }

    [Test]
    public async Task Serialize_Map_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.ErrorOf("serialize", XdmMap.Empty.ToSequence())).IsEqualTo("SENR0001");
    }

    [Test]
    public async Task Serialize_ParameterElement_ReadsBooleansAndSkipsVendorChildren(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><x:y xmlns:x=\"http://vendor.example.com/\" value=\"1\"/><output:method value=\"xml\"/><output:omit-xml-declaration value=\"no\"/></output:serialization-parameters>"
        );

        await Assert
            .That(Text(Delta3Harness.Call("serialize", Root("<a/>"), parameters)))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a/>");
    }

    [Test]
    public async Task Serialize_ParameterElementWithContent_RaisesSepm0017(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:use-character-maps><output:character-map character=\"a\" map-string=\"b\"/></output:use-character-maps><output:media-type>a</output:media-type></output:serialization-parameters>"
        );

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task Serialize_ParameterElementWithoutValue_RaisesSepm0017(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:method other=\"x\"/></output:serialization-parameters>"
        );

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SEPM0017");
    }

    [Test]
    [Arguments("<other/>")]
    [Arguments("<output:serialization-parameters xmlns:output=\"http://example.com/other\"/>")]
    public async Task Serialize_ForeignParameterNode_RaisesXpty0004(string xml, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), Root(xml))).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Serialize_StringParameters_RaiseXpty0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), Delta3Harness.Str("method")))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Serialize_MapWithANonStringKey_RaisesSepm0016AndAMethodOfAnotherTypeXpty0004(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = XdmMap.Empty.Put(XdmItem.FromInteger(1), Delta3Harness.Str("x")).ToSequence();
        var method = XdmMap.Empty.Put(XdmItem.FromString("method"), Delta3Harness.Ints(1)).ToSequence();

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), key)).IsEqualTo("SEPM0016");
        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), method)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Serialize_MapWithUnknownKeysAndMultiItemValues_IgnoresThem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = XdmMap
            .Empty.Put(XdmItem.FromString("frobnicate"), Delta3Harness.Str("yes"))
            .Put(XdmItem.FromString("method"), Delta3Harness.Str("text", "xml"))
            .ToSequence();

        await Assert.That(Text(Delta3Harness.Call("serialize", Root("<a/>"), parameters))).IsEqualTo("<a/>");
    }

    [Test]
    public async Task Serialize_MapInsideAnArray_RaisesSenr0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var array = XdmArray.Create([XdmMap.Empty.ToSequence()]).ToItem();

        await Assert.That(Delta3Harness.ErrorOf("serialize", XdmSequence.Create(array))).IsEqualTo("SENR0001");
    }

    [Test]
    public async Task Serialize_LongOutput_GrowsTheBuffer(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = new string('x', 2000);

        await Assert.That(Text(Delta3Harness.Call("serialize", Delta3Harness.Str(text)))).IsEqualTo(text);
    }

    // The document element of the parsed text.
    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }

    private static XdmSequence Params((string Key, string Value) entry) =>
        XdmMap.Empty.Put(XdmItem.FromString(entry.Key), Delta3Harness.Str(entry.Value)).ToSequence();

    private static string Text(XdmSequence result)
    {
        _ = result[0].TryGetString(out var text);
        return text!;
    }
}
