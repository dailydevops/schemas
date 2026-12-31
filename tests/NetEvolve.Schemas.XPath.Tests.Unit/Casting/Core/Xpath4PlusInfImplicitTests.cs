namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Implicit conversions under XPath 4.0 follow XSD 1.1, so <c>+INF</c> is a float and a double (#3439).</summary>
public class Xpath4PlusInfImplicitTests
{
    private const string Ns = "urn:example:types";
    private const string U = "xs:untypedAtomic('+INF')";

    private static string Run(
        string expression,
        XPathVersion version,
        bool compatibility = false,
        XsdVersion schema = XsdVersion.V11
    )
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            return diagnostic.QName.LocalName;
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithXPath10Compatibility(compatibility)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("t", Ns)
            .WithNamespace("math", "http://www.w3.org/2005/xpath-functions/math")
            .WithSchemaProvider(new RatioProvider(schema))
            .Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            )
        )
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load("<r><a>+INF</a><a>1</a></r>")));
        var bound = new XPathExpression(compiled!, statics.UnboundedTemporal);
        try
        {
            return ArithmeticFixture.Describe(bound.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    // fn:number
    [Arguments("string(number('+INF'))", "string:INF")]
    [Arguments("string(number(" + U + "))", "string:INF")]
    [Arguments("string(number(/r/a[1]))", "string:INF")]
    // arithmetic
    [Arguments("string(" + U + " + 1)", "string:INF")]
    [Arguments("string(-" + U + ")", "string:-INF")]
    [Arguments("string(/r/a[1] * 2)", "string:INF")]
    // comparison
    [Arguments("string(" + U + " > 1)", "string:true")]
    [Arguments("string(" + U + " = (1, xs:double('INF')))", "string:true")]
    [Arguments("string(" + U + " eq 'x')", "string:false")]
    [Arguments("string(/r/a[1] > 1)", "string:true")]
    [Arguments("string(1 lt /r/a[1])", "XPTY0004")]
    [Arguments("string(count(/r/a[. > 1]))", "string:1")]
    [Arguments("string(count(/r[a > 1]))", "string:1")]
    [Arguments("string(count(/r/a[. > 1 and . > 2]))", "string:1")]
    // aggregates and sort keys
    [Arguments("string(sum(/r/a))", "string:INF")]
    [Arguments("string(sum((1, " + U + ")))", "string:INF")]
    [Arguments("string(avg(/r/a))", "string:INF")]
    [Arguments("string(max(/r/a))", "string:INF")]
    [Arguments("string(min((" + U + ", 1)))", "string:1")]
    [Arguments("string(highest(/r/a))", "string:+INF")]
    // function conversion and coercion
    [Arguments("string(abs(" + U + "))", "string:INF")]
    [Arguments("string(math:sqrt(/r/a[1]))", "string:INF")]
    [Arguments("string(function($x as xs:double) { $x }(" + U + "))", "string:INF")]
    [Arguments("string(function($x as xs:float) { $x }(" + U + "))", "string:INF")]
    [Arguments("string(function($x as xs:numeric) { $x }(" + U + "))", "string:INF")]
    [Arguments("string(function($x as xs:double*) { $x }((" + U + ", 1))[1])", "string:INF")]
    [Arguments("string(function($x as xs:decimal) { $x }(" + U + "))", "FORG0001")]
    // the constructor of a schema type record
    [Arguments("string(schema-type(xs:QName('xs:double'))?constructor('+INF'))", "string:INF")]
    // schema-derived types, XSD 1.1 provider
    [Arguments("string(t:ratio('+INF'))", "string:INF")]
    [Arguments("string('+INF' cast as t:ratio)", "string:INF")]
    [Arguments("string(function($x as t:ratio) { $x }(" + U + "))", "string:INF")]
    public async Task Version40_ConvertsPlusInf(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    // The result is read after the evaluation has returned, so a lazy sequence has to keep the rule.
    [Test]
    [Arguments("(1 to 2) ! (" + U + " + .)")]
    [Arguments("for $i in 1 to 2 return " + U + " + $i")]
    [Arguments("(1 to 2) ! number('+INF')")]
    public async Task Version40_LazyResult_ConvertsPlusInf(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Run(expression, XPathVersion.V40);

        using (Assert.Multiple())
        {
            await Assert.That(result).Contains("INF");
            await Assert.That(result).DoesNotContain("NaN").And.DoesNotContain("FORG0001");
        }
    }

    [Test]
    [Arguments("string('+INF' + 1)", "string:INF")]
    [Arguments("string(-'+INF')", "string:-INF")]
    [Arguments("string('+INF' > 1)", "string:true")]
    [Arguments("string(/r/a[1] + 1)", "string:INF")]
    [Arguments("string(math:exp('+INF'))", "string:INF")]
    public async Task Version40_CompatibilityMode_ConvertsPlusInf(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V40, compatibility: true)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("string(number('+INF'))", "string:NaN")]
    [Arguments("string(" + U + " + 1)", "FORG0001")]
    [Arguments("string(" + U + " > 1)", "FORG0001")]
    [Arguments("string(/r/a[1] > 1)", "FORG0001")]
    [Arguments("string(count(/r/a[. > 1]))", "FORG0001")]
    [Arguments("string(sum(/r/a))", "FORG0001")]
    [Arguments("string(max(/r/a))", "FORG0001")]
    [Arguments("string(abs(" + U + "))", "FORG0001")]
    [Arguments("string(function($x as xs:double) { $x }(" + U + "))", "FORG0001")]
    [Arguments("string(t:ratio('+INF'))", "FORG0001")]
    public async Task Version31_IsUnchanged(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("string(t:ratio('+INF'))")]
    [Arguments("string(function($x as t:ratio) { $x }(" + U + "))")]
    public async Task Version40_Xsd10Provider_KeepsItsRejection(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V40, schema: XsdVersion.V10)).IsEqualTo("FORG0001");
    }

    // One simple type, t:ratio derived from xs:double, validated by the XSD version of the schema.
    private sealed class RatioProvider(XsdVersion version) : IXPathSchemaProvider, IXPathSchemaType
    {
        public XPathQName Name { get; } = new(Ns, "ratio");

        public XPathSchemaTypeVariety Variety => XPathSchemaTypeVariety.Atomic;

        public XPathQName BaseTypeName { get; } = new("http://www.w3.org/2001/XMLSchema", "double");

        public XPathQName? ItemTypeName => null;

        public System.Collections.Generic.IReadOnlyList<XPathQName> MemberTypeNames => [];

        public bool TryValidate(string lexical, out string normalized)
        {
            normalized = lexical;
            return ((IDatatypeDescriptor<double>)BuiltInDatatypes.For(version).Get("double"))
                .Parse(lexical.AsSpan())
                .Success;
        }

        public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
        {
            declaration = null;
            return false;
        }

        public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
        {
            declaration = null;
            return false;
        }

        public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
        {
            type = name == Name ? this : null;
            return type is not null;
        }
    }
}
