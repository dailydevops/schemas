namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Pins the options arity of <c>fn:doc</c> under the XPath 4.0 profile (#2986, slice 5).</summary>
public class DocOptionsTests
{
    private const string Ns = "xmlns:xi='http://www.w3.org/2001/XInclude'";
    private const string Root = "http://example.test/root.xml";
    private const string Part = "http://example.test/part.xml";

    private static string Run(string expression, DocumentsHarness.FakeResolver resolver) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V40);

    private static DocumentsHarness.FakeResolver Resolver() =>
        new DocumentsHarness.FakeResolver()
            .Add(Root, $"<r {Ns}><xi:include href='part.xml'/></r>")
            .Add(Part, "<p>x</p>");

    [Test]
    public async Task Doc_WithEmptyOptions_LoadsLikeTheOneArgumentForm()
    {
        var resolver = Resolver();

        var result = Run($"string(doc('{Root}', map{{}}))", resolver);

        await Assert.That(result).IsEqualTo("");
    }

    [Test]
    public async Task Doc_WithAnEmptySequenceOfOptions_UsesTheDefaults()
    {
        var result = Run($"count(doc('{Root}', ()))", Resolver());

        await Assert.That(result).IsEqualTo("1");
    }

    [Test]
    public async Task Doc_WithXIncludeAndTrustExternal_MergesTheIncludedResource()
    {
        var resolver = Resolver();

        var result = Run($"string(doc('{Root}', map{{'xinclude': true(), 'trust-external': true()}}))", resolver);

        await Assert.That(result).IsEqualTo("x");
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task Doc_WithXIncludeWithoutTrustExternal_NeverRequestsTheTarget()
    {
        var resolver = Resolver();

        var result = Run($"doc('{Root}', map{{'xinclude': true()}})", resolver);

        // The target is an external resource that is not trusted (FODC0016); under XPath 4.0 the load is not a plain retrieval failure.
        await Assert.That(result).IsEqualTo("error:FODC0016");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_WithDifferentOptions_ReturnsDifferentNodes()
    {
        var resolver = Resolver();

        var result = Run(
            $"doc('{Root}') is doc('{Root}', map{{'xinclude': true(), 'trust-external': true()}})",
            resolver
        );

        await Assert.That(result).IsEqualTo("false");
    }

    [Test]
    public async Task Doc_WithTheSameOptions_ReturnsTheIdenticalNode()
    {
        var result = Run(
            $"doc('{Root}', map{{'strip-space': 'all'}}) is doc('{Root}', map{{'strip-space': 'all'}})",
            Resolver()
        );

        await Assert.That(result).IsEqualTo("true");
    }

    [Test]
    public async Task Doc_WithStripSpaceAll_DropsWhitespaceOnlyText()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, "<r> <a/> </r>");

        var kept = Run($"count(doc('{Root}', map{{'strip-space': 'none'}})/r/text())", resolver);
        var dropped = Run($"count(doc('{Root}', map{{'strip-space': 'all'}})/r/text())", resolver);

        await Assert.That(kept).IsEqualTo("2");
        await Assert.That(dropped).IsEqualTo("0");
    }

    [Test]
    public async Task Doc_WithTrustExternal_NeverOverridesARefusal()
    {
        var resolver = new DocumentsHarness.FakeResolver().Deny(Root);

        var result = Run($"doc('{Root}', map{{'trust-external': true()}})", resolver);

        await Assert.That(result).IsEqualTo("error:FODC0002");
    }

    [Test]
    public async Task Doc_WithAnEmptyFirstArgument_GivesTheEmptySequence()
    {
        var result = Run("doc((), map{'xinclude': true()})", Resolver());

        await Assert.That(result).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("map{'xinclude': 'yes'}")]
    [Arguments("map{'xinclude': ()}")]
    [Arguments("map{'strip-space': 'sometimes'}")]
    [Arguments("map{'strip-space': true()}")]
    [Arguments("map{'no-such-option': true()}")]
    [Arguments("map{1: true()}")]
    [Arguments("'not a map'")]
    public async Task Doc_WithAnInvalidOptionMap_RaisesXPTY0004(string options)
    {
        var resolver = Resolver();

        var result = Run($"doc('{Root}', {options})", resolver);

        await Assert.That(result).IsEqualTo("error:XPTY0004");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Doc_WithAnOptionInAForeignNamespace_IgnoresIt()
    {
        var result = Run($"count(doc('{Root}', map{{QName('urn:x', 'x:opt'): 1}}))", Resolver());

        await Assert.That(result).IsEqualTo("1");
    }

    [Test]
    public async Task Doc_WithXsdValidationSkip_Loads()
    {
        var skip = Run($"count(doc('{Root}', map{{'xsd-validation': 'skip'}}))", Resolver());

        await Assert.That(skip).IsEqualTo("1");
    }

    [Test]
    [Arguments("strict")]
    [Arguments("lax")]
    [Arguments("type Q{urn:x}t")]
    public async Task Doc_WithAnXsdValidationMode_IsUnsupportedFODC0009(string mode)
    {
        var result = Run($"doc('{Root}', map{{'xsd-validation': '{mode}'}})", Resolver());

        await Assert.That(result).IsEqualTo("error:FODC0009");
    }

    [Test]
    public async Task Doc_WithAnXsdValidationValueThatIsNoMode_IsFODC0008()
    {
        var result = Run($"doc('{Root}', map{{'xsd-validation': 'bogus'}})", Resolver());

        await Assert.That(result).IsEqualTo("error:FODC0008");
    }

    [Test]
    public async Task Doc_WithAStaticBaseUri_ResolvesARelativeReferenceAndKeepsTheOptionsArity()
    {
        var resolver = Resolver();
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithBaseUri(new Uri("http://example.test/dir/here.xml"))
            .Build();
        var compiled = XPathExpression.TryCompile(
            "doc('../root.xml', map{'strip-space': 'all'}) is doc('../root.xml', map{'strip-space': 'all'})".AsSpan(),
            statics,
            XPathHostRequirements.None
        );
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(compiled.Success).IsTrue().Because(compiled.Diagnostic.Code + compiled.Diagnostic.Message);
        var outcome = compiled.Expression!.TryEvaluate(context);

        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        await Assert.That(DocumentsHarness.Render(outcome.Value)).IsEqualTo("true");
        await Assert.That(resolver.Requests[0].ResolvedUri).IsEqualTo(Root);
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Doc_TwoArguments_AreNotAvailableBeforeXPath40(XPathVersion version)
    {
        var found = DocumentsHarness.TryResolve("doc", 2, out _, version);

        await Assert.That(found).IsFalse();
    }

    [Test]
    public async Task Doc_TwoArguments_AreAvailableUnderXPath40()
    {
        var found = DocumentsHarness.TryResolve("doc", 2, out _, XPathVersion.V40);

        await Assert.That(found).IsTrue();
    }

    [Test]
    public async Task Doc_OneArgument_IsUnchangedUnderXPath40()
    {
        var result = Run($"count(doc('{Root}'))", Resolver());

        await Assert.That(result).IsEqualTo("1");
    }

    [Test]
    [Arguments("dtd-validation")]
    [Arguments("use-xsi-schema-location")]
    [Arguments("retain-location")]
    [Arguments("trust-external")]
    [Arguments("stable")]
    public async Task Doc_WithABooleanOption_ReadsBothValues(string key)
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, "<r/>");

        var on = Run($"count(doc('{Root}', map{{'{key}': true()}}))", resolver);
        var off = Run($"count(doc('{Root}', map{{'{key}': false()}}))", resolver);

        await Assert.That(off).IsEqualTo("1");
        await Assert.That(on).IsNotEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Doc_WithStripSpaceConditional_Loads()
    {
        var result = Run($"count(doc('{Root}', map{{'strip-space': 'conditional'}}))", Resolver());

        await Assert.That(result).IsEqualTo("1");
    }

    [Test]
    [Arguments("map{'base-uri': 'http://example.test/'}")]
    [Arguments("map{'schema': ''}")]
    [Arguments("map{QName('', 'x'): 1}")]
    [Arguments("map{'xsd-validation': 1}")]
    [Arguments("map{'stable': 'yes'}")]
    public async Task Doc_WithAnOptionThatDocumentOnlyKnowsOrAWrongType_RaisesXPTY0004(string options)
    {
        var result = Run($"doc('{Root}', {options})", Resolver());

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Doc_WithAnEmptyFirstArgumentAndANonMapOption_RaisesXPTY0004()
    {
        var result = Run("doc((), 'x')", Resolver());

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Doc_WithAnInvalidReference_RaisesFODC0005()
    {
        var result = Run("doc('a b#c', map{})", Resolver());

        await Assert.That(result).IsEqualTo("error:FODC0005");
    }
}
