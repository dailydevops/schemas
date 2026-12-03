namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Svrl;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>documents</c> attribute of a pattern or group (#388): the expression is evaluated once per pattern with the instance document
/// node, every value is a URI that the resolver of the builder serves, and the rules run over each subordinate document instead of
/// the instance. The instance is <c>file:///main.xml</c>.
/// </summary>
public class SubordinateDocumentsRunTests
{
    private const string Main = "file:///main.xml";

    private static string Pattern(string documents, string attributes = "", string rule = "") =>
        Wrap(
            $"<pattern documents=\"{documents}\"{attributes}>"
                + (
                    rule.Length > 0
                        ? rule
                        : "<rule context=\"/\"><report test=\"true()\">fired <value-of select=\"name(*)\"/></report></rule>"
                )
                + "</pattern>"
        );

    private static InMemoryResourceResolver Resources(params (string Uri, string Xml)[] documents)
    {
        var resolver = new InMemoryResourceResolver();
        foreach (var (uri, xml) in documents)
        {
            _ = resolver.Add(uri, Encoding.UTF8.GetBytes(xml));
        }

        return resolver;
    }

    private static (ValidationResult Result, string Svrl) Run(
        string schema,
        string instance,
        IResourceResolver resolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var output = new ArrayBufferWriter<byte>();
        using var sink = new SvrlReportSink(output);
        var validator = Builder(schema).WithResolver(resolver).BuildNow().WithReportSink(sink);
        var result = validator.Validate(instance.AsSpan(), Main, cancellationToken);
        return (result, Encoding.UTF8.GetString(output.WrittenSpan));
    }

    private static int Count(string text, string value) => text.Split([value], StringSplitOptions.None).Length - 1;

    [Test]
    public async Task Documents_TwoSubordinateDocuments_FireTheRuleOncePerDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///sub-1.xml", "<one/>"), ("file:///sub-2.xml", "<two/>"));

        var (result, svrl) = Run(
            Pattern("/main/include/@href"),
            "<main><include href=\"sub-1.xml\"/><include href=\"sub-2.xml\"/></main>",
            resources,
            cancellationToken
        );

        await Assert.That(Count(svrl, "<svrl:fired-rule")).IsEqualTo(2);
        await Assert.That(svrl).Contains("document=\"file:///sub-1.xml\"");
        await Assert.That(svrl).Contains("document=\"file:///sub-2.xml\"");
        await Assert.That(svrl).Contains("fired one");
        await Assert.That(svrl).Contains("fired two");
        await Assert.That(result.Issues.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Documents_ActivePattern_NamesTheResolvedUris(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///sub-1.xml", "<one/>"), ("file:///sub-2.xml", "<two/>"));

        var (_, svrl) = Run(
            Pattern("/main/include/@href"),
            "<main><include href=\"sub-1.xml\"/><include href=\"sub-2.xml\"/></main>",
            resources,
            cancellationToken
        );

        await Assert.That(svrl).Contains("documents=\"file:///sub-1.xml file:///sub-2.xml\"");
    }

    [Test]
    public async Task Documents_TheInstanceItself_IsNotWalkedByThePattern(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///sub.xml", "<sub/>"));

        var (result, svrl) = Run(Pattern("/main/@href"), "<main href=\"sub.xml\"/>", resources, cancellationToken);

        await Assert.That(Count(svrl, "<svrl:fired-rule")).IsEqualTo(1);
        await Assert.That(svrl).DoesNotContain("fired main");
        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Documents_ExpressionReadsAVariable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Wrap(
            "<let name=\"foo\" value=\"'bar'\"/><pattern documents=\"/main/@href[$foo = 'bar']\">"
                + "<rule context=\"/\"><report test=\"sub\">found</report></rule></pattern>"
        );
        var resources = Resources(("file:///sub.xml", "<sub/>"));

        var (result, _) = Run(schema, "<main href=\"sub.xml\"/>", resources, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Documents_AGroup_FiresEveryMatchingRuleInEachDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Wrap(
            "<group documents=\"/main/include/@href\">"
                + "<rule context=\"sub\"><report test=\"true()\">first</report></rule>"
                + "<rule context=\"sub\"><report test=\"true()\">second</report></rule></group>",
            " schematronEdition=\"2025\""
        );
        var resources = Resources(("file:///a.xml", "<sub/>"), ("file:///b.xml", "<sub/>"));

        var (result, svrl) = Run(
            schema,
            "<main><include href=\"a.xml\"/><include href=\"b.xml\"/></main>",
            resources,
            cancellationToken
        );

        await Assert.That(Count(svrl, "<svrl:fired-rule")).IsEqualTo(4);
        await Assert.That(result.Issues.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Documents_ASubordinateDocument_IsLoadedOncePerRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Wrap(
            "<pattern documents=\"/main/@href\"><rule context=\"/\"><report test=\"true()\">one</report></rule></pattern>"
                + "<pattern documents=\"/main/@href\"><rule context=\"/\"><report test=\"true()\">two</report></rule></pattern>"
        );
        var counting = new CountingResolver(Resources(("file:///sub.xml", "<sub/>")));

        var (result, _) = Run(schema, "<main href=\"sub.xml\"/>", counting, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(2);
        await Assert.That(counting.Requests).IsEqualTo(1);
    }

    [Test]
    public async Task Documents_TheSameUriTwice_IsEvaluatedOnce(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///sub.xml", "<sub/>"));

        var (result, _) = Run(
            Pattern("/main/include/@href"),
            "<main><include href=\"sub.xml\"/><include href=\"sub.xml\"/></main>",
            resources,
            cancellationToken
        );

        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Documents_ADocumentThatIsNotThere_IsAnErrorAndTheOthersAreStillRun(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///sub-2.xml", "<two/>"));

        var (result, svrl) = Run(
            Pattern("/main/include/@href"),
            "<main><include href=\"missing.xml\"/><include href=\"sub-2.xml\"/></main>",
            resources,
            cancellationToken
        );

        await Assert.That(result.Issues.Count(issue => issue.Severity == IssueSeverity.Error)).IsEqualTo(1);
        await Assert
            .That(result.Issues.Any(issue => issue.Message.Contains("missing.xml", StringComparison.Ordinal)))
            .IsTrue();
        await Assert.That(svrl).Contains("fired two");
    }

    [Test]
    public async Task Documents_ADeniedDocument_IsDocumentDeniedAndTheOthersAreStillRun(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///sub-2.xml", "<two/>"));
        var resolver = new DeniedResolver(resources, "file:///denied.xml");

        var (result, svrl) = Run(
            Pattern("/main/include/@href"),
            "<main><include href=\"denied.xml\"/><include href=\"sub-2.xml\"/></main>",
            resolver,
            cancellationToken
        );

        await Assert.That(result.Issues.Any(issue => issue.Code == SchematronDiagnosticCodes.DocumentDenied)).IsTrue();
        await Assert.That(svrl).Contains("fired two");
    }

    [Test]
    public async Task Documents_ADocumentThatIsNotWellFormed_IsAnErrorAndTheOthersAreStillRun(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("file:///bad.xml", "<a>"), ("file:///sub-2.xml", "<two/>"));

        var (result, svrl) = Run(
            Pattern("/main/include/@href"),
            "<main><include href=\"bad.xml\"/><include href=\"sub-2.xml\"/></main>",
            resources,
            cancellationToken
        );

        await Assert.That(result.Issues.Count(issue => issue.Severity == IssueSeverity.Error)).IsEqualTo(1);
        await Assert.That(svrl).Contains("fired two");
    }

    [Test]
    public async Task Documents_AnExpressionThatFails_IsAnEvaluationError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (result, _) = Run(Pattern("error()"), "<main/>", Resources(), cancellationToken);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Documents_AnEmptySelection_FiresNothing(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (result, svrl) = Run(Pattern("/main/@none"), "<main/>", Resources(), cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(svrl).DoesNotContain("<svrl:fired-rule");
    }

    [Test]
    public async Task Documents_AbsoluteUri_IsServedAsWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resources = Resources(("https://example.test/other.xml", "<other/>"));

        var (result, svrl) = Run(
            Pattern("/main/@href"),
            "<main href=\"https://example.test/other.xml\"/>",
            resources,
            cancellationToken
        );

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(svrl).Contains("document=\"https://example.test/other.xml\"");
    }

    [Test]
    public async Task Documents_WithAPatternWithoutDocuments_KeepsWalkingTheInstance(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Wrap(
            "<pattern><rule context=\"main\"><report test=\"true()\">own</report></rule></pattern>"
                + "<pattern documents=\"/main/@href\"><rule context=\"sub\"><report test=\"true()\">other</report></rule></pattern>"
        );
        var resources = Resources(("file:///sub.xml", "<sub/>"));

        var (result, svrl) = Run(schema, "<main href=\"sub.xml\"/>", resources, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(2);
        await Assert.That(svrl).Contains("own");
        await Assert.That(svrl).Contains("other");
    }

    [Test]
    public async Task Documents_WithPhaseFrom_ScopesTheInstanceOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Wrap(
            "<phase id=\"ph\" from=\"/main\"><active pattern=\"p\"/></phase>"
                + "<pattern id=\"p\" documents=\"/main/@href\"><rule context=\"sub\"><report test=\"true()\">other</report></rule></pattern>",
            " schematronEdition=\"2025\""
        );
        var resources = Resources(("file:///sub.xml", "<sub/>"));
        var validator = Builder(schema).WithResolver(resources).WithPhase("ph").BuildNow();

        var result = validator.Validate("<main href=\"sub.xml\"/>".AsSpan(), Main, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Documents_Cancellation_IsObserved(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var resources = Resources(("file:///sub.xml", "<sub/>"));
        var validator = Builder(Pattern("/main/@href")).WithResolver(resources).BuildNow();
        await source.CancelAsync();

        await Assert
            .That(() => validator.Validate("<main href=\"sub.xml\"/>".AsSpan(), Main, source.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Documents_StripSpace_AppliesToTheSubordinateDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
        var schema = Wrap(
            "<xsl:strip-space elements=\"*\"/><pattern documents=\"/main/@href\">"
                + "<rule context=\"codes\"><report test=\"count(text()) = 0\">stripped</report></rule></pattern>",
            $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl}"
        );
        var resources = Resources(("file:///sub.xml", "<codes> <c/> </codes>"));

        var (result, svrl) = Run(schema, "<main href=\"sub.xml\"/>", resources, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(svrl).Contains("stripped");
    }

    [Test]
    public async Task Documents_AnExpressionThatDoesNotCompile_FailsTheBuildAtThePattern(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var failure = BuildFailure(Pattern("/main/@["));

        await Assert.That(failure.Issues.Count).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task Documents_IssueLimit_EndsTheRunAtTheFirstDroppedProblem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Pattern("/main/include/@href");
        var validator = Builder(schema)
            .WithResolver(Resources())
            .WithLimits(ValidationLimits.Default.WithMaxIssues(1))
            .BuildNow();

        var result = validator.Validate(
            "<main><include href=\"a.xml\"/><include href=\"b.xml\"/><include href=\"c.xml\"/></main>".AsSpan(),
            Main,
            cancellationToken
        );

        await Assert.That(result.IsTruncated).IsTrue();
    }

    [Test]
    public async Task Documents_IssueLimit_EndsTheRunInTheMiddleOfADocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Builder(Pattern("/main/include/@href"))
            .WithResolver(Resources(("file:///a.xml", "<a/>"), ("file:///b.xml", "<b/>")))
            .WithLimits(ValidationLimits.Default.WithMaxIssues(1))
            .BuildNow();

        var result = validator.Validate(
            "<main><include href=\"a.xml\"/><include href=\"b.xml\"/></main>".AsSpan(),
            Main,
            cancellationToken
        );

        await Assert.That(result.IsTruncated).IsTrue();
    }

    private sealed class CountingResolver(IResourceResolver inner) : IResourceResolver
    {
        internal int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return inner.Resolve(in request, cancellationToken);
        }
    }

    private sealed class DeniedResolver(IResourceResolver inner, string denied) : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return string.Equals(request.ResolvedUri, denied, StringComparison.Ordinal)
                ? ResourceResult.Denied("The resolver refuses this document.")
                : inner.Resolve(in request, cancellationToken);
        }
    }
}
