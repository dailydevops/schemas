namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The named <c>xsl:output</c> declarations, <c>xsl:character-map</c> application, and the declarations of included and imported
/// modules for the results of <c>fn:transform</c> (#33, XSLT 3.0 section 26): selected by the <c>format</c> and
/// <c>use-character-maps</c> attributes of <c>xsl:result-document</c>, applied for the delivery format <c>serialized</c>.
/// </summary>
public class XsltNamedOutputTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static string Stylesheet(string body, string attributes = "") =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:my=\"urn:my\" exclude-result-prefixes=\"my\" {attributes}>{body}</xsl:stylesheet>";

    private static string Doc(string attributes, string content = "<out>a-b*c</out>") =>
        $"<xsl:template match=\"/\"><xsl:result-document href=\"o\" {attributes}>{content}</xsl:result-document></xsl:template>";

    private static string Run(string stylesheet, string key = BaseUri + "o", XdmItem? parameters = null)
    {
        var entries = XdmMap
            .Empty.Put(Text("stylesheet-node"), XdmSequence.Create(Node(stylesheet)))
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        if (parameters is { } extra)
        {
            entries = entries.Put(Text("serialization-params"), XdmSequence.Create(extra));
        }

        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(entries.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text(key), out var value);
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    private static string RunModules(string mainBody, string moduleBody, string mainAttributes = "")
    {
        var resolver = new InMemoryResourceResolver()
            .Add("urn:test:main.xsl", Encoding.UTF8.GetBytes(Stylesheet(mainBody, mainAttributes)))
            .Add("urn:test:mod.xsl", Encoding.UTF8.GetBytes(Stylesheet(moduleBody)));
        using var context = new XPathEvaluationContext { ResourceResolver = new Adapter(resolver) };
        var options = XdmMap
            .Empty.Put(Text("stylesheet-location"), XdmSequence.Create(Text("urn:test:main.xsl")))
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        var result = new XsltStylesheetRunner().Transform(options.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text(BaseUri + "o"), out var value);
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    private static string Failure(Func<string> action)
    {
        try
        {
            _ = action();
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code + " " + failure.Message;
        }
    }

    private const string Map1 =
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"(h)\"/><xsl:output-character character=\"*\" string=\"(s)\"/></xsl:character-map>";

    [Test]
    public async Task Format_SelectsTheNamedOutputDefinition()
    {
        const string body = "<xsl:output name=\"n\" omit-xml-declaration=\"yes\" method=\"xml\"/>";

        await Assert.That(Run(Stylesheet(body + Doc("format=\"n\"")))).IsEqualTo("<out>a-b*c</out>");
        await Assert.That(Run(Stylesheet(body + Doc("")))).StartsWith("<?xml");
    }

    [Test]
    public async Task Format_NamedMethodTextIsApplied() =>
        await Assert
            .That(Run(Stylesheet("<xsl:output name=\"t\" method=\"text\"/>" + Doc("format=\"t\"", "<out>x</out>"))))
            .IsEqualTo("x");

    [Test]
    [Arguments("{'n'}")]
    [Arguments("my:n")]
    [Arguments("Q{{urn:my}}n")]
    public async Task Format_AcceptsAvtPrefixedNameAndEqName(string format)
    {
        var body = $"<xsl:output name=\"my:n\" omit-xml-declaration=\"yes\"/>{Doc($"format=\"{format}\"")}";
        if (format == "{'n'}")
        {
            body = "<xsl:output name=\"n\" omit-xml-declaration=\"yes\"/>" + Doc("format=\"{'n'}\"");
        }

        await Assert.That(Run(Stylesheet(body))).IsEqualTo("<out>a-b*c</out>");
    }

    [Test]
    public async Task Format_UnknownNameIsXtde1460()
    {
        var failure = Failure(() => Run(Stylesheet("<xsl:output name=\"n\"/>" + Doc("format=\"other\""))));

        await Assert.That(failure).Contains("XTDE1460");
    }

    [Test]
    public async Task Format_InvalidNameIsXtde1460()
    {
        var failure = Failure(() => Run(Stylesheet(Doc("format=\"1x\""))));

        await Assert.That(failure).Contains("XTDE1460");
    }

    [Test]
    public async Task NamedOutput_DoesNotChangeTheUnnamedDefinition() =>
        await Assert
            .That(Run(Stylesheet("<xsl:output name=\"n\" omit-xml-declaration=\"yes\"/>" + Doc(""))))
            .StartsWith("<?xml");

    [Test]
    public async Task NamedOutput_UseCharacterMapsIsApplied() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        Map1
                            + "<xsl:output name=\"n\" omit-xml-declaration=\"yes\" use-character-maps=\"m\"/>"
                            + Doc("format=\"n\"")
                    )
                )
            )
            .IsEqualTo("<out>a(h)b(s)c</out>");

    [Test]
    public async Task NamedOutput_CharacterMapIsNotAppliedToTheUnnamedResult() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        Map1 + "<xsl:output name=\"n\" use-character-maps=\"m\"/>" + Doc("omit-xml-declaration=\"yes\"")
                    )
                )
            )
            .IsEqualTo("<out>a-b*c</out>");

    [Test]
    public async Task ResultDocument_UseCharacterMapsIsApplied() =>
        await Assert
            .That(Run(Stylesheet(Map1 + Doc("omit-xml-declaration=\"yes\" use-character-maps=\"m\""))))
            .IsEqualTo("<out>a(h)b(s)c</out>");

    [Test]
    public async Task ResultDocument_CharacterMapsSupplementAndTakePrecedenceOverTheDefinition()
    {
        const string maps =
            Map1
            + "<xsl:character-map name=\"o\"><xsl:output-character character=\"*\" string=\"(star)\"/></xsl:character-map>";
        var text = Run(
            Stylesheet(
                maps
                    + "<xsl:output name=\"n\" omit-xml-declaration=\"yes\" use-character-maps=\"m\"/>"
                    + Doc("format=\"n\" use-character-maps=\"o\"")
            )
        );

        await Assert.That(text).IsEqualTo("<out>a(h)b(star)c</out>");
    }

    [Test]
    public async Task ResultDocument_UnknownCharacterMapIsXtse1590()
    {
        var failure = Failure(() => Run(Stylesheet(Doc("use-character-maps=\"nope\""))));

        await Assert.That(failure).Contains("XTSE1590");
    }

    [Test]
    public async Task SerializationParams_OverrideTheNamedDefinition()
    {
        var parameters = XdmMap
            .Empty.Put(Text("omit-xml-declaration"), XdmSequence.Create(XdmItem.FromBoolean(false)))
            .ToSequence()[0];
        var text = Run(
            Stylesheet("<xsl:output name=\"n\" omit-xml-declaration=\"yes\"/>" + Doc("format=\"n\"")),
            parameters: parameters
        );

        await Assert.That(text).StartsWith("<?xml");
    }

    [Test]
    public async Task CharacterMap_LaterReferenceWinsAndTheOwnCharactersWin()
    {
        const string maps =
            "<xsl:character-map name=\"a\"><xsl:output-character character=\"-\" string=\"(a)\"/></xsl:character-map>"
            + "<xsl:character-map name=\"b\"><xsl:output-character character=\"-\" string=\"(b)\"/><xsl:output-character character=\"*\" string=\"(b*)\"/></xsl:character-map>"
            + "<xsl:character-map name=\"c\" use-character-maps=\"a b\"><xsl:output-character character=\"*\" string=\"(c*)\"/></xsl:character-map>";

        var text = Run(Stylesheet(maps + Doc("omit-xml-declaration=\"yes\" use-character-maps=\"c\"")));

        await Assert.That(text).IsEqualTo("<out>a(b)b(c*)c</out>");
    }

    [Test]
    public async Task CharacterMap_ReferencedTwiceIsConsideredAgainInOrder()
    {
        const string maps =
            "<xsl:character-map name=\"a\"><xsl:output-character character=\"-\" string=\"(a)\"/></xsl:character-map>"
            + "<xsl:character-map name=\"b\"><xsl:output-character character=\"-\" string=\"(b)\"/></xsl:character-map>";

        var text = Run(Stylesheet(maps + Doc("omit-xml-declaration=\"yes\" use-character-maps=\"a b a\"")));

        await Assert.That(text).IsEqualTo("<out>a(a)b*c</out>");
    }

    [Test]
    public async Task CharacterMap_CircularReferenceIsXtse1600()
    {
        const string maps =
            "<xsl:character-map name=\"a\" use-character-maps=\"b\"/><xsl:character-map name=\"b\" use-character-maps=\"a\"/>";

        var failure = Failure(() => Run(Stylesheet(maps + "<xsl:output use-character-maps=\"a\"/>" + Doc(""))));

        await Assert.That(failure).Contains("XTSE1600");
    }

    [Test]
    public async Task CharacterMap_SelfReferenceIsXtse1600()
    {
        var failure = Failure(() =>
            Run(Stylesheet("<xsl:character-map name=\"a\" use-character-maps=\"a\"/>" + Doc("")))
        );

        await Assert.That(failure).Contains("XTSE1600");
    }

    [Test]
    public async Task CharacterMap_UndeclaredReferenceIsXtse1590()
    {
        var failure = Failure(() => Run(Stylesheet("<xsl:output use-character-maps=\"nope\"/>" + Doc(""))));

        await Assert.That(failure).Contains("XTSE1590");
    }

    [Test]
    public async Task CharacterMap_SameNameAndPrecedenceIsXtse1580()
    {
        const string maps =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"1\"/></xsl:character-map>"
            + "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"2\"/></xsl:character-map>";

        var failure = Failure(() => Run(Stylesheet(maps + "<xsl:output use-character-maps=\"m\"/>" + Doc(""))));

        await Assert.That(failure).Contains("XTSE1580");
    }

    [Test]
    public async Task Output_ConflictingValuesAtTheSamePrecedenceAreXtse1560()
    {
        var failure = Failure(() =>
            Run(Stylesheet("<xsl:output indent=\"yes\"/><xsl:output indent=\"no\"/>" + Doc("")))
        );

        await Assert.That(failure).Contains("XTSE1560");
    }

    [Test]
    public async Task Output_EqualValuesAndDifferentAttributesAreMerged()
    {
        const string body =
            "<xsl:output omit-xml-declaration=\"yes\"/><xsl:output omit-xml-declaration=\"yes\" cdata-section-elements=\"out\"/>";

        await Assert.That(Run(Stylesheet(body + Doc("", "<out>t</out>")))).IsEqualTo("<out><![CDATA[t]]></out>");
    }

    [Test]
    public async Task Output_CharacterMapsOfSeveralDeclarationsAreCombinedInOrder()
    {
        const string maps =
            "<xsl:character-map name=\"a\"><xsl:output-character character=\"-\" string=\"(a)\"/></xsl:character-map>"
            + "<xsl:character-map name=\"b\"><xsl:output-character character=\"-\" string=\"(b)\"/><xsl:output-character character=\"*\" string=\"(b*)\"/></xsl:character-map>";
        const string body =
            "<xsl:output omit-xml-declaration=\"yes\" use-character-maps=\"b\"/><xsl:output use-character-maps=\"a\"/>";

        await Assert.That(Run(Stylesheet(maps + body + Doc("")))).IsEqualTo("<out>a(a)b(b*)c</out>");
    }

    [Test]
    public async Task IncludedModule_OutputAndCharacterMapAreApplied()
    {
        var module =
            Map1
            + "<xsl:output omit-xml-declaration=\"yes\" use-character-maps=\"m\"/><xsl:output name=\"n\" method=\"text\"/>";
        var main = "<xsl:include href=\"urn:test:mod.xsl\"/>" + Doc("");

        await Assert.That(RunModules(main, module)).IsEqualTo("<out>a(h)b(s)c</out>");
        await Assert
            .That(RunModules("<xsl:include href=\"urn:test:mod.xsl\"/>" + Doc("format=\"n\""), module))
            .IsEqualTo("a-b*c");
    }

    [Test]
    public async Task ImportedModule_HasLowerPrecedenceThanThePrincipalModule()
    {
        var module =
            "<xsl:output indent=\"no\" omit-xml-declaration=\"yes\"/>"
            + Map1
            + "<xsl:output use-character-maps=\"m\"/>";
        var main = "<xsl:import href=\"urn:test:mod.xsl\"/><xsl:output omit-xml-declaration=\"no\"/>" + Doc("");

        var text = RunModules(main, module);

        await Assert.That(text).StartsWith("<?xml").And.Contains("<out>a(h)b(s)c</out>");
    }

    [Test]
    public async Task ImportedModule_ConflictWithAHigherPrecedenceDeclarationIsNotAnError()
    {
        var module = "<xsl:output indent=\"yes\"/>";
        var main =
            "<xsl:import href=\"urn:test:mod.xsl\"/><xsl:output indent=\"no\" omit-xml-declaration=\"yes\"/>" + Doc("");

        await Assert.That(RunModules(main, module)).IsEqualTo("<out>a-b*c</out>");
    }

    [Test]
    public async Task ImportedModule_CharacterMapOfHigherPrecedenceReplacesTheImportedOne()
    {
        var module =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"(imp)\"/></xsl:character-map>";
        var main =
            "<xsl:import href=\"urn:test:mod.xsl\"/><xsl:character-map name=\"m\"><xsl:output-character character=\"*\" string=\"(own)\"/></xsl:character-map>"
            + "<xsl:output omit-xml-declaration=\"yes\" use-character-maps=\"m\"/>"
            + Doc("");

        await Assert.That(RunModules(main, module)).IsEqualTo("<out>a-b(own)c</out>");
    }

    [Test]
    public async Task NotSerialized_DeclarationsDoNotChangeTheDocument()
    {
        var entries = XdmMap
            .Empty.Put(
                Text("stylesheet-node"),
                XdmSequence.Create(
                    Node(
                        Stylesheet(
                            Map1
                                + "<xsl:output use-character-maps=\"m\"/>"
                                + "<xsl:template match=\"/\"><out>a-b</out></xsl:template>"
                        )
                    )
                )
            )
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")));
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(entries.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text("output"), out var output);
        _ = output[0].TryGetNode(out var document);

        await Assert.That(document.StringValue()).IsEqualTo("a-b");
    }

    private sealed class Adapter(NetEvolve.Schemas.Resources.IResourceResolver inner) : IXPathResourceResolver
    {
        public NetEvolve.Schemas.Resources.ResourceResult Resolve(
            in NetEvolve.Schemas.Resources.ResourceRequest request,
            System.Threading.CancellationToken cancellationToken
        ) => inner.Resolve(in request, cancellationToken);
    }
}
