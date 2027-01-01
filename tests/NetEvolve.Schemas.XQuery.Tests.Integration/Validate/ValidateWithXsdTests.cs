namespace NetEvolve.Schemas.XQuery.Tests.Integration.Validate;

using System.Globalization;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.Xsd;

/// <summary>The validate expression against a real XSD validator of the host (#3521): typed results, the error codes, and no load beyond the operand.</summary>
public class ValidateWithXsdTests
{
    private const string SchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns="urn:t" elementFormDefault="qualified">
          <xs:simpleType name="small"><xs:restriction base="xs:int"><xs:maxInclusive value="9"/></xs:restriction></xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="item" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:attribute name="key" type="xs:ID"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="ref" minOccurs="0" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:attribute name="to" type="xs:IDREF"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="n" type="small" minOccurs="0"/>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Valid = "<root xmlns='urn:t'><item key='a1'/><ref to='a1'/></root>";

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(SchemaText.AsMemory(), "file:///imported.xsd")
        .Build();

    private sealed class Schemas : IXQuerySchemaResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            schemaSource = SchemaText;
            return true;
        }
    }

    private sealed class RecordingResolver : IXPathResourceResolver
    {
        public int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return ResourceResult.NotFound();
        }
    }

    private static XQueryExpression Compile(string query, bool optIn = true)
    {
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V30)
            .WithNamespace("t", "urn:t")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaResolver(optIn ? new Schemas() : null)
            .Build();
        return XQueryExpression.Compile(query, statics);
    }

    // The items of the result as text: the number of the items of a node sequence, or the atomized value.
    private static string Run(
        string query,
        string source = Valid,
        IXPathDocumentValidator? validator = null,
        IXPathResourceResolver? resolver = null
    )
    {
        var compiled = Compile(query);
        using var context = new XQueryEvaluationContext
        {
            SchemaValidator = validator ?? Validator.ToXPathDocumentValidator(),
            ResourceResolver = resolver,
        };
        var tree = XmlDocumentLoader.LoadFromMemory(Encoding.UTF8.GetBytes(source));
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));
        try
        {
            var result = compiled.Evaluate(context);
            var text = new StringBuilder();
            for (var i = 0; i < result.Count; i++)
            {
                _ = text.Append(i == 0 ? string.Empty : " ");
                _ =
                    result[i].TryGetBoolean(out var flag) ? text.Append(flag ? "true" : "false")
                    : result[i].TryGetInteger(out var number)
                        ? text.Append(number.ToString(CultureInfo.InvariantCulture))
                    : text.Append(result[i].ToString());
            }

            return text.ToString();
        }
        catch (XQueryException failure)
        {
            return failure.Code;
        }
    }

    [Test]
    public async Task Validate_AValidDocument_IsAccepted() =>
        await Assert.That(Run("validate strict { . } instance of document-node()")).IsEqualTo("true");

    [Test]
    public async Task Id_OverAValidatedDocument_FindsTheElementWithAnIdTypedAttribute()
    {
        await Assert.That(Run("count(id('a1', validate strict { . }))")).IsEqualTo("1");
        await Assert.That(Run("count(id('a1', validate lax { . }))")).IsEqualTo("1");
    }

    [Test]
    public async Task Id_OverAValidatedDocument_FindsTheElementWithAnXmlIdAttribute()
    {
        // The xml:id attribute is an ID through its name, so the typed copy keeps it, although the schema declares nothing for it.
        const string source = "<other xml:id='x1'/>";

        await Assert.That(Run("count(id('x1', validate lax { . }))", source)).IsEqualTo("1");
        await Assert.That(Run("count(element-with-id('x1', validate lax { . }))", source)).IsEqualTo("1");

        // The operand itself stays untyped: a node that no validation returned has no such ID.
        await Assert.That(Run("count(id('x1', .))", source)).IsEqualTo("0");
    }

    [Test]
    public async Task Id_OverTheUnvalidatedOperand_StaysUntyped() =>
        await Assert.That(Run("count(id('a1', .))")).IsEqualTo("0");

    [Test]
    public async Task Idref_OverAValidatedDocument_FindsTheAttributeWithAnIdrefType() =>
        await Assert.That(Run("count(idref('a1', validate strict { . }))")).IsEqualTo("1");

    [Test]
    public async Task ElementWithId_OverAValidatedDocument_FindsTheElement()
    {
        await Assert.That(Run("count(element-with-id('a1', validate strict { . }))")).IsEqualTo("1");
        await Assert.That(Run("count(element-with-id('a1', .))")).IsEqualTo("0");
    }

    [Test]
    public async Task ValidateStrict_ALocalElement_IsXQDY0084() =>
        await Assert.That(Run("validate strict { /*:root/*:item }")).IsEqualTo("XQDY0084");

    [Test]
    public async Task Validate_TheRootElement_ReturnsTheTypedElement() =>
        await Assert
            .That(
                Run(
                    "data((validate strict { /*:root })/*:n) instance of xs:int",
                    "<root xmlns='urn:t'><item/><n>5</n></root>"
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task Validate_TheOperand_StaysUntyped() =>
        await Assert
            .That(
                Run(
                    "let $v := validate strict { /*:root } return (data(/*:root/*:n) instance of xs:untypedAtomic) and (data($v/*:n) instance of xs:int)",
                    "<root xmlns='urn:t'><item/><n>5</n></root>"
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task Validate_AnInvalidInstance_IsXQDY0027() =>
        await Assert
            .That(Run("validate strict { . }", "<root xmlns='urn:t'><item/><n>50</n></root>"))
            .IsEqualTo("XQDY0027");

    [Test]
    [Arguments("validate strict { . }")]
    [Arguments("validate strict { /*:root }")]
    public async Task Validate_WithADanglingIdref_IsXQDY0027(string query) =>
        await Assert
            .That(Run(query, "<root xmlns='urn:t'><item key='a1'/><ref to='missing'/></root>"))
            .IsEqualTo("XQDY0027");

    [Test]
    public async Task ValidateStrict_AnUndeclaredRoot_IsXQDY0084() =>
        await Assert.That(Run("validate strict { . }", "<other xmlns='urn:t'/>")).IsEqualTo("XQDY0084");

    [Test]
    public async Task ValidateLax_AnUndeclaredRoot_IsAccepted() =>
        await Assert
            .That(Run("validate lax { . } instance of document-node()", "<other xmlns='urn:t'/>"))
            .IsEqualTo("true");

    [Test]
    public async Task ValidateType_AValidValue_IsAccepted() =>
        await Assert.That(Run("data(validate type t:small { <v>5</v> }) instance of xs:int")).IsEqualTo("true");

    [Test]
    public async Task ValidateType_AnInvalidValue_IsXQDY0027() =>
        await Assert.That(Run("validate type t:small { <v>50</v> }")).IsEqualTo("XQDY0027");

    [Test]
    public async Task ValidateType_AnUnknownType_IsXQST0104() =>
        await Assert.That(Run("validate type t:nope { <v>5</v> }")).IsEqualTo("XQST0104");

    [Test]
    public async Task Validate_WithAnXsiSchemaLocationHint_LoadsNothing()
    {
        var resolver = new RecordingResolver();
        var source =
            "<root xmlns='urn:t' xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:schemaLocation='urn:o http://example.invalid/o.xsd'><item/></root>";

        var result = Run("validate strict { . } instance of document-node()", source, resolver: resolver);

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_WithoutTheOptIn_StaysXQST0075(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XQueryExpression.TryCompile(
            "validate strict { . }",
            XQueryStaticContext.Default.ToBuilder().WithVersion(XQueryVersion.V30).Build(),
            cancellationToken
        );

        await Assert.That(result.Expression).IsNull();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XQST0075");
    }
}
