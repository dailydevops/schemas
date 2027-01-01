namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>
/// The XQuery 3.x runs opt in to schema awareness per case (#3521): a case gets the opt-in unless it describes a processor without the feature, and the schema
/// documents it can import are those of its environment and nothing else.
/// </summary>
public class Qt3Xq10SchemaOptInTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns="urn:t" elementFormDefault="qualified">
          <xs:element name="root" type="xs:int"/>
        </xs:schema>
        """;

    private const string EnvironmentWithSchema =
        "<environment name=\"s\"><schema uri=\"urn:t\" file=\"t.xsd\"/></environment>";

    private static CaseOutcome Run(
        string query,
        string assertion,
        XQueryVersion level,
        string environment = "",
        string dependencies = ""
    )
    {
        using var directory = new TempDirectory();
        var reference = environment.Length == 0 ? string.Empty : "<environment ref=\"s\"/>";
        var body =
            environment
            + $"<test-case name=\"c1\">{reference}{dependencies}<test><![CDATA[{query}]]></test><result>{assertion}</result></test-case>";
        var root = WriteSuite(directory, ("set", body));
        File.WriteAllText(Path.Combine(directory.Path, "t.xsd"), Schema);

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];
        return Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, level)).Outcome;
    }

    // The case of the catalog: a lax validation of a document, and fn:id over the typed result, with an environment that has no schema.
    private const string IdQuery = """
        let $emp := validate lax { document { <employee xml:id="ID1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xs="http://www.w3.org/2001/XMLSchema"><empnr xsi:type="xs:ID">E1</empnr></employee> } }
        return $emp/id('ID1')/name()
        """;

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Evaluate_ValidateLax_RunsWhenTheCaseDoesNotDescribeAProcessorWithoutTheFeature(
        XQueryVersion level
    ) =>
        await Assert
            .That(Run(IdQuery, "<assert-string-value>employee</assert-string-value>", level))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Evaluate_ACaseThatExpectsTheMissingFeature_KeepsPassing(XQueryVersion level)
    {
        await Assert
            .That(Run("validate lax { <a/> }", "<error code=\"XQST0075\"/>", level))
            .IsEqualTo(CaseOutcome.Pass);
        await Assert
            .That(
                Run(
                    "import schema 'urn:none'; 1",
                    "<any-of><error code=\"XQST0009\"/><error code=\"XQST0059\"/></any-of>",
                    level
                )
            )
            .IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Evaluate_ACaseWithoutTheSchemaFeature_GetsNoOptIn()
    {
        var dependency = "<dependency type=\"feature\" value=\"schemaValidation\" satisfied=\"false\"/>";

        await Assert
            .That(
                Run("validate lax { <a/> }", "<error code=\"XQST0075\"/>", XQueryVersion.V31, dependencies: dependency)
            )
            .IsEqualTo(CaseOutcome.Pass);
        await Assert
            .That(
                Run(
                    "validate lax { <a/> } instance of element()",
                    "<assert-true/>",
                    XQueryVersion.V31,
                    dependencies: dependency
                )
            )
            .IsEqualTo(CaseOutcome.Fail);
    }

    [Test]
    public async Task Evaluate_ImportSchema_IsServedFromTheSchemasOfTheEnvironment() =>
        await Assert
            .That(
                Run(
                    "import schema namespace t = 'urn:t'; data(validate strict { <t:root>5</t:root> }) instance of xs:int",
                    "<assert-true/>",
                    XQueryVersion.V31,
                    EnvironmentWithSchema
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_ImportSchema_OfANamespaceTheEnvironmentLacks_IsXQST0059() =>
        await Assert
            .That(Run("import schema namespace t = 'urn:t'; 1", "<error code=\"XQST0059\"/>", XQueryVersion.V31))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_ImportSchema_WithALocationHint_DoesNotReadTheHint() =>
        await Assert
            .That(
                Run(
                    "import schema namespace t = 'urn:t' at 'http://example.invalid/t.xsd'; 1",
                    "<error code=\"XQST0059\"/>",
                    XQueryVersion.V31
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_UnderXQuery10_ValidateStaysRejected() =>
        await Assert
            .That(Run("validate lax { <a/> }", "<error code=\"XQST0075\"/>", XQueryVersion.V10))
            .IsEqualTo(CaseOutcome.Pass);
}
