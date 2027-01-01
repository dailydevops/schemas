namespace NetEvolve.Schemas.XQuery.Tests.Integration.Validate;

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// The validate expression uses the schema of the <c>import schema</c> declarations of the query (#3521, slice 2): the documents the host resolver returned, and
/// nothing else. A query without an import keeps the schema of the host validator. No import reaches a resource the host did not already serve.
/// </summary>
public class ValidateImportedSchemaTests
{
    private const string HostSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:h" xmlns="urn:h" elementFormDefault="qualified">
          <xs:element name="hroot" type="xs:int"/>
        </xs:schema>
        """;

    private const string ImportedSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:i" xmlns="urn:i" elementFormDefault="qualified">
          <xs:simpleType name="small"><xs:restriction base="xs:int"><xs:maxInclusive value="9"/></xs:restriction></xs:simpleType>
          <xs:element name="iroot" type="small"/>
        </xs:schema>
        """;

    private const string SecondSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:j" xmlns="urn:j" elementFormDefault="qualified">
          <xs:element name="jroot" type="xs:string"/>
        </xs:schema>
        """;

    private const string IncludingSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:k" xmlns="urn:k" elementFormDefault="qualified">
          <xs:include schemaLocation="file:///host.xsd"/>
          <xs:element name="kroot" type="xs:string"/>
        </xs:schema>
        """;

