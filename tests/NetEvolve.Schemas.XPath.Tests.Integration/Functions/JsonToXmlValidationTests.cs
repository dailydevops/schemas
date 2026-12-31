namespace NetEvolve.Schemas.XPath.Tests.Integration.Functions;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Json;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// The <c>validate</c> option of <c>fn:json-to-xml</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49)
/// against a real XSD validator that the host assigns to <see cref="XPathHostSlots.DocumentValidator"/> (#3485).
/// </summary>
public class JsonToXmlValidationTests
{
    private const string BaseUri = "http://example.invalid/base/";

    private static readonly IXsdValidator Plain = SchemaValidator.ForXsd().Build();

    private static readonly IXsdValidator WithJsonSchema = SchemaValidator
        .ForXsd()
        .AddSchema(JsonXmlSchema.Text.AsMemory(), "urn:test:json-schema")
        .Build();

    private static XdmSequence Run(
        string expression,
        XPathVersion version = XPathVersion.V40,
        IXsdValidator? validator = null,
        IXsdValidator? provider = null
    )
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("j", "http://www.w3.org/2005/xpath-functions")
            .WithBaseUri(new Uri(BaseUri));
        if (provider is not null)
        {
            statics = statics.WithSchemaProvider(provider.ToXPathSchemaProvider());
        }
        var result = XPathExpression.TryCompile(expression, statics.Build(), XPathEngine.AllSlots);
        var compiled = result.Success ? result.Expression! : throw new XPathException(result.Diagnostic);
        using var context = new XPathEvaluationContext();
        if (validator is not null)
        {
            context.Host.DocumentValidator = validator.ToXPathDocumentValidator();
        }

        return compiled.Evaluate(context);
    }

    private static string Code(
        string expression,
        XPathVersion version = XPathVersion.V40,
        IXsdValidator? validator = null
    )
    {
        try
        {
            _ = Run(expression, version, validator);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static async Task AssertTrue(string expression, IXsdValidator? validator, IXsdValidator? provider = null)
    {
        var value = Run(expression, XPathVersion.V40, validator, provider);

        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsTrue().Because(expression);
    }

    [Test]
    public async Task Validate_Number_IsTypedAsDouble(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            "let $x := json-to-xml('[1]', map{'validate':true()}) return data($x/j:array/j:number) instance of xs:double",
            Plain
        );
    }

    [Test]
    public async Task Validate_Number_WithoutValidate_StaysUntyped(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            "data(json-to-xml('[1]', map{'validate':false()})/j:array/j:number) instance of xs:untypedAtomic",
            Plain
        );
    }

    [Test]
    [Arguments("[1]", "j:array")]
    [Arguments(
        """{"a":3, "b":true, "c":null, "d":[], "e":[1E2, ""], "f":{"1":true, "2":false}, "g\n":"h\n"}""",
        "j:map"
    )]
    public async Task Validate_Result_IsADocumentOfTheElement(string json, string element) =>
        await AssertTrue(
            $"json-to-xml('{json}', map{{'validate':true()}}) instance of document-node(element({element}))",
            Plain
        );

    [Test]
    public async Task Validate_WithEscape_IsValidAndTyped(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            """
            let $x := json-to-xml('{"a":3, "g\n":"h\n"}', map{'validate':true(), 'escape':true()})
            return node-type-annotation($x/*)?name = xs:QName('j:mapType')
              and data($x/j:map/j:number) instance of xs:double
            """,
            Plain
        );
    }

    [Test]
    public async Task Validate_ImportedSchemaOfTheHost_IsNotNeeded(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            "data(json-to-xml('[1]', map{'validate':true()})/j:array/j:number) instance of xs:double",
            WithJsonSchema
        );
    }

    [Test]
    public async Task Validate_NodeTypeAnnotation_NamesTheTypesOfTheSchema(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            """
            let $x := json-to-xml('[23, 24]', { 'validate': true() })
            return node-type-annotation($x/*)?name = xs:QName('j:arrayType')
              and node-type-annotation($x//j:number[. = 23])?name = xs:QName('j:numberType')
            """,
            Plain
        );
    }

    [Test]
    public async Task Validate_NodeTypeAnnotation_ReachesTheBaseTypesThroughTheSchemaInScope(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            """
            let $x := json-to-xml('[23, 24]', { 'validate': true() })
            let $type := node-type-annotation($x//j:number[. = 23])
            return $type?base-type()?name = xs:QName('j:finiteNumberType')
              and $type?base-type()?base-type()?name = xs:QName('xs:double')
            """,
            Plain,
            WithJsonSchema
        );
    }

    [Test]
    public async Task Validate_Result_KeepsTheStaticBaseUri(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue($"base-uri(json-to-xml('[1]', map{{'validate':true()}})) = xs:anyURI('{BaseUri}')", Plain);
    }

    [Test]
    public async Task Validate_DuplicateKeys_AreRejectedByDefault(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Code("""json-to-xml('{"a":3, "b":4, "a":3}', map{'validate':true()})""", validator: Plain))
            .IsEqualTo("FOJS0003");
    }

    [Test]
    public async Task Validate_WithRetainedDuplicates_IsAnOptionError(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(
                Code(
                    """json-to-xml('{"A":1, "A":2}', map{'validate':true(), 'duplicates':'retain'})""",
                    validator: Plain
                )
            )
            .IsEqualTo("FOJS0005");
    }

    [Test]
    public async Task Validate_WithUseFirstDuplicates_IsValid(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            """
            count(json-to-xml('{"a":3, "a":4}', map{'validate':true(), 'duplicates':'use-first'})/j:map/*) = 1
            """,
            Plain
        );
    }

    [Test]
    public async Task Validate_NumberOutOfTheRangeOfDouble_IsNotValid(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Code("json-to-xml('[1e400]', map{'validate':true()})", validator: Plain))
            .IsEqualTo("FOJS0001");
    }

    [Test]
    public async Task Validate_WithoutAValidator_IsFOJS0004(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Code("json-to-xml('[1]', map{'validate':true()})")).IsEqualTo("FOJS0004");
    }

    [Test]
    public async Task Validate_UnderXPath31_IsStillFOJS0004(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Code("json-to-xml('[1]', map{'validate':true()})", XPathVersion.V31, Plain))
            .IsEqualTo("FOJS0004");
    }
}
