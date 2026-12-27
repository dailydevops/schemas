namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Documents;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Documents;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Documents.DocumentsFixture;

/// <summary>The option map of <c>document()</c> under XSLT 4.0 (#2986, slice 5), called without a schema run.</summary>
public class DocumentOptionsTests
{
    private const string Codes = "file:///schemas/rules/codes.xml";

    private static XdmSequence Options(string key, XdmItem value) =>
        XdmMap.Empty.Put(XdmItem.FromString(key), XdmSequence.Create(value)).ToSequence();

    private static XPathFunction[] Xslt4() => XsltDocumentFunctions.Create(new Uri(DocumentsFixture.SchemaBase), true);

    [Test]
    public async Task Document_WithAnOptionMap_LoadsTheDocument()
    {
        using var context = new XPathEvaluationContext { ResourceResolver = new Resolver().Add(Codes, "<codes/>") };

        var result = Run(
            "document",
            context,
            Xslt4(),
            Sequence(Codes),
            Options("strip-space", XdmItem.FromString("all"))
        );

        await Assert.That(result).IsEqualTo("nodes:1");
    }

    [Test]
    public async Task Document_WithAMapUnderTheOlderBindings_IsXPTY0004()
    {
        using var context = new XPathEvaluationContext { ResourceResolver = new Resolver().Add(Codes, "<codes/>") };

        var result = Run(
            "document",
            context,
            Functions(),
            Sequence(Codes),
            Options("strip-space", XdmItem.FromString("all"))
        );

        await Assert.That(result).IsEqualTo("error:XPTY0004");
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

    private static string RunWith(XdmSequence uris, params XdmSequence[] rest)
    {
        using var context = new XPathEvaluationContext { ResourceResolver = new Resolver().Add(Codes, "<codes/>") };
        XdmSequence[] arguments = [uris, .. rest];

        return Run("document", context, Xslt4(), arguments);
    }

    [Test]
    public async Task Document_WithAnEmptyOptionArgument_LoadsLikeTheOneArgumentForm()
    {
        await Assert.That(RunWith(Sequence(Codes), XdmSequence.Empty)).IsEqualTo("nodes:1");
    }

    [Test]
    public async Task Document_WithABaseUriOption_AsStringOrAnyUri_ResolvesAgainstIt()
    {
        var asString = RunWith(
            Sequence("codes.xml"),
            Map(("base-uri", XdmItem.FromString("file:///schemas/rules/x.xml")))
        );
        var asUri = RunWith(
            Sequence("codes.xml"),
            Map(("base-uri", XdmItem.FromAnyUri("file:///schemas/rules/x.xml")))
        );

        await Assert.That(asString).IsEqualTo("nodes:1");
        await Assert.That(asUri).IsEqualTo("nodes:1");
    }

    [Test]
    public async Task Document_WithASchemaOption_IsAccepted()
    {
        await Assert
            .That(RunWith(Sequence(Codes), Map(("schema", XdmItem.FromString(string.Empty)))))
            .IsEqualTo("nodes:1");
    }

    [Test]
    public async Task Document_WithAnInvalidBaseUriType_IsXPTY0004()
    {
        var result = RunWith(Sequence(Codes), Map(("base-uri", XdmItem.FromInteger(1))));

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Document_WithASecondArgumentThatIsNoMapAndNoNode_IsXPTY0004()
    {
        await Assert.That(RunWith(Sequence(Codes), Sequence("text"))).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Document_WithAUriItemThatIsNoStringAndNoNode_IsXPTY0004()
    {
        var result = RunWith(XdmSequence.Create(XdmItem.FromInteger(1)), Map());

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Document_WithANodeAsUri_ResolvesItsStringValueAgainstTheBaseUriOption()
    {
        var source = NodeWithBase(Codes);
        var result = RunWith(Sequence(source), Map(("base-uri", XdmItem.FromString(Codes))));

        await Assert.That(result).IsEqualTo("nodes:1");
    }

    [Test]
    public async Task Document_WithXIncludeOnADocumentWithoutIncludes_Loads()
    {
        var result = RunWith(Sequence(Codes), Map(("xinclude", XdmItem.FromBoolean(true))));

        await Assert.That(result).IsEqualTo("nodes:1");
    }
}
