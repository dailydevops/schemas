namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.External.Loader;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// Pins that the call sites of the resource resolvers fill <see cref="ResourceRequest"/> alike (design #2333, option 1): for the same
/// reference and base, every site passes the same <c>Reference</c>, <c>BaseUri</c>, and <c>ResolvedUri</c>. A site that derives its base
/// or resolves on its own makes the matching row fail. The Schematron and XSD sites reach the resolver through <see cref="ResourceLoader"/>
/// and the XPath functions, so the sites below cover them.
/// </summary>
public class ResolverCallSiteTests
{
    private const string Base = "http://example.com/dir/a.xml";

    public static IEnumerable<Func<(string Reference, string? BaseUri, string Resolved)>> Cases()
    {
        yield return () => ("b.xml", Base, "http://example.com/dir/b.xml");
        yield return () => ("../c.xml", Base, "http://example.com/c.xml");
        yield return () => ("/abs/path", Base, "http://example.com/abs/path");
        yield return () => ("file:///x", Base, "file:///x");
        yield return () => ("urn:x", Base, "urn:x");
        yield return () => ("http://other.example/y", Base, "http://other.example/y");
        yield return () => ("file:///x", null, "file:///x");
        yield return () => ("urn:x", null, "urn:x");
        yield return () => ("http://other.example/y", null, "http://other.example/y");
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task EveryCallSite_ForTheSameReferenceAndBase_PassesTheSameRequest(
        (string Reference, string? BaseUri, string Resolved) row,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (reference, baseUri, resolved) = row;
        var sites = new Dictionary<string, DocumentsHarness.FakeResolver>();

        var loader = new DocumentsHarness.FakeResolver();
        _ = new ResourceLoader(loader, ValidationLimits.Default).Load(
            ResourceKind.SchemaDocument,
            reference,
            baseUri,
            cancellationToken
        );
        sites["ResourceLoader"] = loader;

        var entity = new DocumentsHarness.FakeResolver();
        var options = DtdValidationOptions.Default.WithResolver(entity).WithAllowExternalGeneralEntities(true);
        var entityLoader = new ExternalEntityLoader(options, XmlReaderLimits.Default);
        _ = entityLoader.TryLoad(
            ResourceKind.ExternalEntity,
            "e",
            null,
            reference,
            baseUri,
            cancellationToken,
            out var frame,
            out _
        );
        frame?.Dispose();
        sites["ExternalEntityLoader"] = entity;

        foreach (var function in new[] { "doc", "unparsed-text", "collection", "json-doc", "unparsed-binary" })
        {
            var recorder = new DocumentsHarness.FakeResolver();
            var version = function switch
            {
                "json-doc" => XPathVersion.V31,
                "unparsed-binary" => XPathVersion.V40,
                _ => XPathVersion.V30,
            };
            Evaluate($"{function}('{reference}')", recorder, baseUri, version);
            sites["fn:" + function] = recorder;
        }

        foreach (var (site, recorder) in sites)
        {
            await Assert.That(recorder.Requests.Count).IsEqualTo(1).Because($"{site} calls the resolver once");
            var (_, _, requestBase, requestResolved) = recorder.Requests[0];
            await Assert.That(recorder.Requests[0].Reference).IsEqualTo(reference).Because(site);
            await Assert.That(requestBase).IsEqualTo(baseUri).Because(site);
            await Assert.That(requestResolved).IsEqualTo(resolved).Because(site);
        }
    }

    private static void Evaluate(
        string expression,
        IXPathResourceResolver resolver,
        string? baseUri,
        XPathVersion version
    )
    {
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        var builder = XPathStaticContext.Default.ToBuilder().WithVersion(version);
        if (baseUri is not null)
        {
            builder = builder.WithBaseUri(new Uri(baseUri));
        }

        var compiled = XPathExpression.TryCompile(expression.AsSpan(), builder.Build(), XPathHostRequirements.None);
        _ = compiled.Expression?.TryEvaluate(context);
    }
}
