namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// Pins the external access of <c>fn:doc</c> and <c>fn:doc-available</c> under XPath 4.0 (#3356, slice 2): the external subset and the
/// external entities are read only when the option <c>trust-external</c> is set and the host has set
/// <see cref="XPathEvaluationContext.AllowExternalEntities"/> as well, and the resolver is not asked at all otherwise.
/// </summary>
public class DocExternalAccessTests
{
    private const string WithEntity = "http://example.test/entity.xml";
    private const string Entity = "http://example.test/text.ent";
    private const string WithSubset = "http://example.test/subset.xml";
    private const string Subset = "http://example.test/doc.dtd";
    private const string WithInternal = "http://example.test/internal.xml";
    private const string Invalid = "http://example.test/invalid.xml";
    private const string Plain = "http://example.test/plain.xml";
    private const string Padded = "http://example.test/padded.xml";
    private const string Facts = "http://example.test/facts.xml";
    private const string Staff = "http://example.test/staff.xml";

    private static DocumentsHarness.FakeResolver Resolver() =>
        new DocumentsHarness.FakeResolver()
            .Add(WithEntity, "<!DOCTYPE r [<!ENTITY e SYSTEM 'text.ent'>]><r>&e;</r>")
            .Add(Entity, "hello")
            .Add(WithSubset, "<!DOCTYPE r SYSTEM 'doc.dtd'><r><c/></r>")
            .Add(Subset, "<!ELEMENT r (c)><!ELEMENT c EMPTY>")
            .Add(WithInternal, "<!DOCTYPE r [<!ELEMENT r (c)><!ELEMENT c EMPTY><!ENTITY i 'inner'>]><r><c/></r>")
            .Add(Invalid, "<!DOCTYPE r [<!ELEMENT r (c)><!ELEMENT c EMPTY>]><r><d/></r>")
            .Add(Plain, "<r><c/></r>")
            .Add(Padded, "<!DOCTYPE r [<!ELEMENT r (c)*><!ELEMENT c EMPTY>]><r>\n <c/>\n</r>")
            .Add(
                Staff,
                "<!DOCTYPE s [<!ELEMENT s (e)*><!ELEMENT e (n)><!ELEMENT n (#PCDATA)>"
                    + "<!ATTLIST e id ID #REQUIRED boss IDREF #IMPLIED>]>"
                    + "<s><e id='E1'><n>Ann</n></e><e id='E2' boss='E1'><n>Bo</n></e></s>"
            )
            .Add(
                Facts,
                "<!DOCTYPE r [<!ELEMENT r (c)*><!ELEMENT c EMPTY><!ATTLIST c k ID #IMPLIED>"
                    + "<!NOTATION n SYSTEM 'n'><!ENTITY pic SYSTEM 'p.gif' NDATA n>]>\n<r>\n <c k='a'/>\n</r>"
            );

    private static string Run(
        string expression,
        DocumentsHarness.FakeResolver resolver,
        bool allowExternalEntities = false,
        XPathVersion version = XPathVersion.V40
    )
    {
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = resolver,
            AllowExternalEntities = allowExternalEntities,
        };

