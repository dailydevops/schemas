namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Pins the options of a document load (#2986, slice 1): the options type, the pool key, and the options-aware resolver seam.</summary>
public class DocumentLoadOptionsTests
{
    private const string Uri = "urn:test:a.xml";
    private const string Xml = "<a/>";

    [Test]
    public async Task Default_HoldsTheDefaultsOfTheSpecification()
    {
        var options = XPathDocumentLoadOptions.Default;

        await Assert.That(options.DtdValidation).IsFalse();
        await Assert.That(options.RetainLocation).IsFalse();
        await Assert.That(options.StripSpace).IsEqualTo(XPathSpaceStripping.Conditional);
        await Assert.That(options.TrustExternal).IsFalse();
        await Assert.That(options.UseXsiSchemaLocation).IsFalse();
        await Assert.That(options.XInclude).IsFalse();
        await Assert.That(XPathDocumentLoadOptions.Default).IsSameReferenceAs(options);
    }

    [Test]
    public async Task With_ReturnsACopyAndLeavesTheOriginalUntouched()
    {
        var original = XPathDocumentLoadOptions.Default;

        var changed = original
            .WithDtdValidation(true)
            .WithRetainLocation(true)
            .WithStripSpace(XPathSpaceStripping.All)
            .WithTrustExternal(true)
            .WithUseXsiSchemaLocation(true)
            .WithXInclude(true);

        await Assert.That(changed).IsNotSameReferenceAs(original);
        await Assert.That(changed.DtdValidation).IsTrue();
        await Assert.That(changed.RetainLocation).IsTrue();
        await Assert.That(changed.StripSpace).IsEqualTo(XPathSpaceStripping.All);
        await Assert.That(changed.TrustExternal).IsTrue();
        await Assert.That(changed.UseXsiSchemaLocation).IsTrue();
        await Assert.That(changed.XInclude).IsTrue();
        await Assert.That(original.DtdValidation).IsFalse();
        await Assert.That(original.StripSpace).IsEqualTo(XPathSpaceStripping.Conditional);
    }

    [Test]
    public async Task With_TheCurrentValue_ReturnsTheSameInstance()
    {
        var options = XPathDocumentLoadOptions.Default;

        await Assert.That(options.WithXInclude(false)).IsSameReferenceAs(options);
        await Assert.That(options.WithStripSpace(XPathSpaceStripping.Conditional)).IsSameReferenceAs(options);
    }

    [Test]
    public async Task WithStripSpace_AValueOutsideTheEnumeration_Throws() =>
        await Assert
            .That(() => XPathDocumentLoadOptions.Default.WithStripSpace((XPathSpaceStripping)42))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task CacheKey_IsEmptyForTheDefaultsAndDiffersForEveryOption()
    {
        var d = XPathDocumentLoadOptions.Default;
        var keys = new[]
        {
            d.CacheKey,
            d.WithDtdValidation(true).CacheKey,
            d.WithRetainLocation(true).CacheKey,
            d.WithStripSpace(XPathSpaceStripping.None).CacheKey,
            d.WithStripSpace(XPathSpaceStripping.All).CacheKey,
            d.WithTrustExternal(true).CacheKey,
            d.WithUseXsiSchemaLocation(true).CacheKey,
            d.WithXInclude(true).CacheKey,
            d.WithXInclude(true).WithDtdValidation(true).CacheKey,
        };

        await Assert.That(d.CacheKey).IsEqualTo(string.Empty);
        await Assert.That(keys).HasDistinctItems();
        await Assert
            .That(d.WithXInclude(true).WithDtdValidation(true).CacheKey)
            .IsEqualTo(d.WithDtdValidation(true).WithXInclude(true).CacheKey);
    }

    [Test]
    public async Task Pool_DefaultOptions_ShareTheEntryOfTheOverloadWithoutOptions()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, Xml);
        var pool = new DocumentPool();

        var first = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default);
        var second = pool.GetDocument(
            resolver,
            Uri,
            null,
            Uri,
            XmlReaderOptions.Default,
            XPathDocumentLoadOptions.Default
        );

        await Assert.That(first).IsNotNull();
        await Assert.That(second).IsSameReferenceAs(first);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Pool_DifferentOptions_DoNotShareAnEntry()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, Xml);
        var pool = new DocumentPool();
        var withInclude = XPathDocumentLoadOptions.Default.WithXInclude(true);

        var plain = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default);
        var included = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default, withInclude);
        var includedAgain = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default, withInclude);

        await Assert.That(included).IsNotSameReferenceAs(plain);
        await Assert.That(includedAgain).IsSameReferenceAs(included);
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task Pool_DifferentOptions_KeepTheScopeInTheKey()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, Xml);
        var scope = "one";
        var pool = new DocumentPool { Scope = () => scope };
        var options = XPathDocumentLoadOptions.Default.WithTrustExternal(true);

        var inOne = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default, options);
        scope = "two";
        var inTwo = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default, options);

        await Assert.That(inTwo).IsNotSameReferenceAs(inOne);
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task Pool_AResolverThatDeniesAll_DeniesUnderEveryOptionSet()
    {
        var pool = new DocumentPool();
        var resolver = XPathResourceResolverAdapter.Wrap(DenyAllResourceResolver.Instance)!;
        var everything = XPathDocumentLoadOptions
            .Default.WithDtdValidation(true)
            .WithTrustExternal(true)
            .WithXInclude(true)
            .WithUseXsiSchemaLocation(true);

        var tree = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default, everything);

        await Assert.That(tree).IsNull();
    }

    [Test]
    public async Task Pool_AnOptionsAwareResolver_ReceivesTheOptions()
    {
        var resolver = new RecordingResolver();
        var pool = new DocumentPool();
        var options = XPathDocumentLoadOptions.Default.WithXInclude(true).WithStripSpace(XPathSpaceStripping.All);

        var tree = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default, options);

        await Assert.That(tree).IsNotNull();
        await Assert.That(resolver.PlainCalls).IsEqualTo(0);
        await Assert.That(resolver.Options).HasSingleItem();
        await Assert.That(resolver.Options[0]).IsSameReferenceAs(options);
    }

    [Test]
    public async Task Pool_AnOptionsAwareResolver_ReceivesDefaultWhenNoOptionsAreGiven()
    {
        var resolver = new RecordingResolver();
        var pool = new DocumentPool();

        _ = pool.GetDocument(resolver, Uri, null, Uri, XmlReaderOptions.Default);

        await Assert.That(resolver.Options).HasSingleItem();
        await Assert.That(resolver.Options[0]).IsSameReferenceAs(XPathDocumentLoadOptions.Default);
    }

    [Test]
    public async Task Pool_APlainResolver_IsAskedThroughTheExistingOverload()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, Xml);
        var pool = new DocumentPool();

        _ = pool.GetDocument(
            resolver,
            Uri,
            null,
            Uri,
            XmlReaderOptions.Default,
            XPathDocumentLoadOptions.Default.WithRetainLocation(true)
        );

        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Interface_ExtendsTheMarkerAndAddsOnlyTheOptionsOverload()
    {
        var type = typeof(IXPathOptionsAwareResourceResolver);

        await Assert.That(type.IsInterface).IsTrue();
        await Assert.That(type.GetInterfaces()).Contains(typeof(IXPathResourceResolver));
        await Assert
            .That(
                type.GetMethods(
                    System.Reflection.BindingFlags.DeclaredOnly
                        | System.Reflection.BindingFlags.Public
                        | System.Reflection.BindingFlags.Instance
                )
            )
            .HasSingleItem();
    }

    [Test]
    public async Task Function_Doc_WithTheDefaultOptions_LoadsAsBefore()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, Xml);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        var result = DocumentsHarness.Run($"fn:doc('{Uri}')/a/name()", context);

        await Assert.That(result).IsEqualTo("a");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    private sealed class RecordingResolver : IXPathOptionsAwareResourceResolver
    {
        public int PlainCalls { get; private set; }

        public System.Collections.Generic.List<XPathDocumentLoadOptions> Options { get; } = [];

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PlainCalls++;
            return ResourceResult.Found(System.Text.Encoding.UTF8.GetBytes(Xml));
        }

        public ResourceResult Resolve(
            in ResourceRequest request,
            XPathDocumentLoadOptions options,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Options.Add(options);
            return ResourceResult.Found(System.Text.Encoding.UTF8.GetBytes(Xml));
        }
    }
}