    private const string WrongNamespaceSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:other" xmlns="urn:other">
          <xs:element name="iroot" type="xs:string"/>
        </xs:schema>
        """;

    private sealed class Counter : IResourceResolver
    {
        public int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return ResourceResult.NotFound();
        }
    }

    private sealed class HostResolver : IXPathResourceResolver
    {
        public int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return ResourceResult.NotFound();
        }
    }

    private sealed class Schemas(Dictionary<string, string> documents) : IXQuerySchemaResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            return documents.TryGetValue(targetNamespace, out schemaSource);
        }
    }

    private static Dictionary<string, string> Documents() =>
        new()
        {
            ["urn:i"] = ImportedSchema,
            ["urn:j"] = SecondSchema,
            ["urn:k"] = IncludingSchema,
            ["urn:w"] = WrongNamespaceSchema,
            ["urn:broken"] = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element/></xs:schema>",
        };

    private static IXsdValidator HostValidator(Counter? counter = null)
    {
        var builder = SchemaValidator.ForXsd().AddSchema(HostSchema.AsMemory(), "file:///host.xsd");
        if (counter is not null)
        {
            _ = builder.WithResolver(counter);
        }

        return builder.Build();
    }

    private static readonly IXsdValidator ImportedValidator = SchemaValidator
        .ForXsd()
        .AddSchema(ImportedSchema.AsMemory(), "file:///i.xsd")
        .Build();

    private static string Run(
        string query,
        IXsdValidator? validator = null,
        HostResolver? resolver = null,
        bool withValidator = true
    )
    {
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V30)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaResolver(new Schemas(Documents()))
            .Build();
        var result = XQueryExpression.TryCompile(query, statics);
        if (result.Expression is not { } compiled)
        {
            return result.Diagnostic.Code;
        }

        using var context = new XQueryEvaluationContext { ResourceResolver = resolver };
        if (withValidator)
        {
            context.SchemaValidator = (validator ?? HostValidator()).ToXPathDocumentValidator();
        }

        try
        {
            var value = compiled.Evaluate(context);
            var text = new StringBuilder();
            for (var i = 0; i < value.Count; i++)
            {
                _ = text.Append(i == 0 ? string.Empty : " ");
                _ =
                    value[i].TryGetBoolean(out var flag) ? text.Append(flag ? "true" : "false")
                    : value[i].TryGetInteger(out var number)
                        ? text.Append(number.ToString(CultureInfo.InvariantCulture))
                    : text.Append(value[i].ToString());
            }

            return text.ToString();
        }
        catch (XQueryException failure)
        {
            return failure.Code;
        }
    }

    private const string ImportI = "import schema namespace i = 'urn:i'; ";

    [Test]
    public async Task Validate_WithAnImport_UsesTheImportedSchemaNotTheHostSchema()
    {
        // The host validator knows urn:h only; the element of urn:i is valid because the query imported its schema.
        await Assert
            .That(Run(ImportI + "validate strict { <i:iroot>5</i:iroot> } instance of element(i:iroot)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "data(validate strict { <i:iroot>5</i:iroot> }) instance of xs:int"))
            .IsEqualTo("true");
        await Assert.That(Run(ImportI + "validate strict { <i:iroot>50</i:iroot> }")).IsEqualTo("XQDY0027");

        // The schema of the host is not in use while the query imports another one.
        await Assert
            .That(Run(ImportI + "declare namespace h = 'urn:h'; validate strict { <h:hroot>5</h:hroot> }"))
            .IsEqualTo("XQDY0084");
    }

    [Test]
    public async Task Validate_WithoutAnImport_UsesTheSchemaOfTheHostValidator()
    {
        await Assert
            .That(
                Run("declare namespace h = 'urn:h'; data(validate strict { <h:hroot>5</h:hroot> }) instance of xs:int")
            )
            .IsEqualTo("true");
        await Assert
            .That(Run("declare namespace i = 'urn:i'; validate strict { <i:iroot>5</i:iroot> }"))
            .IsEqualTo("XQDY0084");
    }

    [Test]
    public async Task ValidateType_AnImportedType_IsFoundAndAnUnknownTypeIsXQST0104()
    {
        await Assert
            .That(Run(ImportI + "data(validate type i:small { <v>5</v> }) instance of xs:int"))
            .IsEqualTo("true");
        await Assert.That(Run(ImportI + "validate type i:small { <v>50</v> }")).IsEqualTo("XQDY0027");
        await Assert.That(Run(ImportI + "validate type i:nope { <v>5</v> }")).IsEqualTo("XQST0104");
    }

    [Test]
    public async Task Validate_WithTwoImports_UsesBothSchemas()
    {
        var query =
            ImportI
            + "import schema namespace j = 'urn:j'; "
            + "(validate strict { <i:iroot>5</i:iroot> } instance of element(i:iroot), validate strict { <j:jroot>x</j:jroot> } instance of element(j:jroot))";

        await Assert.That(Run(query)).IsEqualTo("true true");
    }

    [Test]
    public async Task Validate_WithTwoHintsThatYieldTheSameDocument_StillValidates() =>
        // Two hints that yield the same document do not define its components twice.
        await Assert
            .That(
                Run(
                    "import schema namespace i = 'urn:i' at 'a.xsd', 'b.xsd'; validate strict { <i:iroot>5</i:iroot> } instance of element(i:iroot)"
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task Validate_WithTheSameSchemaInTheHostAndTheImport_Validates() =>
        await Assert
            .That(
                Run(
                    ImportI + "validate strict { <i:iroot>5</i:iroot> } instance of element(i:iroot)",
                    ImportedValidator
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task Validate_WithAnImportedSchemaThatIncludes_LoadsNothing()
    {
        // The include names the schema document of the host validator; the import compiles alone, so the request is denied without reaching a resolver,
        // and the components of the named document are not in the schema.
        var hostCounter = new Counter();
        var queryResolver = new HostResolver();

        var result = Run(
            "import schema namespace k = 'urn:k'; validate strict { <k:kroot>x</k:kroot> } instance of element(k:kroot)",
            HostValidator(hostCounter),
            queryResolver
        );
        var included = Run(
            "import schema namespace k = 'urn:k'; declare namespace h = 'urn:h'; validate strict { <h:hroot>5</h:hroot> }",
            HostValidator(hostCounter),
            queryResolver
        );

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(included).IsEqualTo("XQDY0084");
        await Assert.That(hostCounter.Requests).IsEqualTo(0);
        await Assert.That(queryResolver.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_WithAnImportedSchemaThatDoesNotCompile_IsXQST0059() =>
        await Assert
            .That(Run("import schema namespace b = 'urn:broken'; validate lax { <b:x/> }"))
            .IsEqualTo("XQST0059");

    [Test]
    public async Task Validate_WithADocumentOfAnotherTargetNamespace_IsXQST0059() =>
        await Assert.That(Run("import schema namespace w = 'urn:w'; validate lax { <w:x/> }")).IsEqualTo("XQST0059");

    [Test]
    public async Task Validate_WithAnImportAndAnXsiSchemaLocationHint_LoadsNothing()
    {
        var queryResolver = new HostResolver();
        var hostCounter = new Counter();

        var result = Run(
            ImportI
                + "validate strict { <i:iroot xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:schemaLocation='urn:o http://example.invalid/o.xsd'>5</i:iroot> } instance of element(i:iroot)",
            HostValidator(hostCounter),
            queryResolver
        );

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(queryResolver.Requests).IsEqualTo(0);
        await Assert.That(hostCounter.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_WithAnImportAndNoValidator_IsXQST0075() =>
        await Assert
            .That(Run(ImportI + "validate strict { <i:iroot>5</i:iroot> }", withValidator: false))
            .IsEqualTo("XQST0075");

    [Test]
    public async Task Validate_RepeatedInALoop_ValidatesEveryItem() =>
        await Assert
            .That(
                Run(
                    ImportI
                        + "count(for $n in 1 to 5 return validate strict { element { QName('urn:i', 'iroot') } { $n } })"
                )
            )
            .IsEqualTo("5");
}
