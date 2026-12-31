namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The XPath 4.0 forms of <c>fn:parse-xml</c> and <c>fn:parse-xml-fragment</c> (qt4cg/qtspecs commit <c>f0c99407</c>): the options
/// <c>base-uri</c>, <c>dtd-validation</c>, <c>xinclude</c>, <c>trust-external</c>, <c>strip-space</c>, and <c>retain-location</c>, and binary input.
/// An external entity, the external subset, and an external parameter entity are read only when the option <c>trust-external</c> and
/// <see cref="XPathEvaluationContext.AllowExternalEntities"/> of the host are both set; otherwise the resolver is not asked at all.
/// </summary>
public class ParseXmlOptionsTests
{
    private const string BaseUri = "http://example.com/base/";

    private const string ExternalEntity =
        "<!DOCTYPE a [<!ELEMENT a (#PCDATA)><!ENTITY foo SYSTEM 'foo.entity'>]><a>&foo;</a>";
    private const string ExternalSubset = "<!DOCTYPE a SYSTEM 'a.dtd'><a>x</a>";
    private const string ExternalParameterEntity = "<!DOCTYPE a [<!ENTITY % pe SYSTEM 'pe.ent'> %pe;]><a>x</a>";

    private static DocumentsHarness.FakeResolver Resolver() =>
        new DocumentsHarness.FakeResolver()
            .Add(BaseUri + "foo.entity", "baz")
            .Add(BaseUri + "a.dtd", "<!ELEMENT a (#PCDATA)>")
            .Add(BaseUri + "pe.ent", "<!ELEMENT a (#PCDATA)>")
            .Add(BaseUri + "req.dtd", "<!ELEMENT a (b)><!ATTLIST b id ID #REQUIRED><!ELEMENT b EMPTY>")
            .Add(BaseUri + "inc.xml", "<b>included</b>");

