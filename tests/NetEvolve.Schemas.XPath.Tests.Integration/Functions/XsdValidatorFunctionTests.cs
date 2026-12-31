namespace NetEvolve.Schemas.XPath.Tests.Integration.Functions;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>fn:xsd-validator</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49) against a real XSD
/// validator that the host assigns to <see cref="XPathHostSlots.DocumentValidator"/>.
/// </summary>
public class XsdValidatorFunctionTests
{
    private const string Ns = "urn:t";

    private const string SchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns="urn:t" elementFormDefault="qualified">
          <xs:simpleType name="small"><xs:restriction base="xs:int"><xs:maxInclusive value="9"/></xs:restriction></xs:simpleType>
          <xs:element name="item">
            <xs:complexType>
              <xs:sequence><xs:element name="qty" type="small"/></xs:sequence>
              <xs:attribute name="kind" type="xs:string" default="std"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string OtherSchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:o" xmlns="urn:o" elementFormDefault="qualified">
          <xs:element name="other" type="xs:string"/>
        </xs:schema>
        """;

    private const string ConflictingSchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns="urn:t" elementFormDefault="qualified">
          <xs:element name="item" type="xs:string"/>
        </xs:schema>
        """;

    private const string Valid = "<item xmlns='urn:t'><qty>7</qty></item>";
    private const string Invalid = "<item xmlns='urn:t'><qty>70</qty></item>";

    private static readonly IXsdValidator Empty = SchemaValidator.ForXsd().Build();

    private static readonly IXsdValidator Imported = SchemaValidator
        .ForXsd()
        .AddSchema(SchemaText.AsMemory(), "file:///imported.xsd")
        .Build();

