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
}