    [Test]
    public async Task Registry_ResolvesTheOptionsFormsOfBothFunctions_OnlyUnderXPath40(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var local in new[] { "parse-xml", "parse-xml-fragment" })
        {
            await Assert.That(Delta3Harness.TryResolve(local, 2, out _, XPathVersion.V31)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, 2, out _, XPathVersion.V40)).IsTrue();
        }
    }

    [Test]
    [Arguments(
        "parse-xml('<a/>', { 'base-uri': 'http://saxonica.com/' }) ! string(base-uri(.))",
        "http://saxonica.com/"
    )]
    [Arguments("parse-xml('<a/>', { 'base-uri': 'http://example.com' }) ! string(base-uri(.))", "http://example.com")]
    [Arguments("parse-xml('<a/>', { 'base-uri': 'urn:x' }) ! string(base-uri(.))", "urn:x")]
    [Arguments("parse-xml('<a/>', { 'base-uri': xs:anyURI('urn:y') }) ! string(base-uri(.))", "urn:y")]
    [Arguments(
        "parse-xml(\"<a xml:base='welcome.xml'/>\", { 'base-uri': 'http://saxonica.com/' })/a ! string(base-uri(.))",
        "http://saxonica.com/welcome.xml"
    )]
    [Arguments(
        "parse-xml-fragment('<a/><b/>', { 'base-uri': 'http://saxonica.com/' }) ! string(base-uri(.))",
        "http://saxonica.com/"
    )]
    [Arguments(
        "parse-xml-fragment(\"<a xml:base='welcome.xml'/><b/>\", { 'base-uri': 'http://saxonica.com/' })/a ! string(base-uri(.))",
        "http://saxonica.com/welcome.xml"
    )]
    [Arguments("parse-xml('<a> </a>', { 'base-uri': 'urn:x', 'strip-space': 'all' }) ! string(base-uri(.))", "urn:x")]
    [Arguments("parse-xml('<a/>') ! string(base-uri(.))", BaseUri)]
    [Arguments("parse-xml-fragment('<a/>') ! string(base-uri(.))", BaseUri)]
    public async Task BaseUriOption_SetsTheBaseUriOfTheResult(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate(query, context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    [Arguments("parse-xml('<a/>', { 'base-uri': 1 })")]
    [Arguments("parse-xml('<a/>', { 'base-uri': ('a', 'b') })")]
    [Arguments("parse-xml-fragment('<a/>', { 'base-uri': 1 })")]
    [Arguments("parse-xml('<a/>', { 'unknown': true() })")]
    [Arguments("parse-xml('<a/>', { 'retain-location': 'yes' })")]
    [Arguments("parse-xml('<a/>', { 'strip-space': 'sometimes' })")]
    [Arguments("parse-xml-fragment('<a/>', { 'retain-location': 'yes' })")]
    [Arguments("parse-xml-fragment('<a/>', { 'strip-space': 'sometimes' })")]
    [Arguments("parse-xml-fragment('<a/>', { 'unknown': true() })")]
    [Arguments("parse-xml-fragment('<a/>', { 'dtd-validation': false() })")]
    [Arguments("parse-xml-fragment('<a/>', { 'xinclude': false() })")]
    [Arguments("parse-xml-fragment('<a/>', { 'trust-external': false() })")]
    [Arguments("parse-xml-fragment('<a/>', { 'xsd-validation': 'skip' })")]
    [Arguments("parse-xml-fragment('<a/>', { 'stable': true() })")]
    [Arguments("parse-xml-fragment('<a/>', 'not a map')")]
    public async Task Options_OfTheWrongKindOrType_RaiseXpty0004(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate(query, context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("parse-xml('<a> <b/> </a>', { 'strip-space': 'all' })//text() => count()", 0)]
    [Arguments("parse-xml('<a> <b/> </a>', { 'strip-space': 'none' })//text() => count()", 2)]
    [Arguments("parse-xml('<a> <b/> </a>')//text() => count()", 2)]
    [Arguments("parse-xml('<a> <b/> </a>', { 'strip-space': 'conditional' })//text() => count()", 2)]
    [Arguments("parse-xml-fragment('<a> <b/> </a> <c/>', { 'strip-space': 'all' })//text() => count()", 0)]
    [Arguments("parse-xml-fragment('<a> <b/> </a> <c/>', { 'strip-space': 'none' })//text() => count()", 3)]
    [Arguments("parse-xml-fragment('<a> <b/> </a> <c/>')//text() => count()", 3)]
    [Arguments("parse-xml-fragment('  x  <b> </b>  ', { 'strip-space': 'all' })//text() => count()", 1)]
    [Arguments(
        "parse-xml-fragment('<a><b> </b><b xml:space=\"preserve\"> </b></a> <c/> ', { 'strip-space': 'all' })//text() => count()",
        1
    )]
    [Arguments("parse-xml-fragment('<a/>', { 'retain-location': true() })/a ! name()", null)]
    [Arguments("parse-xml('<a/>', { 'retain-location': true() })/a ! name()", null)]
    public async Task StripSpaceAndRetainLocation_ApplyToTheResult(
        string query,
        int? count,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate(query, context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        if (count is { } expected)
        {
            _ = result.Value[0].TryGetInteger(out var actual);
            await Assert.That((int)actual).IsEqualTo(expected);
        }
        else
        {
            _ = result.Value[0].TryGetString(out var name);
            await Assert.That(name).IsEqualTo("a");
        }
    }

    // 'caf' and U+00E9 in the encodings that the XML loader detects.
    [Test]
    [Arguments("xs:hexBinary('3C613E636166C3A93C2F613E')")]
    [Arguments(
        "xs:hexBinary('3C3F786D6C2076657273696F6E3D27312E302720656E636F64696E673D2769736F2D383835392D31273F3E3C613E636166E93C2F613E')"
    )]
    [Arguments("xs:hexBinary('FEFF003C0061003E00630061006600E9003C002F0061003E')")]
    [Arguments("xs:hexBinary('FFFE3C0061003E00630061006600E9003C002F0061003E00')")]
    [Arguments("xs:base64Binary('PGE+Y2Fmw6k8L2E+')")]
    public async Task ParseXml_OfBinaryInput_DetectsTheEncoding(string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate($"string(parse-xml({value}))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("caf\u00E9");
    }

    // A string is already decoded: a byte order mark at its start and the encoding of its declaration have no meaning and are ignored.
    [Test]
    [Arguments("parse-xml(codepoints-to-string(65279) || '<a>x</a>') ! string(.)", "x")]
    [Arguments(
        "parse-xml(codepoints-to-string(65279) || \"<?xml version='1.0' encoding='utf-16'?><a>x</a>\") ! string(.)",
        "x"
    )]
    [Arguments(
        "parse-xml(codepoints-to-string(65279) || '<!DOCTYPE a [<!ELEMENT a (#PCDATA)>]><a>x</a>', { 'dtd-validation': true() }) ! string(.)",
        "x"
    )]
    [Arguments("parse-xml-fragment(codepoints-to-string(65279) || 'x<b/>') ! string(.)", "x")]
    [Arguments(
        "parse-xml-fragment(codepoints-to-string(65279) || \"<?xml version='1.0' encoding='utf-16'?>x<b/>\") ! string(.)",
        "x"
    )]
    [Arguments("parse-xml-fragment(codepoints-to-string(65279) || 'x<b/>') ! string(count(node()))", "2")]
    public async Task StringInput_IgnoresAByteOrderMark(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate(query, context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xs:hexBinary('3C613E636166C3A93C2F613E')")]
    [Arguments("xs:base64Binary('PGE+Y2Fmw6k8L2E+')")]
    [Arguments("xs:hexBinary('FEFF003C0061003E00630061006600E9003C002F0061003E')")]
    public async Task ParseXmlFragment_OfBinaryInput_DetectsTheEncoding(
        string value,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate($"string(parse-xml-fragment({value}))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("caf\u00E9");
    }

    [Test]
    [Arguments("parse-xml(xs:hexBinary('3C613E'))", "FODC0006")]
    [Arguments("parse-xml-fragment(xs:hexBinary('3C613E'))", "FODC0006")]
    [Arguments("parse-xml(xs:hexBinary('FFFE00'))", "FODC0006")]
    [Arguments("parse-xml(12)", "XPTY0004")]
    [Arguments("parse-xml-fragment(12)", "XPTY0004")]
    [Arguments("parse-xml(xs:untypedAtomic('<a/>')) ! name(*)", null)]
    public async Task ParseXml_OfInvalidInput_RaisesTheError(
        string query,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate(query, context);

        if (code is null)
        {
            await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        }
        else
        {
            await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
            await Assert.That(result.Code).IsEqualTo(code);
        }
    }

    [Test]
    [Arguments("parse-xml(xs:hexBinary('3C613E3C2F613E'))")]
    [Arguments("parse-xml-fragment(xs:base64Binary('PGEvPg=='))")]
    public async Task BinaryInput_UnderXPath31_StaysATypeError(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var result = Evaluate(query, context, XPathVersion.V31);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Code).IsEqualTo("XPTY0004");
    }

    // The matrix of the two switches. Only the pair (trust-external, AllowExternalEntities) opens external access, and every other
    // combination must not even ask the resolver: a refusal is FODC0016 and the host never sees a request.
    [Test]
    [Arguments(ExternalEntity, false, false, false)]
    [Arguments(ExternalEntity, true, false, false)]
    [Arguments(ExternalEntity, false, true, false)]
    [Arguments(ExternalSubset, false, false, false)]
    [Arguments(ExternalSubset, true, false, false)]
    [Arguments(ExternalSubset, false, true, false)]
    [Arguments(ExternalParameterEntity, false, false, false)]
    [Arguments(ExternalParameterEntity, true, false, false)]
    [Arguments(ExternalParameterEntity, false, true, false)]
    [Arguments(ExternalSubset, false, false, true)]
    [Arguments(ExternalSubset, true, false, true)]
    [Arguments(ExternalSubset, false, true, true)]
    [Arguments(ExternalEntity, false, true, true)]
    [Arguments(ExternalEntity, true, false, true)]
    public async Task External_WithoutBothSwitches_IsFODC0016_AndTheResolverIsNeverAsked(
        string document,
        bool trustExternal,
        bool allowExternalEntities,
        bool validate,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = resolver,
            AllowExternalEntities = allowExternalEntities,
        };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(document));

        var options =
            $"'trust-external': {(trustExternal ? "true()" : "false()")}{(validate ? ", 'dtd-validation': true()" : string.Empty)}";
        var result = Evaluate($"string(parse-xml($v, {{ {options} }}))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Code).IsEqualTo("FODC0016");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    [Arguments(ExternalEntity)]
    [Arguments(ExternalSubset)]
    [Arguments(ExternalParameterEntity)]
    public async Task External_WithoutAnyOption_IsFODC0016_EvenWhenTheHostAllowsEntities(
        string document,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(document));

        var one = Evaluate("parse-xml($v)", context);
        var two = Evaluate("parse-xml($v, {})", context);

        await Assert.That(one.Code).IsEqualTo("FODC0016");
        await Assert.That(two.Code).IsEqualTo("FODC0016");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task External_WithBothSwitchesButWithoutAResolver_IsFODC0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext { AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(ExternalEntity));

        var result = Evaluate("parse-xml($v, { 'trust-external': true() })", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Code).IsEqualTo("FODC0016");
    }

    [Test]
    public async Task ExternalEntity_WithBothSwitches_IsReadThroughTheResolver(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(ExternalEntity));

        var result = Evaluate("string(parse-xml($v, { 'trust-external': true() }))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("baz");
        await Assert.That(resolver.Requests[0].ResolvedUri).IsEqualTo(BaseUri + "foo.entity");
    }

    [Test]
    public async Task ExternalEntity_ResolvesAgainstTheBaseUriOption(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add("http://other.example/x/foo.entity", "q");
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(ExternalEntity));

        var result = Evaluate(
            "string(parse-xml($v, { 'trust-external': true(), 'base-uri': 'http://other.example/x/' }))",
            context
        );

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("q");
    }

    [Test]
    [Arguments(ExternalSubset)]
    [Arguments(ExternalParameterEntity)]
    public async Task ExternalSubsetAndParameterEntity_WithBothSwitches_AreReadThroughTheResolver(
        string document,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(document));

        var result = Evaluate("string(parse-xml($v, { 'trust-external': true() }))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("x");
        await Assert.That(resolver.Calls).IsGreaterThan(0);
    }

    [Test]
    public async Task ExternalAccess_CountsAgainstTheLimitOfExternalResources(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = resolver,
            AllowExternalEntities = true,
            MaxExternalResources = 1,
        };
        context.Variables.Set(
            new XPathQName(string.Empty, "v"),
            Delta3Harness.Str("<!DOCTYPE a SYSTEM 'a.dtd' [<!ENTITY foo SYSTEM 'foo.entity'>]><a>&foo;</a>")
        );

        var result = Evaluate("parse-xml($v, { 'trust-external': true() })", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    [Arguments("<!DOCTYPE a [<!ELEMENT a (#PCDATA)>]><a>bb</a>", "bb", null)]
    [Arguments("<!DOCTYPE a [<!ELEMENT a (#PCDATA)>]><a><b/></a>", null, "FODC0007")]
    [Arguments("<a>bb</a>", null, "FODC0007")]
    [Arguments("<!DOCTYPE a [<!ELEMENT a (b)><!ELEMENT b EMPTY>]><a><b/><b/></a>", null, "FODC0007")]
    [Arguments(
        "<!DOCTYPE a [<!ELEMENT a (b)><!ATTLIST b id ID #REQUIRED><!ELEMENT b EMPTY>]><a><b/></a>",
        null,
        "FODC0007"
    )]
    [Arguments("<a>", null, "FODC0006")]
    public async Task DtdValidation_OfTheInternalSubset_ChecksTheDocument(
        string document,
        string? expected,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(document));

        var result = Evaluate("string(parse-xml($v, { 'dtd-validation': true() }))", context);

        if (code is null)
        {
            await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
            _ = result.Value[0].TryGetString(out var text);
            await Assert.That(text).IsEqualTo(expected);
        }
        else
        {
            await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
            await Assert.That(result.Code).IsEqualTo(code);
        }

        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task DtdValidation_Off_KeepsAnInvalidDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();

        var result = Evaluate(
            "parse-xml('<!DOCTYPE a [<!ELEMENT a (#PCDATA)>]><a><b/></a>', { 'dtd-validation': false() })/a/b ! name()",
            context
        );

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
    }

    [Test]
    [Arguments("<!DOCTYPE a SYSTEM 'req.dtd'><a><b id='x'/></a>", null)]
    [Arguments("<!DOCTYPE a SYSTEM 'req.dtd'><a><b/></a>", "FODC0007")]
    [Arguments("<!DOCTYPE a SYSTEM 'req.dtd'><a><c/></a>", "FODC0007")]
    public async Task DtdValidation_OfAnExternalSubset_WithBothSwitches_ChecksAgainstTheSubset(
        string document,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(document));

        var result = Evaluate(
            "parse-xml($v, { 'dtd-validation': true(), 'trust-external': true() })/a/b ! name()",
            context
        );

        if (code is null)
        {
            await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        }
        else
        {
            await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
            await Assert.That(result.Code).IsEqualTo(code);
        }

        await Assert.That(resolver.Calls).IsGreaterThan(0);
    }

    [Test]
    public async Task DtdValidation_WithAnEncodingDeclaration_ValidatesTheStringAsGiven(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        context.Variables.Set(
            new XPathQName(string.Empty, "v"),
            Delta3Harness.Str(
                "<?xml version='1.0' encoding='iso-8859-1'?><!DOCTYPE a [<!ELEMENT a (#PCDATA)>]><a>caf\u00E9</a>"
            )
        );

        var result = Evaluate("string(parse-xml($v, { 'dtd-validation': true() }))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("caf\u00E9");
    }

    [Test]
    [Arguments("$v", "{ 'dtd-validation': true() }", 1)]
    [Arguments("$v", "{ 'dtd-validation': true(), 'strip-space': 'none' }", 1)]
    [Arguments("xs:hexBinary($v)", "{ 'dtd-validation': true() }", 1)]
    [Arguments("$v", "{ 'dtd-validation': false() }", 3)]
    public async Task DtdValidation_DropsTheIgnorableWhitespace(
        string value,
        string options,
        int children,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        const string document = "<!DOCTYPE a [<!ELEMENT a (b)><!ELEMENT b (#PCDATA)>]><a> <b> </b> </a>";
        var binary = value != "$v";
        context.Variables.Set(
            new XPathQName(string.Empty, "v"),
            Delta3Harness.Str(binary ? Convert.ToHexString(Encoding.UTF8.GetBytes(document)) : document)
        );

        var result = Evaluate($"parse-xml({value}, {options}) ! (count(a/node()), string-length(a/b))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetInteger(out var count);
        await Assert.That(count).IsEqualTo(children);
        _ = result.Value[1].TryGetInteger(out var length);
        await Assert.That(length).IsEqualTo(1);
    }

    // The external subset is requested by the parser, the validator, and the reader of the declarations.
    [Test]
    [Arguments(2, "FODC0002", 2)]
    [Arguments(3, "", 3)]
    public async Task DtdValidation_ReadingTheDeclarations_CountsAgainstTheLimit(
        int limit,
        string code,
        int calls,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(
            "file:///data/a.dtd",
            "<!ELEMENT a (b)><!ELEMENT b EMPTY>"
        );
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = resolver,
            AllowExternalEntities = true,
            MaxExternalResources = limit,
        };
        context.Variables.Set(
            new XPathQName(string.Empty, "v"),
            Delta3Harness.Str("<!DOCTYPE a SYSTEM 'a.dtd'><a> <b/> </a>")
        );

        var result = Evaluate(
            "count(parse-xml($v, { 'dtd-validation': true(), 'trust-external': true(), 'base-uri': 'file:///data/' })/a/node())",
            context
        );

        await Assert.That(result.Code ?? string.Empty).IsEqualTo(code);
        await Assert.That(resolver.Calls).IsEqualTo(calls);
    }

    private const string XIncludeDocument =
        "<a xmlns:xi='http://www.w3.org/2001/XInclude'><xi:include href='inc.xml'/></a>";

    [Test]
    public async Task XInclude_WithTrustExternal_ExpandsTheInclusionThroughTheResolver(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(XIncludeDocument));

        var result = Evaluate("string(parse-xml($v, { 'xinclude': true(), 'trust-external': true() })/a/b)", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("included");
        await Assert.That(resolver.Requests[0].ResolvedUri).IsEqualTo(BaseUri + "inc.xml");
    }

    [Test]
    public async Task XInclude_WithoutTrustExternal_IsFODC0016_AndTheResolverIsNeverAsked(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(XIncludeDocument));

        var result = Evaluate("parse-xml($v, { 'xinclude': true() })", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Code).IsEqualTo("FODC0016");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task XInclude_Off_KeepsTheIncludeElement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(XIncludeDocument));

        var result = Evaluate("parse-xml($v, { 'xinclude': false() })/a/*/local-name()", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("include");
    }

    [Test]
    public async Task ParseXmlFragment_NeverReadsExternalResources(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str("<a>&foo;</a>"));

        var result = Evaluate("parse-xml-fragment($v, {})", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Code).IsEqualTo("FODC0006");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    [Arguments(ExternalEntity)]
    [Arguments(ExternalSubset)]
    public async Task XPath31_KeepsItsBehavior_ExternalAccessNeedsOnlyTheHostSwitch(
        string document,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(document));

        var result = Evaluate("string(parse-xml($v))", context, XPathVersion.V31);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
    }

    [Test]
    public async Task XPath31_WithoutTheHostSwitch_StillDeniesAnExternalEntityAsFODC0006(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Resolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.Variables.Set(new XPathQName(string.Empty, "v"), Delta3Harness.Str(ExternalEntity));

        var result = Evaluate("parse-xml($v)", context, XPathVersion.V31);

        await Assert.That(result.Code).IsEqualTo("FODC0006");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    private readonly record struct Outcome(XPathEvaluationStatus Status, string Code, XdmSequence Value);

    private static Outcome Evaluate(
        string query,
        XPathEvaluationContext context,
        XPathVersion version = XPathVersion.V40
    )
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithBaseUri(new Uri(BaseUri))
            .WithVariable(new XPathQName(string.Empty, "v"))
            .Build();
        var compiled = XPathExpression.TryCompile(query, statics, XPathEngine.AllSlots);
        if (compiled.Expression is not { } expression)
        {
            return new Outcome(XPathEvaluationStatus.Error, compiled.Diagnostic.Code, XdmSequence.Empty);
        }

        var result = expression.TryEvaluate(context);
        return new Outcome(result.Status, result.Diagnostic.Code, result.Value);
    }
}
