namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>The XQuery engine behind the runner seam, on hand-written catalog fragments; no network.</summary>
public class Qt3Xq10EngineTests
{
    private const string Environment =
        "<environment name=\"e\"><namespace prefix=\"p\" uri=\"urn:p\"/><source role=\".\" file=\"doc.xml\"/></environment>";

    private static CaseOutcome Run(
        string query,
        string assertion,
        string? document = null,
        XQueryVersion level = XQueryVersion.V10
    )
    {
        using var directory = new TempDirectory();
        var body =
            (document is null ? string.Empty : Environment)
            + $"<test-case name=\"c1\">{(document is null ? string.Empty : "<environment ref=\"e\"/>")}<test><![CDATA[{query}]]></test><result>{assertion}</result></test-case>";
        var root = WriteSuite(directory, ("set", body));
        if (document is not null)
        {
            File.WriteAllText(Path.Combine(directory.Path, "doc.xml"), document);
        }

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];
        return Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, level)).Outcome;
    }

    [Test]
    [Arguments(XQueryVersion.V10, CaseOutcome.Fail)]
    [Arguments(XQueryVersion.V30, CaseOutcome.Pass)]
    public async Task Evaluate_StringConcatenation_NeedsTheXQuery30Level(XQueryVersion level, CaseOutcome outcome) =>
        await Assert
            .That(Run("'a' || 'b'", "<assert-string-value>ab</assert-string-value>", level: level))
            .IsEqualTo(outcome);

    [Test]
    [Arguments(XQueryVersion.V10, CaseOutcome.Fail)]
    [Arguments(XQueryVersion.V30, CaseOutcome.Fail)]
    [Arguments(XQueryVersion.V31, CaseOutcome.Pass)]
    public async Task Evaluate_MapConstructor_NeedsTheXQuery31Level(XQueryVersion level, CaseOutcome outcome) =>
        await Assert.That(Run("map { 'a': 1 }?a", "<assert-eq>1</assert-eq>", level: level)).IsEqualTo(outcome);

    [Test]
    public async Task Evaluate_XQuery31AssertionExpression_IsCompiledUnderTheLevelOfTheRun() =>
        await Assert
            .That(Run("(1, 2)", "<assert>array { $result } = [1, 2]</assert>", level: XQueryVersion.V31))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_DecimalFormatOfTheEnvironment_IsBound()
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            (
                "set",
                "<test-case name=\"c1\"><environment><decimal-format decimal-separator=\"!\"/></environment><test>format-number(1.5, '0!0')</test><result><assert-string-value>1!5</assert-string-value></result></test-case>"
            )
        );

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];

        await Assert
            .That(Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, XQueryVersion.V31)).Outcome)
            .IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Evaluate_BodyOnlyQuery_ReturnsTheValueOfTheXPathExpression() =>
        await Assert.That(Run("1 + 1", "<assert-eq>2</assert-eq>")).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_VersionDeclarationAndStringLiteralRules_AreThoseOfXQuery() =>
        await Assert
            .That(Run("xquery version \"1.0\"; \"a&amp;b\"", "<assert-string-value>a&amp;b</assert-string-value>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_ContextItemOfTheEnvironment_IsBound() =>
        await Assert
            .That(Run("count(/doc/a)", "<assert-eq>2</assert-eq>", "<doc><a/><a/></doc>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_AssertionOverASingleAtomicResult_ReadsItAsTheContextItem() =>
        await Assert
            .That(Run("5", "<assert>. = 5 and string(.) = '5'</assert>", level: XQueryVersion.V40))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    [Arguments("<result><e3/></result>", "<assert>self::result[child::e3]</assert>")]
    [Arguments("map { 'a': 1 }", "<assert>?a = 1</assert>")]
    public async Task Evaluate_AssertionOverASingleResultUnderXQuery40_ReadsItAsTheContextItemDespiteASourceOfTheEnvironment(
        string query,
        string assertion
    ) => await Assert.That(Run(query, assertion, "<doc><a/><a/></doc>", XQueryVersion.V40)).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_AssertionOverASingleNodeResultUnderXQuery31_KeepsTheSourceOfTheEnvironmentAsTheContextItem() =>
        await Assert
            .That(Run("<result/>", "<assert>exists(/doc)</assert>", "<doc><a/></doc>", XQueryVersion.V31))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_ManyModulesLoadedAtRunTimeUnderXQuery40_AreNotBoundByTheDefaultLimitOfTheLibrary() =>
        await Assert
            .That(
                Run(
                    "sum(for $i in 1 to 100 return load-xquery-module('http://m.ns/', { 'content': 'module namespace m = \"http://m.ns/\"; declare variable $m:v := ' || $i || ';' })?variables?*)",
                    "<assert-eq>5050</assert-eq>",
                    level: XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_AssertionOverASequenceResult_HasNoContextItem() =>
        await Assert
            .That(Run("(1, 2)", "<assert>empty(.)</assert>", level: XQueryVersion.V40))
            .IsNotEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_NamespaceOfTheEnvironment_IsDeclared() =>
        await Assert
            .That(Run("count(/doc/p:a)", "<assert-eq>1</assert-eq>", "<doc xmlns:p=\"urn:p\"><p:a/></doc>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_DynamicError_IsTheErrorCodeOfTheSpecification() =>
        await Assert.That(Run("1 div 0", "<error code=\"FOAR0001\"/>")).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_StaticError_IsTheErrorCodeOfTheSpecification() =>
        await Assert.That(Run("xquery version \"3.0\"; 1", "<error code=\"XQST0031\"/>")).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_UnsupportedSyntax_IsNeverAWildcardErrorPass() =>
        // A query that does not parse is XPST0003, a specific code, so error code="*" would pass, but an assertion of another value fails.
        await Assert.That(Run("@@", "<assert-xml><![CDATA[<a/>]]></assert-xml>")).IsEqualTo(CaseOutcome.Fail);

    [Test]
    public async Task Evaluate_DirectCommentConstructor_IsEvaluated() =>
        await Assert
            .That(Run("<a><!-- c --></a>", "<assert-xml><![CDATA[<a><!-- c --></a>]]></assert-xml>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_DirectElementConstructor_IsEvaluated() =>
        await Assert
            .That(Run("<a b=\"{1 + 1}\">x</a>", "<assert-xml><![CDATA[<a b=\"2\">x</a>]]></assert-xml>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_AssertionExpression_SeesTheResultVariable() =>
        await Assert.That(Run("(1, 2, 3)", "<assert>count($result) = 3</assert>")).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_PrefixesNoneDeclared_AreNotPredeclaredBeyondTheStaticContext() =>
        // math is not predeclared in XQuery 1.0, so the use of an undeclared prefix is XPST0081.
        await Assert.That(Run("math:pi() gt 3", "<error code=\"XPST0081\"/>")).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_CaseWithoutStaticBaseUri_HasTheTestSetFileAsStaticBaseUri() =>
        await Assert
            .That(Run("ends-with(static-base-uri(), '/set.xml')", "<assert-true/>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_RelativeBaseUriDeclaration_IsResolvedAgainstTheTestSetFile() =>
        await Assert
            .That(Run("declare base-uri \"abc\"; ends-with(static-base-uri(), '/abc')", "<assert-true/>"))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_EmptyBaseUriDeclaration_KeepsTheTestSetFileAsStaticBaseUri() =>
        await Assert
            .That(Run("declare base-uri \"\"; ends-with(static-base-uri(), '/set.xml')", "<assert-true/>"))
            .IsEqualTo(CaseOutcome.Pass);

    // The catalog check loads every test-set file with doc(), far more than the default limit of 16 resolver requests; here 20 synthetic
    // test-set files stand in for the catalog.
    private static CaseOutcome RunSuiteWalk(string testSet, string caseName)
    {
        using var directory = new TempDirectory();
        var documents = Enumerable.Range(0, 20).Select(i => $"doc{i}").ToArray();
        var query = $"count({string.Join(" | ", documents.Select(d => $"doc('{d}.xml')"))})";
        var sets = documents
            .Select(d => (d, string.Empty))
            .Append(
                (
                    testSet,
                    $"<test-case name=\"{caseName}\"><test><![CDATA[{query}]]></test><result><assert-eq>20</assert-eq></result></test-case>"
                )
            )
            .ToArray();
        var root = WriteSuite(directory, sets);

        var testCase = Qt3CatalogReader.Read(root).Single(set => set.Name == testSet).Cases[0];
        return Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, XQueryVersion.V10)).Outcome;
    }

    [Test]
    [Arguments("Catalog001")]
    [Arguments("Catalog003")]
    [Arguments("Catalog004")]
    [Arguments("Catalog005")]
    [Arguments("Catalog006")]
    [Arguments("Catalog007")]
    [Arguments("Catalog008")]
    [Arguments("Catalog009")]
    [Arguments("Catalog010")]
    [Arguments("Catalog011")]
    [Arguments("Catalog012")]
    [Arguments("Catalog013")]
    [Arguments("Catalog014")]
    public async Task Evaluate_CatalogCheckCase_LoadsTheSuiteFilesBeyondTheDefaultLimit(string caseName) =>
        await Assert.That(RunSuiteWalk("app-CatalogCheck", caseName)).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_CaseOfAnotherTestSet_KeepsTheDefaultLimitAndServesNoSuiteFile() =>
        await Assert.That(RunSuiteWalk("fn-doc", "Catalog001")).IsNotEqualTo(CaseOutcome.Pass);

    // A file beside the test-set file, and optionally one in the directory above the suite.
    private static CaseOutcome RunWithFile(
        string query,
        string assertion,
        XQueryVersion level,
        string name,
        string text,
        string environment = ""
    )
    {
        using var directory = new TempDirectory();
        var body =
            $"<test-case name=\"c1\">{environment}<test><![CDATA[{query}]]></test><result>{assertion}</result></test-case>";
        var root = WriteSuite(directory, ("set", body));
        File.WriteAllText(Path.Combine(directory.Path, name), text);

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];
        return Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, level)).Outcome;
    }

    [Test]
    [Arguments(XQueryVersion.V30, CaseOutcome.Pass)]
    [Arguments(XQueryVersion.V31, CaseOutcome.Pass)]
    [Arguments(XQueryVersion.V10, CaseOutcome.Fail)]
    public async Task Evaluate_RelativeTextReference_IsServedBelowTheTestSetDirectoryOfTheXQuery3Levels(
        XQueryVersion level,
        CaseOutcome outcome
    ) =>
        await Assert
            .That(
                RunWithFile(
                    "unparsed-text('data.txt')",
                    "<assert-string-value>hello</assert-string-value>",
                    level,
                    "data.txt",
                    "hello"
                )
            )
            .IsEqualTo(outcome);

    [Test]
    public async Task Evaluate_RelativeReferenceWithUndefinedStaticBaseUri_IsFOUT1170() =>
        await Assert
            .That(
                RunWithFile(
                    "unparsed-text('data.txt')",
                    "<error code=\"FOUT1170\"/>",
                    XQueryVersion.V31,
                    "data.txt",
                    "hello",
                    "<environment><static-base-uri uri=\"#UNDEFINED\"/></environment>"
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_RelativeJsonReference_IsServedBelowTheTestSetDirectory() =>
        await Assert
            .That(
                RunWithFile(
                    "json-doc('data.json')?a",
                    "<assert-eq>1</assert-eq>",
                    XQueryVersion.V31,
                    "data.json",
                    "{\"a\": 1}"
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_ReferenceAboveTheTestSetDirectory_IsNotServed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = $"outside-{Guid.NewGuid():N}.txt";
        var outside = Path.Combine(Path.GetTempPath(), name);
        await File.WriteAllTextAsync(outside, "secret", cancellationToken);
        try
        {
            var outcome = RunWithFile(
                $"unparsed-text('../{name}')",
                "<assert-string-value>secret</assert-string-value>",
                XQueryVersion.V31,
                "other.txt",
                "x"
            );

            await Assert.That(outcome).IsEqualTo(CaseOutcome.Fail);
        }
        finally
        {
            File.Delete(outside);
        }
    }
}