    private static string Schema(string text) => $"parse-xml('{text.Replace("'", "''", StringComparison.Ordinal)}')/*";

    private static string Source(string xml) => $"parse-xml('{xml.Replace("'", "''", StringComparison.Ordinal)}')";

    private static XdmSequence Run(
        string expression,
        IXsdValidator? validator = null,
        IXPathResourceResolver? resolver = null,
        string? baseUri = null
    )
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("t", Ns)
            .WithSchemaProvider(Imported.ToXPathSchemaProvider());
        if (baseUri is not null)
        {
            statics = statics.WithBaseUri(new Uri(baseUri));
        }

        var result = XPathExpression.TryCompile(expression, statics.Build(), XPathEngine.AllSlots);
        var compiled = result.Success ? result.Expression! : throw new XPathException(result.Diagnostic);
        using var context = new XPathEvaluationContext();
        if (validator is not null)
        {
            context.Host.DocumentValidator = validator.ToXPathDocumentValidator();
        }

        context.ResourceResolver = resolver;
        return compiled.Evaluate(context);
    }

    private static string Code(
        string expression,
        IXsdValidator? validator = null,
        IXPathResourceResolver? resolver = null
    )
    {
        try
        {
            _ = Run(expression, validator, resolver);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static async Task AssertTrue(string expression, IXsdValidator? validator = null, string? baseUri = null)
    {
        var value = Run(expression, validator, null, baseUri);

        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsTrue().Because(expression);
    }

    [Test]
    public async Task Result_IsAValidationResultRecord() =>
        await AssertTrue(
            $"xsd-validator({{ 'schema': {Schema(SchemaText)} }})({Source(Valid)}) instance of fn:validation-result-record",
            Empty
        );

    [Test]
    public async Task Schema_StrictValidElement_IsValidTypedDefaultedAndParentless(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)} }})({Source(Valid)}/*) "
            + "return ($r?is-valid and empty($r?error-details) and $r?typed-node instance of element(t:item) "
            + "and empty($r?typed-node/parent::node()) and $r?typed-node/@kind = 'std' "
            + "and $r?typed-node/t:qty instance of element(t:qty, xs:int))";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task Schema_ValidDocumentNode_ReturnsADocumentNode(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)} }})({Source(Valid)}) "
            + "return ($r?is-valid and $r?typed-node instance of document-node(element(t:item)))";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task Schema_InvalidElement_IsNotValidAndHasNoTypedNode(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)} }})({Source(Invalid)}/*) "
            + "return (not($r?is-valid) and empty($r?typed-node) and empty($r?error-details))";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task ReturnErrorDetails_InvalidElement_ListsTheInvalidities(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)}, 'return-error-details': true() }})({Source(Invalid)}/*) "
            + "return (not($r?is-valid) and exists($r?error-details) and (every $e in $r?error-details satisfies $e?message instance of xs:string))";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task ReturnErrorDetails_ValidElement_HasNone(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)}, 'return-error-details': true() }})({Source(Valid)}/*) "
            + "return ($r?is-valid and empty($r?error-details))";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task ReturnTypedNode_False_OmitsTheTypedNode(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)}, 'return-typed-node': false() }})({Source(Valid)}/*) "
            + "return ($r?is-valid and empty($r?typed-node))";

        await AssertTrue(call, Empty);
    }

    [Test]
    [Arguments("strict", false)]
    [Arguments("lax", true)]
    public async Task ValidationMode_UndeclaredRoot_StrictFailsAndLaxPasses(string mode, bool valid)
    {
        var call =
            $"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'validation-mode': '{mode}' }})({Source("<unknown/>")}/*)?is-valid";
        var value = Run(call, Empty);

        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsEqualTo(valid);
    }

    [Test]
    public async Task ValidationMode_Lax_StillAssessesADeclaredRoot(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'validation-mode': 'lax' }})({Source(Invalid)}/*)?is-valid";

        await AssertTrue($"not({call})", Empty);
    }

    [Test]
    [Arguments("<q>5</q>", true)]
    [Arguments("<q>50</q>", false)]
    [Arguments("<q>x</q>", false)]
    public async Task Type_ValidatesTheElementAgainstTheGoverningType(string xml, bool valid)
    {
        ArgumentNullException.ThrowIfNull(xml);

        var call =
            $"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'type': xs:QName('t:small') }})({Source(xml)}/*)?is-valid";
        var value = Run(call, Empty);

        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsEqualTo(valid);
    }

    [Test]
    public async Task Type_ByTypeModeIsTheDefaultWhenATypeIsGiven_AndTheTypedNodeCarriesIt(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)}, 'type': xs:QName('t:small'), 'validation-mode': 'by-type' }})({Source("<q>5</q>")}/*) "
            + "return ($r?is-valid and $r?typed-node instance of element(q, xs:int))";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task Type_NotInTheAssembledSchema_IsFodc0015(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call = $"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'type': xs:QName('t:nothing') }})";

        await Assert.That(Code(call, Empty)).IsEqualTo("FODC0015");
    }

    [Test]
    public async Task EmptyTarget_GivesTheEmptySequence(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue($"empty(xsd-validator({{ 'schema': {Schema(SchemaText)} }})(()))", Empty);
    }

    [Test]
    public async Task TheReturnedFunction_HasArityOne(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            $"function-arity(xsd-validator({{ 'schema': {Schema(SchemaText)} }})) = 1 and xsd-validator({{ 'schema': {Schema(SchemaText)} }}) instance of function(*)",
            Empty
        );
    }

    [Test]
    public async Task OneValidator_ValidatesSeveralNodes(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $v := xsd-validator({{ 'schema': {Schema(SchemaText)} }}) "
            + $"return ($v({Source(Valid)}/*)?is-valid and not($v({Source(Invalid)}/*)?is-valid) and $v({Source(Valid)}/*)?is-valid)";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task ImportedSchema_IsUsedByDefault(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator()({Source(Valid)}/*) return ($r?is-valid and $r?typed-node instance of element(t:item) "
            + "and $r?typed-node/t:qty instance of element(t:qty, t:small) and empty($r?typed-node/parent::node()))";

        await AssertTrue(call, Imported);
        await AssertTrue($"xsd-validator({{}})({Source(Valid)}/*)?is-valid", Imported);
        await AssertTrue($"not(xsd-validator()({Source(Invalid)}/*)?is-valid)", Imported);
    }

    [Test]
    public async Task UseImportedSchema_False_IgnoresTheSchemaOfTheValidator(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call = $"not(xsd-validator({{ 'use-imported-schema': false() }})({Source(Valid)}/*)?is-valid)";

        await AssertTrue(call, Imported);
    }

    [Test]
    public async Task ImportedSchema_CombinedWithASuppliedSchema_ValidatesBoth(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $v := xsd-validator({{ 'schema': {Schema(OtherSchemaText)} }}) "
            + $"return ($v({Source(Valid)}/*)?is-valid and $v({Source("<other xmlns='urn:o'>x</other>")}/*)?is-valid)";

        await AssertTrue(call, Imported);
    }

    [Test]
    public async Task ConflictingSchemas_AreFodc0015(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call = $"xsd-validator({{ 'schema': {Schema(ConflictingSchemaText)} }})";

        await Assert.That(Code(call, Imported)).IsEqualTo("FODC0015");
    }

    [Test]
    public async Task SchemaThatIsNotAValidSchema_IsFodc0015(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var broken =
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element name=\"a\" type=\"missing\"/></xs:schema>";

        await Assert.That(Code($"xsd-validator({{ 'schema': {Schema(broken)} }})", Empty)).IsEqualTo("FODC0015");
    }

    [Test]
    [Arguments("urn:t", "")]
    [Arguments("urn:unknown", "FODC0015")]
    public async Task TargetNamespace_OnlyMatchesTheImportedSchema(string namespaceName, string expected)
    {
        var call = $"xsd-validator({{ 'target-namespace': xs:anyURI('{namespaceName}') }})";

        await Assert.That(Code(call, Imported)).IsEqualTo(expected);
    }

    [Test]
    public async Task TargetNamespace_WithoutAnImportedSchema_IsFodc0015(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Code("xsd-validator({ 'target-namespace': xs:anyURI('urn:t') })", Empty))
            .IsEqualTo("FODC0015");
    }

    [Test]
    public async Task SchemaLocation_LoadsTheDocumentThroughTheResolverWithoutTrustExternal(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var resolver = new MapResolver(new Dictionary<string, string> { ["http://example.test/s.xsd"] = SchemaText });
        var call =
            "let $r := xsd-validator({ 'schema-location': xs:anyURI('http://example.test/s.xsd') })"
            + $"({Source(Valid)}/*) return $r?is-valid";

        var value = Run(call, Empty, resolver);

        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsTrue();
        await Assert.That(resolver.Requests).Contains("http://example.test/s.xsd");
    }

    [Test]
    public async Task SchemaLocation_ARelativeLocationIsResolvedAgainstTheStaticBaseUri(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var resolver = new MapResolver(
            new Dictionary<string, string> { ["http://example.test/dir/s.xsd"] = SchemaText }
        );
        var call = "xsd-validator({ 'schema-location': xs:anyURI('s.xsd') })" + $"({Source(Valid)}/*)?is-valid";

        var value = Run(call, Empty, resolver, "http://example.test/dir/q.xq");

        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsTrue();
    }

    [Test]
    public async Task SchemaLocation_WithoutAResolver_IsFodc0015(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Code("xsd-validator({ 'schema-location': xs:anyURI('http://example.test/s.xsd') })", Empty))
            .IsEqualTo("FODC0015");
    }

    [Test]
    public async Task SchemaLocation_IndirectReferencesNeedTrustExternal(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var main = SchemaText.Replace(
            "<xs:simpleType",
            "<xs:include schemaLocation=\"inc.xsd\"/><xs:simpleType",
            StringComparison.Ordinal
        );
        var include =
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" targetNamespace=\"urn:t\"><xs:element name=\"extra\" type=\"xs:string\"/></xs:schema>";
        var documents = new Dictionary<string, string>
        {
            ["http://example.test/m.xsd"] = main,
            ["http://example.test/inc.xsd"] = include,
        };
        const string Location = "'schema-location': xs:anyURI('http://example.test/m.xsd')";
        var resolver = new MapResolver(documents);
        var extra = Source("<extra xmlns='urn:t'>x</extra>");

        // The included document is a hint that the compilation may skip: without trust-external it is never requested from the resolver.
        _ = Run($"xsd-validator({{ {Location} }})({extra}/*)?is-valid", Empty, resolver);
        await Assert.That(resolver.Requests).DoesNotContain("http://example.test/inc.xsd");

        var trusted = Run(
            $"xsd-validator({{ {Location}, 'trust-external': true() }})({extra}/*)?is-valid",
            Empty,
            resolver
        );
        await Assert.That(trusted[0].TryGetBoolean(out var flag) && flag).IsTrue();
        await Assert.That(resolver.Requests).Contains("http://example.test/inc.xsd");
    }

    [Test]
    public async Task UseXsiSchemaLocation_FalseIgnoresTheHint_TrueWithoutTrustExternalIsInvalidNotAnError(
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        var resolver = new MapResolver(new Dictionary<string, string> { ["http://example.test/s.xsd"] = SchemaText });
        var hinted =
            "<item xmlns='urn:t' xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:schemaLocation='urn:t http://example.test/s.xsd'><qty>7</qty></item>";

        var ignored = Run($"xsd-validator({{}})({Source(hinted)}/*)?is-valid", Empty, resolver);
        var denied = Run(
            $"xsd-validator({{ 'use-xsi-schema-location': true() }})({Source(hinted)}/*)?is-valid",
            Empty,
            resolver
        );
        var trusted = Run(
            $"xsd-validator({{ 'use-xsi-schema-location': true(), 'trust-external': true() }})({Source(hinted)}/*)?is-valid",
            Empty,
            resolver
        );

        await Assert.That(ignored[0].TryGetBoolean(out var a) && a).IsFalse();
        await Assert.That(denied[0].TryGetBoolean(out var b) && b).IsFalse();
        await Assert.That(trusted[0].TryGetBoolean(out var c) && c).IsTrue();
    }

    [Test]
    public async Task XsdVersion_1_0And1_1AreAccepted_AnythingElseIsFodc0009(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            $"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'xsd-version': 1.0 }})({Source(Valid)}/*)?is-valid",
            Empty
        );
        await AssertTrue(
            $"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'xsd-version': 1.1 }})({Source(Valid)}/*)?is-valid",
            Empty
        );
        await Assert
            .That(Code($"xsd-validator({{ 'schema': {Schema(SchemaText)}, 'xsd-version': 2.0 }})", Empty))
            .IsEqualTo("FODC0009");
    }

    private const string AttributeSchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns="urn:t">
          <xs:simpleType name="small"><xs:restriction base="xs:int"><xs:maxInclusive value="9"/></xs:restriction></xs:simpleType>
          <xs:complexType name="box"/>
          <xs:attribute name="size" type="small"/>
          <xs:attribute name="unit" type="xs:string" fixed="cm"/>
          <xs:attribute name="list" type="xs:NMTOKENS"/>
          <xs:attribute name="ref" type="xs:IDREF"/>
          <xs:attribute name="name" type="xs:QName"/>
          <xs:element name="item">
            <xs:complexType><xs:attribute name="kind" type="xs:string"/></xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private static string Attribute(string attributes, string name) =>
        $"{Source($"<e xmlns:t='urn:t' xmlns:p='urn:p' {attributes}/>")}/*/@{name}";

    private static string AttributeCall(string attributes, string name, string options = "") =>
        $"xsd-validator({{ 'schema': {Schema(AttributeSchemaText)}, 'return-error-details': true(){options} }})({Attribute(attributes, name)})";

    [Test]
    [Arguments("t:size='7'", "t:size", "attribute(t:size, xs:int)", "data($n) instance of xs:int and data($n) eq 7")]
    [Arguments("t:unit='cm'", "t:unit", "attribute(t:unit, xs:string)", "data($n) eq 'cm'")]
    [Arguments("t:unit=''", "t:size", "", "")]
    [Arguments("t:list='a b'", "t:list", "attribute(t:list)", "count(data($n)) eq 2")]
    [Arguments("t:ref='nowhere'", "t:ref", "attribute(t:ref)", "data($n) instance of xs:IDREF")]
    [Arguments("t:name='p:x'", "t:name", "attribute(t:name)", "namespace-uri-from-QName(data($n)) eq 'urn:p'")]
    public async Task Attribute_Strict_DeclaredAndValid_IsTypedAndParentless(
        string attributes,
        string name,
        string type,
        string check
    )
    {
        ArgumentNullException.ThrowIfNull(type);

        var call = AttributeCall(attributes, name);
        if (type.Length == 0)
        {
            await AssertTrue($"empty({call})", Empty);
            return;
        }

        await AssertTrue(
            $"let $r := {call} let $n := $r?typed-node return ($r?is-valid and empty($r?error-details) "
                + $"and $n instance of {type} and empty($n/parent::node()) and {check})",
            Empty
        );
    }

    [Test]
    [Arguments("t:size='70'", "t:size")]
    [Arguments("t:size='x'", "t:size")]
    [Arguments("t:unit='mm'", "t:unit")]
    [Arguments("t:name='q:x'", "t:name")]
    [Arguments("t:other='1'", "t:other")]
    [Arguments("kind='a'", "kind")]
    public async Task Attribute_Strict_InvalidOrNotGloballyDeclared_IsInvalidWithAnIssue(
        string attributes,
        string name
    ) =>
        await AssertTrue(
            $"let $r := {AttributeCall(attributes, name)} return (not($r?is-valid) and empty($r?typed-node) and exists($r?error-details?message))",
            Empty
        );

    [Test]
    public async Task Attribute_Lax_AssessesTheDeclaredAndLeavesTheUndeclaredUntyped(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string Lax = ", 'validation-mode': 'lax'";

        await AssertTrue(
            $"let $r := {AttributeCall("t:other='1'", "t:other", Lax)} let $n := $r?typed-node return ($r?is-valid "
                + "and data($n) instance of xs:untypedAtomic and $n eq '1' and empty($n/parent::node()) and node-name($n) eq xs:QName('t:other'))",
            Empty
        );
        await AssertTrue($"data({AttributeCall("t:size='7'", "t:size", Lax)}?typed-node) instance of xs:int", Empty);
        await AssertTrue($"not({AttributeCall("t:size='70'", "t:size", Lax)}?is-valid)", Empty);
    }

    [Test]
    public async Task Attribute_ByType_AssessesTheValueAgainstTheNamedType(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string Small = ", 'type': xs:QName('t:small')";

        await AssertTrue(
            $"let $r := {AttributeCall("any='7'", "any", Small)} return ($r?is-valid "
                + "and $r?typed-node instance of attribute(any, xs:int) and data($r?typed-node) instance of xs:int)",
            Empty
        );
        await AssertTrue($"not({AttributeCall("any='70'", "any", Small)}?is-valid)", Empty);
        await AssertTrue(
            $"let $r := {AttributeCall("any=''", "any", ", 'type': xs:QName('xs:string')")} return ($r?is-valid and data($r?typed-node) instance of xs:string)",
            Empty
        );
        await AssertTrue(
            $"let $r := {AttributeCall("any='7'", "any", ", 'type': xs:QName('t:box')")} return (not($r?is-valid) and exists($r?error-details?message))",
            Empty
        );
    }

    [Test]
    public async Task Attribute_ReturnTypedNodeFalse_HasNoTypedNode(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await AssertTrue(
            $"let $r := {AttributeCall("t:size='7'", "t:size", ", 'return-typed-node': false()")} return ($r?is-valid and empty($r?typed-node))",
            Empty
        );
    }

    [Test]
    public async Task Attribute_ParentlessOperand_IsValidated(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $v := xsd-validator({{ 'schema': {Schema(AttributeSchemaText)} }}) "
            + $"return $v($v({Attribute("t:size='7'", "t:size")})?typed-node)?is-valid";

        await AssertTrue(call, Empty);
    }

    [Test]
    [Arguments("schemaLocation", "urn:t http://example.test/s.xsd")]
    [Arguments("noNamespaceSchemaLocation", "http://example.test/s.xsd")]
    [Arguments("type", "xs:int")]
    [Arguments("nil", "true")]
    public async Task Attribute_OfTheSchemaInstanceNamespace_LoadsNothing(string name, string value)
    {
        var resolver = new MapResolver([]);
        var attributes =
            $"xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xmlns:xs='http://www.w3.org/2001/XMLSchema' xsi:{name}='{value}'";
        var operand = $"{Source($"<e {attributes}/>")}/*/@*";

        var result = Run(
            $"xsd-validator({{ 'use-xsi-schema-location': true(), 'trust-external': true() }})({operand})?is-valid",
            Empty,
            resolver
        );

        await Assert.That(result[0].TryGetBoolean(out var flag) && flag).IsTrue();
        await Assert.That(resolver.Requests).IsEmpty();
    }

    [Test]
    public async Task WithoutAValidatorOfTheHost_IsFodc0009(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Code("xsd-validator()", null)).IsEqualTo("FODC0009");
        await Assert.That(Code($"xsd-validator({{ 'schema': {Schema(SchemaText)} }})", null)).IsEqualTo("FODC0009");
    }

    [Test]
    public async Task OperandThatIsNoDocumentOrElementOrAttribute_IsXpty0004(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var validator = $"xsd-validator({{ 'schema': {Schema(SchemaText)} }})";

        await Assert.That(Code($"{validator}(1)", Empty)).IsEqualTo("XPTY0004");
        await Assert.That(Code($"{validator}({Source("<a>x</a>")}//text())", Empty)).IsEqualTo("XPTY0004");
        await Assert.That(Code($"{validator}(({Source(Valid)}/*, {Source(Valid)}/*))", Empty)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("1")]
    [Arguments("1.0")]
    [Arguments("1.1")]
    [Arguments("xs:double('1.1')")]
    [Arguments("xs:untypedAtomic('1.0')")]
    public async Task XsdVersion_AcceptsNumbersOfEveryNumericType(string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        var call = $"xsd-validator({{ 'xsd-version': {version} }})({Source(Valid)}/*)?is-valid";

        var value = Run(call, Imported);

        await Assert.That(value[0].TryGetBoolean(out var flag) && flag).IsTrue();
    }

    [Test]
    public async Task UntypedFlagValues_AreCast_AndAnImportedSchemaSurvivesARecompileForVersion11(
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        var call =
            "let $r := xsd-validator({ 'xsd-version': 1.1, 'return-typed-node': xs:untypedAtomic('false') })"
            + $"({Source(Valid)}/*) return ($r?is-valid and empty($r?typed-node))";

        await AssertTrue(call, Imported);
    }

    [Test]
    public async Task SchemaLocation_RelativeWithoutAStaticBaseUri_IsFodc0015(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Code("xsd-validator({ 'schema-location': xs:anyURI('s.xsd') })", Empty, new MapResolver([])))
            .IsEqualTo("FODC0015");
    }

    [Test]
    public async Task ErrorDetails_CarryTheLocation(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var call =
            $"let $r := xsd-validator({{ 'schema': {Schema(SchemaText)}, 'return-error-details': true() }})({Source(Invalid)}/*) "
            + "return exists($r?error-details?location)";

        await AssertTrue(call, Empty);
    }

    [Test]
    public async Task TypeOption_ThatIsNoQName_AndAnEmptyType_AreHandled(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Code("xsd-validator({ 'type': 5 })", Empty)).IsEqualTo("XPTY0004");
        await Assert.That(Code("xsd-validator({ 'type': () })", Empty)).IsEmpty();
    }

    private sealed class MapResolver(Dictionary<string, string> documents) : IXPathResourceResolver
    {
        public List<string> Requests { get; } = [];

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = request.ResolvedUri ?? request.Reference;
            Requests.Add(key);
            return documents.TryGetValue(key, out var text)
                ? ResourceResult.Found(Encoding.UTF8.GetBytes(text), key)
                : ResourceResult.NotFound();
        }
    }
}