        return DocumentsHarness.Run(expression, context, version);
    }

    [Test]
    [Arguments("", false, 1, "error:FODC0016")]
    [Arguments("", true, 1, "error:FODC0016")]
    [Arguments("map{'trust-external': false()}", true, 1, "error:FODC0016")]
    [Arguments("map{'trust-external': true()}", false, 1, "error:FODC0016")]
    [Arguments("map{'trust-external': true()}", true, 2, "hello")]
    public async Task Doc_WithAnExternalEntity_NeedsTheOptionAndTheSwitchOfTheHost(
        string options,
        bool allowExternalEntities,
        int requests,
        string expected
    )
    {
        var resolver = Resolver();
        var call = string.IsNullOrEmpty(options) ? $"doc('{WithEntity}')" : $"doc('{WithEntity}', {options})";

        var result = Run($"string({call})", resolver, allowExternalEntities);

        await Assert.That(result).IsEqualTo(expected);
        await Assert.That(resolver.Calls).IsEqualTo(requests);
    }

    [Test]
    [Arguments("", false, "false")]
    [Arguments("map{'trust-external': true()}", false, "false")]
    [Arguments("map{'trust-external': false()}", true, "false")]
    [Arguments("map{'trust-external': true()}", true, "true")]
    public async Task DocAvailable_WithAnExternalEntity_IsFalseUnlessBothAreSet(
        string options,
        bool allowExternalEntities,
        string expected
    )
    {
        var call = string.IsNullOrEmpty(options)
            ? $"doc-available('{WithEntity}')"
            : $"doc-available('{WithEntity}', {options})";

        var result = Run(call, Resolver(), allowExternalEntities);

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task Doc_WithAnInternalDtdAndNoExternalReference_LoadsWithoutOptions()
    {
        var resolver = Resolver();

        var result = Run($"exists(doc('{WithInternal}')/r/c)", resolver);

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_BeforeXPath40_StillRefusesADocumentTypeDeclaration()
    {
        using var context = new XPathEvaluationContext { ResourceResolver = Resolver(), AllowExternalEntities = true };

        var result = DocumentsHarness.RunFunction(
            "doc",
            XPathVersion.V31,
            XPathHostRequirements.None,
            context,
            WithEntity
        );

        await Assert.That(result).IsEqualTo("error:FODC0002");
    }

    [Test]
    [Arguments(false, false, 1, "error:FODC0016")]
    [Arguments(true, false, 1, "error:FODC0016")]
    [Arguments(false, true, 1, "error:FODC0016")]
    [Arguments(true, true, 2, "true")]
    public async Task Doc_WithDtdValidationAndAnExternalSubset_NeedsTheOptionAndTheSwitchOfTheHost(
        bool trustExternal,
        bool allowExternalEntities,
        int minimumRequests,
        string expected
    )
    {
        var resolver = Resolver();
        var options = $"map{{'dtd-validation': true(), 'trust-external': {(trustExternal ? "true()" : "false()")}}}";

        var result = Run($"exists(doc('{WithSubset}', {options})/r/c)", resolver, allowExternalEntities);

        await Assert.That(result).IsEqualTo(expected);
        await Assert.That(resolver.Calls >= minimumRequests).IsTrue();
        if (expected != "true")
        {
            // The external subset is never requested when it is not trusted.
            await Assert.That(resolver.Requests.Exists(r => r.ResolvedUri == Subset)).IsFalse();
        }
    }

    [Test]
    public async Task Doc_WithDtdValidation_ValidInternalDtd_Loads()
    {
        var result = Run($"exists(doc('{WithInternal}', map{{'dtd-validation': true()}})/r/c)", Resolver());

        await Assert.That(result).IsEqualTo("true");
    }

    [Test]
    public async Task Doc_WithDtdValidation_InvalidDocument_RaisesFODC0007()
    {
        var result = Run($"doc('{Invalid}', map{{'dtd-validation': true()}})", Resolver());

        await Assert.That(result).IsEqualTo("error:FODC0007");
    }

    [Test]
    public async Task Doc_WithDtdValidation_NoDocumentTypeDeclaration_RaisesFODC0007()
    {
        var result = Run($"doc('{Plain}', map{{'dtd-validation': true()}})", Resolver());

        await Assert.That(result).IsEqualTo("error:FODC0007");
    }

    [Test]
    public async Task DocAvailable_WithDtdValidation_IsFalseForAnInvalidOrUndeclaredDocument()
    {
        var invalid = Run($"doc-available('{Invalid}', map{{'dtd-validation': true()}})", Resolver());
        var plain = Run($"doc-available('{Plain}', map{{'dtd-validation': true()}})", Resolver());

        await Assert.That(invalid).IsEqualTo("false");
        await Assert.That(plain).IsEqualTo("false");
    }

    [Test]
    [Arguments("doc", "error:FODC0007")]
    [Arguments("exists", "error:FODC0007")]
    public async Task Doc_AfterDocAvailableFailed_RaisesTheSameCodeWithoutAnotherRequest(
        string wrapper,
        string expected
    )
    {
        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        var options = "map{'dtd-validation': true()}";

        var available = DocumentsHarness.Run($"doc-available('{Invalid}', {options})", context, XPathVersion.V40);
        var requests = resolver.Calls;
        var result = DocumentsHarness.Run(
            wrapper == "doc" ? $"doc('{Invalid}', {options})" : $"exists(doc('{Invalid}', {options}))",
            context,
            XPathVersion.V40
        );

        await Assert.That(available).IsEqualTo("false");
        await Assert.That(result).IsEqualTo(expected);
        await Assert.That(resolver.Calls).IsEqualTo(requests);
    }

    [Test]
    public async Task Doc_AfterAnUntrustedExternalEntity_RaisesFODC0016AgainWithoutAnotherRequest()
    {
        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        var first = DocumentsHarness.Run($"doc-available('{WithEntity}')", context, XPathVersion.V40);
        var requests = resolver.Calls;
        var second = DocumentsHarness.Run($"doc('{WithEntity}')", context, XPathVersion.V40);

        await Assert.That(first).IsEqualTo("false");
        await Assert.That(second).IsEqualTo("error:FODC0016");
        await Assert.That(resolver.Calls).IsEqualTo(requests);
    }

    [Test]
    public async Task Doc_WithTheSwitchOfTheHostChanged_DoesNotReuseAnUntrustedFailure()
    {
        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        var call = $"string(doc('{WithEntity}', map{{'trust-external': true()}}))";

        var denied = DocumentsHarness.Run(call, context, XPathVersion.V40);
        context.AllowExternalEntities = true;
        var allowed = DocumentsHarness.Run(call, context, XPathVersion.V40);

        await Assert.That(denied).IsEqualTo("error:FODC0016");
        await Assert.That(allowed).IsEqualTo("hello");
    }

    [Test]
    public async Task Doc_WithTheRequestLimitReached_RaisesFODC0002ForAnExternalEntity()
    {
        var resolver = Resolver();
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = resolver,
            AllowExternalEntities = true,
            MaxExternalResources = 1,
        };

        var result = DocumentsHarness.Run(
            $"doc('{WithEntity}', map{{'trust-external': true()}})",
            context,
            XPathVersion.V40
        );

        await Assert.That(result).IsEqualTo("error:FODC0002");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    [Arguments("map{'xinclude': true()}", "error:FODC0016", 1)]
    [Arguments("map{'xinclude': true(), 'trust-external': false()}", "error:FODC0016", 1)]
    public async Task Doc_WithXIncludeWithoutTrustExternal_IsFODC0016AndNeverRequestsTheTarget(
        string options,
        string expected,
        int requests
    )
    {
        const string root = "http://example.test/root.xml";
        var resolver = new DocumentsHarness.FakeResolver()
            .Add(root, "<r xmlns:xi='http://www.w3.org/2001/XInclude'><xi:include href='part.xml'/></r>")
            .Add("http://example.test/part.xml", "<p>x</p>");

        var result = Run($"doc('{root}', {options})", resolver);

        await Assert.That(result).IsEqualTo(expected);
        await Assert.That(resolver.Calls).IsEqualTo(requests);
    }

    [Test]
    public async Task Doc_WithXIncludeFallbackAndNoTrust_UsesTheFallback()
    {
        const string root = "http://example.test/root.xml";
        var resolver = new DocumentsHarness.FakeResolver()
            .Add(
                root,
                "<r xmlns:xi='http://www.w3.org/2001/XInclude'><xi:include href='part.xml'><xi:fallback><f/></xi:fallback></xi:include></r>"
            )
            .Add("http://example.test/part.xml", "<p>x</p>");

        var result = Run($"exists(doc('{root}', map{{'xinclude': true()}})/r/f)", resolver);

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    [Arguments("map{'strip-space': 'none'}", "2")]
    [Arguments("map{'strip-space': 'conditional'}", "2")]
    [Arguments("map{'strip-space': 'all'}", "0")]
    [Arguments("map{'dtd-validation': true(), 'strip-space': 'none'}", "0")]
    [Arguments("map{'dtd-validation': true(), 'strip-space': 'conditional'}", "0")]
    [Arguments("map{'dtd-validation': true(), 'strip-space': 'all'}", "0")]
    public async Task Doc_WhitespaceIgnorableByTheDtd_IsDroppedUnderDtdValidationOnly(string options, string expected)
    {
        var result = Run($"count(doc('{Padded}', {options})//text()[not(normalize-space())])", Resolver());

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments("count(id('a', doc('{0}', map{{'dtd-validation': true()}})))", "1")]
    [Arguments("count(id('a', doc('{0}')))", "1")]
    [Arguments("location(doc('{0}', map{{'dtd-validation': true()}})/r/c)?line-number", "3")]
    [Arguments("location(doc('{0}', map{{'dtd-validation': true()}})/r/c)?column-number", "2")]
    public async Task Doc_WithDtdValidation_KeepsTheFactsOfTheDtdAndTheLocations(string expression, string expected)
    {
        var result = Run(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, expression, Facts),
            Resolver()
        );

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments("string(id('E2', doc('{0}', map{{'dtd-validation': true()}}))/n)", "Bo")]
    [Arguments("count(idref('E1', doc('{0}', map{{'dtd-validation': true()}})))", "1")]
    [Arguments("string(idref('E1', doc('{0}', map{{'dtd-validation': true()}}))/../n)", "Bo")]
    public async Task Doc_WithDtdValidation_TypesTheIdAndIdrefAttributesOfTheDtd(string expression, string expected)
    {
        var result = Run(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, expression, Staff),
            Resolver()
        );

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task Doc_WithDtdValidation_KeepsTheUnparsedEntities()
    {
        using var context = new XPathEvaluationContext { ResourceResolver = Resolver() };

        var result = DocumentsHarness.Run(
            $"ends-with(string(doc('{Facts}', map{{'dtd-validation': true()}})/r/c/unparsed-entity-uri('pic')), 'p.gif')",
            context,
            XPathVersion.V40,
            XPathHostRequirements.Xslt20Host
        );

        await Assert.That(result).IsEqualTo("true");
    }

    [Test]
    public async Task Doc_AfterTheHostTurnedExternalEntitiesOff_DoesNotReturnTheTrustedTree()
    {
        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        var call = $"string(doc('{WithEntity}', map{{'trust-external': true()}}))";

        var allowed = DocumentsHarness.Run(call, context, XPathVersion.V40);
        context.AllowExternalEntities = false;
        var denied = DocumentsHarness.Run(call, context, XPathVersion.V40);

        await Assert.That(allowed).IsEqualTo("hello");
        await Assert.That(denied).IsEqualTo("error:FODC0016");
    }

    [Test]
    public async Task Doc_TrustedTreeOfOneContext_IsNotSharedWithAContextThatDoesNotAllowIt()
    {
        var resolver = Resolver();
        var pool = new NetEvolve.Schemas.XPath.Abstractions.DocumentPool();
        using var allowing = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        using var denying = new XPathEvaluationContext { ResourceResolver = resolver };
        allowing.Host.Documents = pool;
        denying.Host.Documents = pool;
        var call = $"string(doc('{WithEntity}', map{{'trust-external': true()}}))";

        var allowed = DocumentsHarness.Run(call, allowing, XPathVersion.V40);
        var denied = DocumentsHarness.Run(call, denying, XPathVersion.V40);

        await Assert.That(allowed).IsEqualTo("hello");
        await Assert.That(denied).IsEqualTo("error:FODC0016");
    }

    [Test]
    public async Task Doc_AfterAVersion40FailureInTheSameContext_RaisesTheRetrievalErrorBeforeXPath40()
    {
        using var context = new XPathEvaluationContext { ResourceResolver = Resolver() };

        var available = DocumentsHarness.Run($"doc-available('{WithEntity}')", context, XPathVersion.V40);
        var before = DocumentsHarness.RunFunction(
            "doc",
            XPathVersion.V31,
            XPathHostRequirements.None,
            context,
            WithEntity
        );

        await Assert.That(available).IsEqualTo("false");
        await Assert.That(before).IsEqualTo("error:FODC0002");
    }

    [Test]
    public async Task Doc_AfterAFailureBeforeXPath40_IsLoadedAgainUnderXPath40()
    {
        using var context = new XPathEvaluationContext { ResourceResolver = Resolver() };

        var before = DocumentsHarness.RunFunction(
            "doc",
            XPathVersion.V31,
            XPathHostRequirements.None,
            context,
            WithInternal
        );
        var after = DocumentsHarness.Run($"exists(doc('{WithInternal}')/r/c)", context, XPathVersion.V40);

        await Assert.That(before).IsEqualTo("error:FODC0002");
        await Assert.That(after).IsEqualTo("true");
    }

    [Test]
    [Arguments(2)]
    [Arguments(3)]
    public async Task Doc_WithDtdValidationAndTheRequestLimitReached_RaisesFODC0002(int limit)
    {
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = Resolver(),
            AllowExternalEntities = true,
            MaxExternalResources = limit,
        };

        var result = DocumentsHarness.Run(
            $"doc('{WithSubset}', map{{'dtd-validation': true(), 'trust-external': true()}})",
            context,
            XPathVersion.V40
        );

        await Assert.That(result).IsEqualTo("error:FODC0002");
    }

    [Test]
    public async Task Doc_WithDtdValidationAndRequestsForTheSubsetThreeTimes_NeedsALimitOfFour()
    {
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = Resolver(),
            AllowExternalEntities = true,
            MaxExternalResources = 4,
        };

        var result = DocumentsHarness.Run(
            $"exists(doc('{WithSubset}', map{{'dtd-validation': true(), 'trust-external': true()}})/r/c)",
            context,
            XPathVersion.V40
        );

        await Assert.That(result).IsEqualTo("true");
    }

    [Test]
    public async Task DocAvailable_WithTwoArguments_ReadsTheOptionsLikeDoc()
    {
        var resolver = Resolver();

        var empty = Run($"doc-available('{Plain}', ())", resolver);
        var map = Run($"doc-available('{Plain}', map{{'strip-space': 'all', 'stable': false()}})", resolver);
        var missing = Run("doc-available((), map{})", resolver);
        var unavailable = Run("doc-available('http://example.test/none.xml', map{})", resolver);

        await Assert.That(empty).IsEqualTo("true");
        await Assert.That(map).IsEqualTo("true");
        await Assert.That(missing).IsEqualTo("false");
        await Assert.That(unavailable).IsEqualTo("false");
    }

    [Test]
    [Arguments("map{'no-such-option': true()}")]
    [Arguments("map{'trust-external': 'yes'}")]
    [Arguments("map{'strip-space': 'sometimes'}")]
    [Arguments("'not a map'")]
    public async Task DocAvailable_WithAnInvalidOption_RaisesXPTY0004(string options)
    {
        var result = Run($"doc-available('{Plain}', {options})", Resolver());

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task DocAvailable_WithXsdValidationAndNoValidator_IsFalse()
    {
        var result = Run($"doc-available('{Plain}', map{{'xsd-validation': 'strict'}})", Resolver());

        await Assert.That(result).IsEqualTo("false");
    }

    [Test]
    public async Task DocAvailable_WithAStaticBaseUri_ResolvesARelativeReferenceInTheTwoArgumentForm()
    {
        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithBaseUri(new System.Uri("http://example.test/dir/here.xml"))
            .Build();
        var compiled = XPathExpression.TryCompile(
            "doc-available('../plain.xml', map{})".AsSpan(),
            statics,
            XPathHostRequirements.None
        );

        var outcome = compiled.Expression!.TryEvaluate(context);

        await Assert.That(DocumentsHarness.Render(outcome.Value)).IsEqualTo("true");
    }

    [Test]
    public async Task DocAvailable_TwoArguments_AreNotAvailableBeforeXPath40()
    {
        var result = DocumentsHarness.TryResolve("doc-available", 2, out _, XPathVersion.V31);

        await Assert.That(result).IsFalse();
    }
}
