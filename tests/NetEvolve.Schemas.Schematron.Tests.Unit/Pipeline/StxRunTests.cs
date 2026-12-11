namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Buffers;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>stx</c> binding (#69, slice 5a): the schema compiles with the streamable subset, the instance is streamed through an
/// <see cref="System.Xml.XmlReader"/>, and everything that needs the document model is a build error.
/// </summary>
public class StxRunTests
{
    private static string Stx(string body, string attributes = "") => Wrap(body, " queryBinding=\"stx\"" + attributes);

    private static string Rule(string items, string context = "a") =>
        $"<pattern id=\"p\"><rule id=\"r\" context=\"{context}\">{items}</rule></pattern>";

    private const string Required = "<assert id=\"a1\" test=\"@x\">x is required.</assert>";

    // The events between Begin and Finish.
    private static string[] Body(FakeReportSink sink) => [.. sink.Events.Skip(1).Take(sink.Events.Count - 2)];

    private static string Messages(ValidationResult result) =>
        string.Join("|", result.Issues.Select(issue => issue.Message));

    [Test]
    public async Task Validate_FailedAssertAndSuccessfulReport_AreFindings(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Build(Stx(Rule(Required + "<report id=\"r1\" test=\"@y\">y is set.</report>")));

        var result = Validate(validator, "<r><a/><a x=\"1\" y=\"2\"/></r>");

        await Assert.That(Messages(result)).IsEqualTo("x is required.|y is set.");
        await Assert.That(result.Issues[0].Severity).IsEqualTo(IssueSeverity.Error);
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.AssertionFailed);
        await Assert.That(result.Issues[1].Severity).IsEqualTo(IssueSeverity.Warning);
        await Assert.That(result.Issues[1].Code).IsEqualTo(SchematronDiagnosticCodes.ReportFired);
        await Assert.That(result.Issues[0].Location.Line).IsEqualTo(1);
        await Assert.That(result.Issues[0].Location.Source).IsEqualTo(InstanceSystemId);
    }

    [Test]
    public async Task Validate_EveryInputKind_GivesTheSameResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Build(Stx(Rule(Required)));
        var instance = "<r><a/></r>";

        foreach (var (kind, result) in ValidateSyncKinds(validator, instance))
        {
            await Assert.That(Messages(result)).IsEqualTo("x is required.").Because(kind);
        }
    }

    [Test]
    public async Task Validate_RuleWithoutMatch_IsValid(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Validate(Build(Stx(Rule(Required, "b"))), "<r><a/></r>");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_PatternTakesTheFirstMatchingRuleOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<pattern id=\"p\"><rule context=\"a\"><assert test=\"false()\">First.</assert></rule>"
                + "<rule context=\"a\"><assert test=\"false()\">Second.</assert></rule></pattern>"
        );

        var result = Validate(Build(schema), "<r><a/><a/></r>");

        await Assert.That(Messages(result)).IsEqualTo("First.|First.");
    }

    [Test]
    public async Task Validate_RuleThatMatchedBefore_SuppressesLaterRulesForTheNodeOnly(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<pattern id=\"p\"><rule context=\"r/a\"><assert test=\"false()\">Rooted.</assert></rule>"
                + "<rule context=\"a\"><assert test=\"false()\">Any.</assert></rule></pattern>"
        );

        var result = Validate(Build(schema), "<r><a/><b><a/></b></r>");

        await Assert.That(Messages(result)).IsEqualTo("Rooted.|Any.");
    }

    [Test]
    public async Task Validate_Group_FiresEveryMatchingRule(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<group id=\"g\"><rule context=\"a\"><assert test=\"false()\">First.</assert></rule>"
                + "<rule context=\"a\"><assert test=\"false()\">Second.</assert></rule></group>",
            " schematronEdition=\"2025\""
        );

        var result = Validate(Build(schema), "<r><a/></r>");

        await Assert.That(Messages(result)).IsEqualTo("First.|Second.");
    }

    [Test]
    public async Task Validate_RuleWithoutAssertion_StillFiresAndHidesLaterRules(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<pattern id=\"p\"><rule id=\"empty\" context=\"a\"/>"
                + "<rule id=\"late\" context=\"a\"><assert test=\"false()\">Late.</assert></rule></pattern>"
        );
        var sink = new FakeReportSink();

        var result = Builder(schema)
            .BuildNow()
            .WithReportSink(sink)
            .Validate("<a/>".AsSpan(), InstanceSystemId, cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(Body(sink)).IsEquivalentTo(["pattern:p", "rule:empty"]);
    }

    [Test]
    public async Task Validate_Patterns_RunOneAfterTheOther(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<pattern id=\"p1\"><rule id=\"r1\" context=\"a\"><assert id=\"a1\" test=\"false()\">One.</assert></rule></pattern>"
                + "<pattern id=\"p2\"><rule id=\"r2\" context=\"a\"><report id=\"a2\" test=\"true()\">Two.</report></rule></pattern>"
        );
        var sink = new FakeReportSink();

        var result = Builder(schema)
            .BuildNow()
            .WithReportSink(sink)
            .Validate("<r><a/><a/></r>".AsSpan(), null, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(4);
        await Assert
            .That(Body(sink))
            .IsEquivalentTo([
                "pattern:p1",
                "rule:r1",
                "assert:a1",
                "rule:r1",
                "assert:a1",
                "pattern:p2",
                "rule:r2",
                "report:a2",
                "rule:r2",
                "report:a2",
            ]);
    }

    [Test]
    public async Task Validate_Phase_SelectsThePatterns(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<phase id=\"only2\"><active pattern=\"p2\"/></phase>"
                + "<pattern id=\"p1\"><rule context=\"a\"><assert test=\"false()\">One.</assert></rule></pattern>"
                + "<pattern id=\"p2\"><rule context=\"a\"><assert test=\"false()\">Two.</assert></rule></pattern>"
        );

        var validator = Builder(schema).WithPhase("only2").BuildNow();

        await Assert.That(Messages(Validate(validator, "<a/>"))).IsEqualTo("Two.");
        await Assert.That(validator.EffectivePhase).IsEqualTo("only2");
    }

    [Test]
    public async Task Validate_PhaseWithoutActivePattern_ReportsNoActivePattern(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx("<phase id=\"none\"/>" + Rule(Required));
        var sink = new FakeReportSink();

        var result = Builder(schema)
            .WithPhase("none")
            .BuildNow()
            .WithReportSink(sink)
            .Validate("<a/>".AsSpan(), null, cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(sink.Events.Count(e => e.StartsWith("error:NES3501", StringComparison.Ordinal))).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_Message_RendersTextNameAndInlineMarkup(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            Rule("<assert test=\"false()\">Element <name/> has <emph>no</emph> <span class=\"c\">x</span>.</assert>")
        );

        var result = Validate(Build(schema), "<a/>");

        await Assert.That(Messages(result)).IsEqualTo("Element a has no x.");
    }

    [Test]
    public async Task Validate_AttributeContext_ReportsTheAttributeName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(Rule("<assert test=\"false()\">Bad <name/>.</assert>", "@x"));

        var result = Validate(Build(schema), "<a x=\"1\"/>");

        await Assert.That(Messages(result)).IsEqualTo("Bad x.");
    }

    [Test]
    public async Task Validate_StaticAnnotations_TravelOnTheFinding(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<pattern id=\"p\"><rule context=\"a\" role=\"rr\" flag=\"ff\"><assert test=\"false()\" severity=\"fatal\">Boom.</assert></rule></pattern>",
            " schematronEdition=\"2025\""
        );

        var kept = Validate(Builder(schema).WithSeverityFilter(["fatal"]).BuildNow(), "<a/>");
        var dropped = Validate(Builder(schema).WithSeverityFilter(["info"]).BuildNow(), "<a/>");

        await Assert.That(kept.Issues.Count).IsEqualTo(1);
        await Assert.That(dropped.Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_MalformedInstance_IsAnErrorIssue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sink = new FakeReportSink();

        var result = Builder(Stx(Rule(Required)))
            .BuildNow()
            .WithReportSink(sink)
            .Validate("<a><b></a>".AsSpan(), null, cancellationToken);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(2);
        await Assert.That(result.Issues[1].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
        await Assert.That(result.Issues[1].Severity).IsEqualTo(IssueSeverity.Error);
        await Assert.That(sink.Events.Any(e => e.StartsWith("error:", StringComparison.Ordinal))).IsTrue();
        await Assert.That(sink.Events[^1]).StartsWith("end:");
    }

    [Test]
    public async Task Validate_DocumentTypeDeclaration_IsAnErrorIssue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Validate(Build(Stx(Rule(Required))), "<!DOCTYPE a [<!ENTITY e 'v'>]><a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_InputOverTheLimit_IsAnErrorIssue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Builder(Stx(Rule(Required)))
            .WithLimits(ValidationLimits.Default.WithMaxInputSize(10))
            .BuildNow();

        var result = Validate(validator, "<a>" + new string('x', 100) + "</a>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Validate_DepthOverTheLimit_ReportsTheDepthLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Builder(Stx(Rule(Required))).WithLimits(ValidationLimits.Default.WithMaxDepth(6)).BuildNow();

        var refused = Validate(validator, "<a x=\"1\"><b><c><d><e><f><g/></f></e></d></c></b></a>");
        var allowed = Validate(validator, "<a x=\"1\"><b><c><d><e><f/></e></d></c></b></a>");

        await Assert.That(refused.Issues.Count).IsEqualTo(1);
        await Assert.That(refused.Issues[0].Code).IsEqualTo(CoreDiagnosticCodes.DepthLimitExceeded);
        await Assert.That(refused.Issues[0].Location.Line).IsEqualTo(1);
        await Assert.That(allowed.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_AttributesOverTheLimit_ReportsTheAttributeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Builder(Stx(Rule(Required)))
            .WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(1))
            .BuildNow();

        var refused = Validate(validator, "<r><a x=\"1\" y=\"2\"/></r>");
        var allowed = Validate(validator, "<r xmlns:n=\"urn:n\"><a x=\"1\"/></r>");

        await Assert.That(refused.Issues.Count).IsEqualTo(1);
        await Assert.That(refused.Issues[0].Code).IsEqualTo(CoreDiagnosticCodes.AttributeLimitExceeded);
        await Assert.That(allowed.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_IssueLimit_StopsTheRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Builder(Stx(Rule(Required))).WithLimits(ValidationLimits.Default.WithMaxIssues(1)).BuildNow();

        var result = Validate(validator, "<r><a/><a/><a/></r>");

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.IsTruncated).IsTrue();
    }

    [Test]
    public async Task Validate_CanceledToken_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Build(Stx(Rule(Required)));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert
            .That(async () =>
                await validator.ValidateAsync(new byte[] { 60, 97, 47, 62 }.AsMemory(), InstanceSystemId, cts.Token)
            )
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Build_ParameterThatIsNotDeclared_IsUnknown(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var failure = Capture(() => _ = Builder(Stx(Rule(Required))).WithParameter("p", "1").Build());

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ParamUnknown);
    }

    [Test]
    public async Task Build_DeclaredParameter_NeedsTheDocumentModel(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx("<param name=\"p\" value=\"1\"/>" + Rule(Required), " schematronEdition=\"2025\"");

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues[0].Message).Contains("not streamable");
    }

    [Test]
    [Arguments("<let name=\"v\" value=\"1\"/>", "let")]
    [Arguments("<assert test=\"false()\" subject=\"b\">m</assert>", "subject")]
    [Arguments("<assert test=\"false()\">v <value-of select=\"@x\"/></assert>", "value-of")]
    [Arguments("<assert test=\"false()\">v <name path=\"@x\"/></assert>", "name path")]
    [Arguments("<assert test=\"false()\" role=\"$r\">m</assert>", "dynamic role")]
    public async Task Build_ConstructThatNeedsTheDocumentModel_IsAHardError(
        string item,
        string because,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(item);
        var failure = BuildFailure(
            Stx(Rule(item + (item.StartsWith("<let", StringComparison.Ordinal) ? Required : string.Empty)))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0).Because(because);
        await Assert
            .That(failure.Issues[0].Code)
            .IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid)
            .Because(because);
        await Assert.That(failure.Issues[0].Message).Contains("not streamable").Because(because);
    }

    [Test]
    public async Task Build_VisitEach_IsAHardError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<pattern><rule context=\"a\" visit-each=\"b\"><assert test=\"false()\">m</assert></rule></pattern>",
            " schematronEdition=\"2025\""
        );

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues[0].Message).Contains("not streamable");
    }

    [Test]
    public async Task Build_PhaseWhen_IsAHardError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<phase id=\"w\" when=\"true()\"><active pattern=\"p\"/></phase>" + Rule(Required),
            " schematronEdition=\"2025\""
        );

        var failure = Capture(() => _ = Builder(schema).WithPhase("w").Build());

        await Assert.That(failure.Issues[0].Message).Contains("phase");
    }

    [Test]
    public async Task Build_PhaseFrom_IsAHardError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<phase id=\"f\" from=\"a\"><active pattern=\"p\"/></phase>" + Rule(Required),
            " schematronEdition=\"2025\""
        );

        var failure = Capture(() => _ = Builder(schema).WithPhase("f").Build());

        await Assert.That(failure.Issues[0].Message).Contains("not streamable");
    }

    [Test]
    public async Task Build_ContextThatIsNotStreamable_ReportsTheLocatedProblem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var failure = BuildFailure(Stx(Rule(Required, "a[")));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(failure.Issues[0].Location.Source).IsEqualTo(SchemaSystemId);
    }

    [Test]
    public async Task Build_TestThatIsNotStreamable_ReportsTheLocatedProblem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var failure = BuildFailure(Stx(Rule("<assert test=\"(\">m</assert>")));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(failure.Issues[0].Location.Line).IsGreaterThan(0);
    }

    [Test]
    public async Task Build_NamesStxAmongTheSupportedBindingsOfAnUnknownName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var failure = BuildFailure(Wrap(Rule(Required), " queryBinding=\"nope\""));

        await Assert.That(failure.Issues[0].Message).Contains("exslt, stx, xpath,");
    }

    [Test]
    public async Task Validate_Finding_CarriesTheLocationPathOfTheDocumentPath(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // The document path also reports the whitespace runs, which the stream skips; every streamed location must be one of its locations.
        const string instance =
            "<r xmlns:p=\"urn:p\"> <a/>t<!--c--><p:a/>\n<a/>x<!--d--><![CDATA[y]]><b x=\"1\"/><b/></r>";
        const string items = "<assert test=\"false()\">m</assert>";
        const string contexts = "a|p:a|b|@x|text()|comment()";
        var xpath = Wrap(
            "<ns prefix=\"p\" uri=\"urn:p\"/>"
                + $"<pattern id=\"p\"><rule context=\"a | p:a | b | @x | text() | comment()\">{items}</rule></pattern>"
        );
        var stx = Stx(
            $"<ns prefix=\"p\" uri=\"urn:p\"/><pattern id=\"p\"><rule context=\"{contexts}\">{items}</rule></pattern>"
        );
        var expected = new FakeReportSink();
        var actual = new FakeReportSink();

        _ = Builder(xpath).BuildNow().WithReportSink(expected).Validate(instance.AsSpan(), null, cancellationToken);
        _ = Builder(stx).BuildNow().WithReportSink(actual).Validate(instance.AsSpan(), null, cancellationToken);

        await Assert.That(actual.FindingLocations.Count).IsEqualTo(11);
        await Assert.That(actual.FindingLocations.Except(expected.FindingLocations)).IsEmpty();
        await Assert.That(actual.FindingLocations[0]).IsNotEmpty();
    }

    [Test]
    public async Task Validate_Finding_CarriesDiagnosticsAndProperties(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Stx(
            "<properties><property id=\"pr\" role=\"info\" scheme=\"s\">prop of a</property><property id=\"unused\">u</property></properties>"
                + "<diagnostics><diagnostic id=\"d\" role=\"hint\" xml:lang=\"en\">see a</diagnostic><diagnostic id=\"d2\">plain</diagnostic></diagnostics>"
                + Rule("<assert test=\"@x\" diagnostics=\"d d2\" properties=\"pr\">x is required.</assert>")
        );
        var sink = new FakeReportSink();

        _ = Builder(schema).BuildNow().WithReportSink(sink).Validate("<r><a/></r>".AsSpan(), null, cancellationToken);

        await Assert.That(sink.DiagnosticTexts).IsEquivalentTo(["d=see a|hint|en", "d2=plain||"]);
        await Assert.That(sink.PropertyTexts).IsEquivalentTo(["pr=prop of a|info|s"]);
    }
}
