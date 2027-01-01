namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The serialization parameters <c>doctype-public</c>, <c>doctype-system</c>, <c>html-version</c>, <c>include-content-type</c>,
/// <c>media-type</c>, and <c>escape-uri-attributes</c> (XSLT and XQuery Serialization 3.1, sections 6 and 7) for the methods
/// html and xhtml as <c>fn:serialize</c> reads them.
/// </summary>
public class SerializeHtmlParametersTests
{
    private const string Xhtml = "http://www.w3.org/1999/xhtml";
    private const string Output = "http://www.w3.org/2010/xslt-xquery-serialization";
    private const string PublicId = "-//W3C//DTD HTML 4.01//EN";
    private const string SystemId = "http://www.w3.org/TR/html4/strict.dtd";

    [Test]
    public async Task Html_DoctypePublicAndSystem_AreWrittenBeforeTheRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("method", Str("html")),
            ("doctype-public", Str(PublicId)),
            ("doctype-system", Str(SystemId))
        );

        await Assert
            .That(Serialize(Root("<html><p>t</p></html>"), parameters))
            .IsEqualTo($"<!DOCTYPE html PUBLIC \"{PublicId}\" \"{SystemId}\"><html><p>t</p></html>");
    }

    [Test]
    public async Task Html_DoctypeSystemAlone_IsWrittenAsSystem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("doctype-system", Str("about:legacy-compat")));

        await Assert
            .That(Serialize(Root("<html/>"), parameters))
            .IsEqualTo("<!DOCTYPE html SYSTEM \"about:legacy-compat\"><html></html>");
    }

    [Test]
    public async Task Html_DoctypePublicAlone_IsWrittenAsPublic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("doctype-public", Str(PublicId)));

        await Assert
            .That(Serialize(Root("<html/>"), parameters))
            .IsEqualTo($"<!DOCTYPE html PUBLIC \"{PublicId}\"><html></html>");
    }

    [Test]
    public async Task Html_DoctypeNeedsOneElementResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("doctype-system", Str("a.dtd")));

        await Assert.That(Serialize(Root("<p>t</p>"), parameters)).StartsWith("<!DOCTYPE html SYSTEM \"a.dtd\"><p>");
        await Assert.That(Serialize(Str("text"), parameters)).IsEqualTo("text");
    }

    [Test]
    public async Task Html_Version5_WritesTheShortDoctypeForAnHtmlRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var explicitFive = Map(("method", Str("html")), ("html-version", Dec("5")));
        var byDefault = Map(("method", Str("html")));

        await Assert.That(Serialize(Root("<html/>"), explicitFive)).IsEqualTo("<!DOCTYPE html><html></html>");
        await Assert.That(Serialize(Root("<HTML/>"), byDefault)).IsEqualTo("<!DOCTYPE html><HTML></HTML>");
        await Assert.That(Serialize(Root("<p/>"), byDefault)).IsEqualTo("<p></p>");
    }

    [Test]
    public async Task Html_Version4_WritesNoDoctypeOfItsOwn(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("html-version", Dec("4.01")));

        await Assert.That(Serialize(Root("<html/>"), parameters)).IsEqualTo("<html></html>");
    }

    [Test]
    public async Task Html_Version_NotADecimal_IsSepm0017OrXpty0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\"><output:method value=\"html\"/>"
                + "<output:html-version value=\"five\"/></output:serialization-parameters>"
        );

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<html/>"), element)).IsEqualTo("SEPM0017");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Root("<html/>"),
                    Map(("method", Str("html")), ("html-version", Str("five")))
                )
            )
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Xhtml_DoctypePublicAndSystem_FollowTheDeclaration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(
            ("method", Str("xhtml")),
            ("omit-xml-declaration", XdmItem.FromBoolean(false)),
            ("doctype-public", Str("-//W3C//DTD XHTML 1.0 Strict//EN")),
            ("doctype-system", Str("http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd"))
        );

        await Assert
            .That(Serialize(Root($"<html xmlns=\"{Xhtml}\"/>"), parameters))
            .IsEqualTo(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
                    + "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" "
                    + "\"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">"
                    + $"<html xmlns=\"{Xhtml}\"></html>"
            );
    }

    [Test]
    public async Task Xhtml_Version5_WritesTheShortDoctypeForAnHtmlRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")));

        await Assert
            .That(Serialize(Root($"<html xmlns=\"{Xhtml}\"/>"), parameters))
            .IsEqualTo($"<!DOCTYPE html><html xmlns=\"{Xhtml}\"></html>");
    }

    [Test]
    public async Task Html_IncludeContentType_Html5_AddsACharsetMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("encoding", Str("ISO-8859-1")));

        await Assert
            .That(Serialize(Root("<html><head><title>t</title></head></html>"), parameters))
            .IsEqualTo("<!DOCTYPE html><html><head><meta charset=\"ISO-8859-1\"><title>t</title></head></html>");
    }

    [Test]
    public async Task Html_IncludeContentType_Html4_AddsAnHttpEquivMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("html-version", Dec("4.01")));

        await Assert
            .That(Serialize(Root("<html><head/></html>"), parameters))
            .IsEqualTo(
                "<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"></head></html>"
            );
    }

    [Test]
    public async Task Html_MediaType_IsWrittenInTheMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("html-version", Dec("4")), ("media-type", Str("text/x-custom")));

        await Assert
            .That(Serialize(Root("<head/>"), parameters))
            .IsEqualTo("<head><meta http-equiv=\"Content-Type\" content=\"text/x-custom; charset=UTF-8\"></head>");
    }

    [Test]
    public async Task Html_IncludeContentTypeNo_AddsNoMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("include-content-type", XdmItem.FromBoolean(false)));

        await Assert.That(Serialize(Root("<head/>"), parameters)).IsEqualTo("<head></head>");
    }

    [Test]
    public async Task Html_IncludeContentType_ReplacesAnExistingContentTypeMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("html-version", Dec("4")));
        var items = Root(
            "<head><meta HTTP-EQUIV=\"content-type\" content=\"text/plain\"/><meta name=\"a\" content=\"b\"/></head>"
        );

        await Assert
            .That(Serialize(items, parameters))
            .IsEqualTo(
                "<head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\">"
                    + "<meta name=\"a\" content=\"b\"></head>"
            );
    }

    [Test]
    public async Task Html_IncludeContentTypeNo_KeepsAnExistingContentTypeMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("include-content-type", XdmItem.FromBoolean(false)));
        var items = Root("<head><meta http-equiv=\"Content-Type\" content=\"text/plain\"/></head>");

        await Assert
            .That(Serialize(items, parameters))
            .IsEqualTo("<head><meta http-equiv=\"Content-Type\" content=\"text/plain\"></head>");
    }

    [Test]
    public async Task Html_IncludeContentType_ElementOutsideHtmlNamespacesGetsNoMeta(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")));

        await Assert
            .That(Serialize(Root("<x:head xmlns:x=\"urn:x\"/>"), parameters))
            .IsEqualTo("<x:head xmlns:x=\"urn:x\"></x:head>");
    }

    [Test]
    public async Task Xhtml_IncludeContentType_Version5_AddsACharsetMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")));

        await Assert
            .That(Serialize(Root($"<head xmlns=\"{Xhtml}\"><title>t</title></head>"), parameters))
            .IsEqualTo($"<head xmlns=\"{Xhtml}\"><meta charset=\"UTF-8\" /><title>t</title></head>");
    }

    [Test]
    public async Task Xhtml_IncludeContentType_Html4_UsesTheXhtmlMediaType(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")), ("html-version", Dec("4")));

        await Assert
            .That(Serialize(Root($"<h:head xmlns:h=\"{Xhtml}\"/>"), parameters))
            .IsEqualTo(
                $"<h:head xmlns:h=\"{Xhtml}\"><h:meta http-equiv=\"Content-Type\" "
                    + "content=\"application/xhtml+xml; charset=UTF-8\" /></h:head>"
            );
    }

    [Test]
    public async Task Xhtml_IncludeContentType_HeadOutsideTheXhtmlNamespace_GetsNoMeta(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")));

        await Assert.That(Serialize(Root("<head/>"), parameters)).IsEqualTo("<head/>");
    }

    [Test]
    public async Task Xhtml_IncludeContentTypeNo_AddsNoMeta(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")), ("include-content-type", XdmItem.FromBoolean(false)));

        await Assert
            .That(Serialize(Root($"<head xmlns=\"{Xhtml}\"/>"), parameters))
            .IsEqualTo($"<head xmlns=\"{Xhtml}\"></head>");
    }

    [Test]
    public async Task Html_EscapeUriAttributes_EscapesUriValues(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")));
        var items = Root(
            "<p><a href=\"/caf\u00e9 \u20ac?q=1&amp;r=2\" title=\"caf\u00e9\">x</a><img src=\"\u00e9.png\"/></p>"
        );

        await Assert
            .That(Serialize(items, parameters))
            .IsEqualTo(
                "<p><a href=\"/caf%C3%A9 %E2%82%AC?q=1&amp;r=2\" title=\"caf\u00e9\">x</a><img src=\"%C3%A9.png\"></p>"
            );
    }

    [Test]
    public async Task Html_EscapeUriAttributesNo_LeavesUriValues(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("escape-uri-attributes", XdmItem.FromBoolean(false)));

        await Assert.That(Serialize(Root("<a href=\"\u00e9\"/>"), parameters)).IsEqualTo("<a href=\"\u00e9\"></a>");
    }

    [Test]
    public async Task Html_EscapeUriAttributes_OtherElementsAreUntouched(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")));

        await Assert.That(Serialize(Root("<p href=\"\u00e9\"/>"), parameters)).IsEqualTo("<p href=\"\u00e9\"></p>");
    }

    [Test]
    public async Task Xhtml_EscapeUriAttributes_AppliesToXhtmlNamespaceElements(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")));
        var inNamespace = Root($"<a xmlns=\"{Xhtml}\" href=\"\u00e9\"/>");
        var outside = Root("<a href=\"\u00e9\"/>");

        await Assert.That(Serialize(inNamespace, parameters)).IsEqualTo($"<a xmlns=\"{Xhtml}\" href=\"%C3%A9\"></a>");
        await Assert.That(Serialize(outside, parameters)).IsEqualTo("<a href=\"\u00e9\"/>");
    }

    [Test]
    public async Task Xhtml_EscapeUriAttributesNo_LeavesUriValues(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")), ("escape-uri-attributes", XdmItem.FromBoolean(false)));

        await Assert
            .That(Serialize(Root($"<a xmlns=\"{Xhtml}\" href=\"\u00e9\"/>"), parameters))
            .IsEqualTo($"<a xmlns=\"{Xhtml}\" href=\"\u00e9\"></a>");
    }

    [Test]
    public async Task Parameters_FromAnElement_AreRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\"><output:method value=\"html\"/>"
                + "<output:html-version value=\"4.01\"/><output:include-content-type value=\"no\"/>"
                + "<output:escape-uri-attributes value=\"no\"/><output:media-type value=\"text/x\"/>"
                + "</output:serialization-parameters>"
        );

        await Assert
            .That(Serialize(Root("<head><a href=\"\u00e9\"/></head>"), element))
            .IsEqualTo("<head><a href=\"\u00e9\"></a></head>");
    }

    [Test]
    public async Task Parameters_InvalidBoolean_IsRejected(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\"><output:method value=\"html\"/>"
                + "<output:include-content-type value=\"maybe\"/></output:serialization-parameters>"
        );

        await Assert.That(Delta3Harness.ErrorOf("serialize", Root("<head/>"), element)).IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task Parameters_EmptySequence_StandsForTheDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap
            .Empty.Put(XdmItem.FromString("method"), Single("html"))
            .Put(XdmItem.FromString("html-version"), XdmSequence.Empty)
            .Put(XdmItem.FromString("include-content-type"), XdmSequence.Empty)
            .Put(XdmItem.FromString("escape-uri-attributes"), XdmSequence.Empty)
            .Put(XdmItem.FromString("media-type"), XdmSequence.Empty);

        await Assert
            .That(Serialize(Root("<head><a href=\"\u00e9\"/></head>"), map.ToSequence()))
            .IsEqualTo("<head><meta charset=\"UTF-8\"><a href=\"%C3%A9\"></a></head>");
    }

    [Test]
    public async Task Html_ReplacedMeta_DropsItsWholeContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("html-version", Dec("4")));
        var items = Root(
            "<head><meta http-equiv=\"Content-Type\" content=\"x\" xmlns:u=\"urn:u\" u:a=\"b\"><i>t</i><!--c--><?p d?></meta><title/></head>"
        );

        await Assert
            .That(Serialize(items, parameters))
            .IsEqualTo(
                "<head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><title></title></head>"
            );
    }

    [Test]
    public async Task Html_KeptMeta_KeepsNamespacesAndAttributes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")), ("include-content-type", XdmItem.FromBoolean(true)));
        var items = Root("<head><meta xmlns:u=\"urn:u\" u:a=\"b\" name=\"n\" content=\"c\"/></head>");

        await Assert
            .That(Serialize(items, parameters))
            .IsEqualTo(
                "<head><meta charset=\"UTF-8\"><meta xmlns:u=\"urn:u\" u:a=\"b\" name=\"n\" content=\"c\"></head>"
            );
    }

    [Test]
    public async Task Html_CommentsInstructionsAndTextInTheHead_AreKept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")));

        await Assert
            .That(Serialize(Root("<head><!--c--><?p d?>t</head>"), parameters))
            .IsEqualTo("<head><meta charset=\"UTF-8\"><!--c--><?p d>t</head>");
    }

    [Test]
    public async Task Html_UriAttribute_WithPrefixOrOnUnlistedElement_IsNotEscaped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("html")));
        var items = Root("<a xmlns:u=\"urn:u\" u:href=\"\u00e9\" id=\"\u00e9\" href=\"\u00e9\"/>");

        await Assert
            .That(Serialize(items, parameters))
            .IsEqualTo("<a xmlns:u=\"urn:u\" u:href=\"\u00e9\" id=\"\u00e9\" href=\"%C3%A9\"></a>");
    }

    [Test]
    public async Task Html_Version_AsAnIntegerOrDouble_IsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Serialize(Root("<html/>"), Map(("method", Str("html")), ("html-version", XdmItem.FromInteger(5)))))
            .IsEqualTo("<!DOCTYPE html><html></html>");
        await Assert
            .That(Serialize(Root("<html/>"), Map(("method", Str("html")), ("html-version", XdmItem.FromInteger(4)))))
            .IsEqualTo("<html></html>");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Root("<html/>"),
                    Map(("method", Str("html")), ("html-version", XdmItem.FromDouble(5)))
                )
            )
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Xhtml_Doctype_PublicAloneIsIgnored_AndPrefixedRootIsRecognized(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var publicOnly = Map(("method", Str("xhtml")), ("doctype-public", Str("pub")));
        var plain = Map(("method", Str("xhtml")));

        await Assert.That(Serialize(Root("<p/>"), publicOnly)).IsEqualTo("<p/>");
        await Assert
            .That(Serialize(Root($"<h:html xmlns:h=\"{Xhtml}\"/>"), plain))
            .IsEqualTo($"<!DOCTYPE html><h:html xmlns:h=\"{Xhtml}\"></h:html>");
    }

    [Test]
    public async Task Xhtml_Doctype_UsesTheRootNameAndSystemIdentifier(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")), ("doctype-system", Str("a.dtd")));

        await Assert.That(Serialize(Root("<doc/>"), parameters)).IsEqualTo("<!DOCTYPE doc SYSTEM \"a.dtd\"><doc/>");
    }

    [Test]
    public async Task Xhtml_Indent_PlacesTheMetaOnItsOwnLine(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Map(("method", Str("xhtml")), ("indent", XdmItem.FromBoolean(true)));

        await Assert
            .That(Serialize(Root($"<head xmlns=\"{Xhtml}\"><title/></head>"), parameters))
            .Contains("<meta charset=\"UTF-8\" />");
    }

    [Test]
    public async Task Html_MediaTypeAndVersionFromAnElement_AreRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\"><output:method value=\"html\"/>"
                + "<output:html-version value=\"4\"/><output:media-type value=\"text/x\"/>"
                + "</output:serialization-parameters>"
        );

        await Assert
            .That(Serialize(Root("<head/>"), element))
            .IsEqualTo("<head><meta http-equiv=\"Content-Type\" content=\"text/x; charset=UTF-8\"></head>");
    }

    private static XdmSequence Single(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmItem Dec(string value) => XdmItem.FromDecimal(XsdDecimal.Parse(value.AsSpan()).Value);

    private static XdmItem Str(string value) => XdmItem.FromString(value);

    private static string Serialize(XdmSequence items, XdmSequence parameters)
    {
        _ = Delta3Harness.Call("serialize", items, parameters)[0].TryGetString(out var text);
        return text!;
    }

    private static string Serialize(XdmItem item, XdmSequence parameters) =>
        Serialize(XdmSequence.Create(item), parameters);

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
