namespace NetEvolve.Schemas.XPath.Tests.Unit.Context;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary>The number of resolver requests of a context is a per-context setting; the default is 16 and the value stays through reset.</summary>
public class MaxExternalResourcesTests
{
    private const string Doc = "<r/>";

    private static DocumentsHarness.FakeResolver ResolverWith(int count)
    {
        var resolver = new DocumentsHarness.FakeResolver();
        for (var i = 0; i < count; i++)
        {
            _ = resolver.Add($"http://example.com/d{i}.xml", Doc);
        }

        return resolver;
    }

    [Test]
    public async Task MaxExternalResources_ByDefault_Is16()
    {
        using var context = new XPathEvaluationContext();

        await Assert.That(context.MaxExternalResources).IsEqualTo(16);
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(int.MinValue)]
    public async Task MaxExternalResources_BelowOne_IsRejected(int value)
    {
        using var context = new XPathEvaluationContext();

        await Assert.That(() => context.MaxExternalResources = value).Throws<ArgumentOutOfRangeException>();
        await Assert.That(context.MaxExternalResources).IsEqualTo(16);
    }

    [Test]
    public async Task MaxExternalResources_One_AllowsExactlyOneRequest()
    {
        var resolver = ResolverWith(2);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, MaxExternalResources = 1 };

        await Assert.That(DocumentsHarness.Run("doc('http://example.com/d0.xml')", context)).IsEqualTo("doc");
        await Assert
            .That(DocumentsHarness.Run("doc('http://example.com/d1.xml')", context))
            .IsEqualTo("error:FODC0002");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task MaxExternalResources_Raised_LoadsMoreThanSixteenDocuments()
    {
        var resolver = ResolverWith(40);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, MaxExternalResources = 40 };

        for (var i = 0; i < 40; i++)
        {
            await Assert.That(DocumentsHarness.Run($"doc('http://example.com/d{i}.xml')", context)).IsEqualTo("doc");
        }

        await Assert.That(resolver.Calls).IsEqualTo(40);
    }

    [Test]
    public async Task MaxExternalResources_Raised_StillStopsAtTheRaisedValue()
    {
        var resolver = ResolverWith(21);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, MaxExternalResources = 20 };

        for (var i = 0; i < 20; i++)
        {
            _ = DocumentsHarness.Run($"doc('http://example.com/d{i}.xml')", context);
        }

        await Assert
            .That(DocumentsHarness.Run("doc('http://example.com/d20.xml')", context))
            .IsEqualTo("error:FODC0002");
        await Assert.That(resolver.Calls).IsEqualTo(20);
    }

    [Test]
    public async Task MaxExternalResources_Raised_AppliesToTheTextFunctionsToo()
    {
        var resolver = new DocumentsHarness.FakeResolver();
        for (var i = 0; i < 20; i++)
        {
            _ = resolver.Add($"http://example.com/t{i}.txt", "text");
        }

        using var context = new XPathEvaluationContext { ResourceResolver = resolver, MaxExternalResources = 20 };

        for (var i = 0; i < 20; i++)
        {
            await Assert
                .That(
                    DocumentsHarness.Run(
                        $"unparsed-text-available('http://example.com/t{i}.txt')",
                        context,
                        XPathVersion.V30
                    )
                )
                .IsEqualTo("true");
        }
    }

    [Test]
    public async Task MaxExternalResources_Raised_AppliesToXIncludeToo()
    {
        const string root = "http://example.com/root.xml";
        var includes = string.Concat(Enumerable.Repeat("<xi:include href='d0.xml'/>", 20));
        var resolver = ResolverWith(1).Add(root, $"<r xmlns:xi='http://www.w3.org/2001/XInclude'>{includes}</r>");
        using var context = new XPathEvaluationContext { MaxExternalResources = 21 };
        var options = XPathDocumentLoadOptions.Default.WithXInclude(true).WithTrustExternal(true);

        var tree = DocumentPool.For(context).GetDocument(resolver, root, null, root, XmlReaderOptions.Default, options);

        await Assert.That(tree).IsNotNull();
        await Assert.That(resolver.Calls).IsEqualTo(21);
    }

    [Test]
    public async Task MaxExternalResources_Raised_StaysThroughReset()
    {
        var resolver = ResolverWith(20);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, MaxExternalResources = 20 };

        context.Reset();

        await Assert.That(context.MaxExternalResources).IsEqualTo(20);
        for (var i = 0; i < 20; i++)
        {
            await Assert.That(DocumentsHarness.Run($"doc('http://example.com/d{i}.xml')", context)).IsEqualTo("doc");
        }
    }
}
