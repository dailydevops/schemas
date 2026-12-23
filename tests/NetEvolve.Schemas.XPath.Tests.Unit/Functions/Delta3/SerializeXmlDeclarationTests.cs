namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The serialization parameters <c>version</c>, <c>standalone</c>, <c>doctype-public</c>, and <c>doctype-system</c> of the xml method
/// (XSLT and XQuery Serialization 3.1, sections 3 and 6) as <c>fn:serialize</c> reads them from a map or an element.
/// </summary>
public class SerializeXmlDeclarationTests
{
    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";

    [Test]
    public async Task Version_IsWrittenInTheDeclaration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("version", XdmItem.FromString("1.1"))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo("<?xml version=\"1.1\" encoding=\"UTF-8\"?><a/>");
    }

    [Test]
    [Arguments(true, "yes")]
    [Arguments(false, "no")]
    public async Task Standalone_Boolean_IsWrittenInTheDeclaration(
        bool value,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("standalone", XdmItem.FromBoolean(value))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo($"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"{expected}\"?><a/>");
    }

    [Test]
    public async Task Standalone_Omit_LeavesTheAttributeOut(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("standalone", XdmItem.FromString("omit"))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a/>");
    }

    [Test]
    public async Task Standalone_WithoutDeclaration_IsNotWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("standalone", XdmItem.FromBoolean(true)), ("version", XdmItem.FromString("1.1")));

        await Assert.That(Serialize(Root("<a/>"), parameters)).IsEqualTo("<a/>");
    }

    [Test]
    public async Task DoctypeSystem_WritesTheDoctypeBeforeTheRootElement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("doctype-system", XdmItem.FromString("a.dtd")));

        await Assert
            .That(Serialize(Root("<a><b/></a>"), parameters))
            .IsEqualTo("<!DOCTYPE a SYSTEM \"a.dtd\"><a><b/></a>");
    }

    [Test]
    public async Task DoctypePublicAndSystem_WriteThePublicForm(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("doctype-public", XdmItem.FromString("-//X//DTD A//EN")),
            ("doctype-system", XdmItem.FromString("a.dtd"))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo("<!DOCTYPE a PUBLIC \"-//X//DTD A//EN\" \"a.dtd\"><a/>");
    }

    [Test]
    public async Task DoctypePublic_WithoutSystem_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("doctype-public", XdmItem.FromString("-//X//DTD A//EN")));

        await Assert.That(Serialize(Root("<a/>"), parameters)).IsEqualTo("<a/>");
    }

    [Test]
    public async Task Doctype_FollowsTheDeclaration_AndUsesTheQualifiedRootName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("doctype-system", XdmItem.FromString("a.dtd"))
        );

        await Assert
            .That(Serialize(Root("<p:a xmlns:p=\"urn:p\"/>"), parameters))
            .IsEqualTo(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><!DOCTYPE p:a SYSTEM \"a.dtd\"><p:a xmlns:p=\"urn:p\"/>"
            );
    }

    [Test]
    public async Task DoctypeSystem_WithAQuote_UsesApostrophes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("doctype-system", XdmItem.FromString("a\"b.dtd")));

        await Assert.That(Serialize(Root("<a/>"), parameters)).IsEqualTo("<!DOCTYPE a SYSTEM 'a\"b.dtd'><a/>");
    }

    [Test]
    public async Task Doctype_OfADocumentNode_UsesItsElementChild(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<a/>"));
        var parameters = Map(("doctype-system", XdmItem.FromString("a.dtd")));

        await Assert.That(Serialize(document, parameters)).IsEqualTo("<!DOCTYPE a SYSTEM \"a.dtd\"><a/>");
    }

    [Test]
    public async Task Doctype_OfTwoItems_IsNotWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Root("<a/>")[0].TryGetNode(out var first);
        _ = Root("<b/>")[0].TryGetNode(out var second);
        var items = XdmSequence.Create([XdmItem.FromNode(in first), XdmItem.FromNode(in second)]);
        var parameters = Map(("doctype-system", XdmItem.FromString("a.dtd")));

        await Assert.That(Serialize(items, parameters)).IsEqualTo("<a/><b/>");
    }

    [Test]
    public async Task Doctype_OfTheTextMethod_IsNotWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", XdmItem.FromString("text")), ("doctype-system", XdmItem.FromString("a.dtd")));

        await Assert.That(Serialize(Root("<a>t</a>"), parameters)).IsEqualTo("t");
    }

    [Test]
    public async Task ParameterElement_IsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:omit-xml-declaration value=\"no\"/><output:version value=\"1.1\"/><output:standalone value=\"yes\"/><output:doctype-system value=\"a.dtd\"/></output:serialization-parameters>"
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo(
                "<?xml version=\"1.1\" encoding=\"UTF-8\" standalone=\"yes\"?><!DOCTYPE a SYSTEM \"a.dtd\"><a/>"
            );
    }

    [Test]
    public async Task Version_WithTwoItems_IsATypeError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = XdmMap
            .Empty.Put(
                XdmItem.FromString("version"),
                XdmSequence.Create([XdmItem.FromString("1.0"), XdmItem.FromString("1.1")])
            )
            .ToSequence();

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("yes", " standalone=\"yes\"")]
    [Arguments("no", " standalone=\"no\"")]
    public async Task Standalone_String_IsRead(string value, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("standalone", XdmItem.FromString(value))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .IsEqualTo($"<?xml version=\"1.0\" encoding=\"UTF-8\"{expected}?><a/>");
    }

    [Test]
    public async Task Standalone_InvalidString_IsInvalid(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("standalone", XdmItem.FromString("maybe")));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task Standalone_Integer_IsATypeError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("standalone", XdmItem.FromInteger(1)));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Version_Integer_IsATypeError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("version", XdmItem.FromInteger(1)));

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task EmptyValues_StandForTheDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = XdmMap
            .Empty.Put(XdmItem.FromString("version"), XdmSequence.Empty)
            .Put(XdmItem.FromString("standalone"), XdmSequence.Empty)
            .Put(XdmItem.FromString("doctype-system"), XdmSequence.Empty)
            .Put(XdmItem.FromString("doctype-public"), XdmSequence.Empty)
            .ToSequence();

        await Assert.That(Serialize(Root("<a/>"), parameters)).IsEqualTo("<a/>");
    }

    [Test]
    public async Task Xhtml_WritesVersionAndStandalone(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("method", XdmItem.FromString("xhtml")),
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("version", XdmItem.FromString("1.1")),
            ("standalone", XdmItem.FromBoolean(false))
        );

        await Assert
            .That(Serialize(Root("<a/>"), parameters))
            .StartsWith("<?xml version=\"1.1\" encoding=\"UTF-8\" standalone=\"no\"?>");
    }

    [Test]
    public async Task Doctype_OfADocumentWithTextOrTwoElements_IsNotWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("doctype-system", XdmItem.FromString("a.dtd")));
        var withComment = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<!--c--><a/>"));

        await Assert.That(Serialize(withComment, parameters)).IsEqualTo("<!DOCTYPE a SYSTEM \"a.dtd\"><!--c--><a/>");

        var text = XdmSequence.Create([XdmItem.FromString("t")]);

        await Assert.That(Serialize(text, parameters)).IsEqualTo("t");
    }

    [Test]
    public async Task Doctype_OfACommentNode_IsNotWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("doctype-system", XdmItem.FromString("a.dtd")));
        var document = Delta3Harness.Call("parse-xml", Delta3Harness.Str("<a><!--c--></a>"));
        _ = document[0].TryGetNode(out var root);
        var comment = Delta3Harness.Nodes(Delta3Harness.Child(Delta3Harness.Child(root, 0), 0));

        await Assert.That(Serialize(comment, parameters)).IsEqualTo("<!--c-->");
    }

    [Test]
    public async Task ParameterElement_WithoutAValue_IsInvalid(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:version/></output:serialization-parameters>"
        );

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<a/>"), parameters)).IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task ParameterElement_StandaloneOmit_AndDoctypePublic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Root(
            $"<output:serialization-parameters xmlns:output=\"{OutputNamespace}\"><output:standalone value=\"omit\"/><output:doctype-public value=\"p\"/><output:doctype-system value=\"s\"/></output:serialization-parameters>"
        );

        await Assert.That(Serialize(Root("<a/>"), parameters)).IsEqualTo("<!DOCTYPE a PUBLIC \"p\" \"s\"><a/>");
    }

    private static string Serialize(XdmSequence items, XdmSequence parameters)
    {
        _ = Delta3Harness.Call("serialize", items, parameters)[0].TryGetString(out var text);
        return text!;
    }

    private static XdmSequence Map(params (string Key, XdmItem Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), XdmSequence.Create(value));
        }

        return map.ToSequence();
    }

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }
}
