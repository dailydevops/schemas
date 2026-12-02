namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The evaluation at build time of <c>use-when</c> conditions and static values (#1945): one token, one work budget, and one run
/// with the static values bound for all of them.
/// </summary>
public class BuildTimeEvaluationTests
{
    private const string Xslt = "http://www.w3.org/1999/XSL/Transform";

    private static readonly XPathQueryBinding Binding = new("xpath2", allowsXsltInstructions: true);

    private static string Loop(int size) =>
        $"(every $a in 1 to {size} satisfies (every $b in 1 to {size} satisfies true()))";

    private static XPathNode Element(string condition) =>
        new(
            XmlDocumentLoader
                .Load($"<xsl:function xmlns:xsl=\"{Xslt}\" use-when=\"{condition}\"/>".AsSpan())
                .Document.FirstChild
        );

    private static QueryStaticScope Scope() => new([], [], null, SchematronEdition.Iso2016, null);

    private static bool TryExcluded(string condition, XsltStaticValues statics, FakeProblemSink problems) =>
        XsltUseWhen.TryIsExcluded(Element(condition), Binding, Scope(), problems, out _, statics);

    [Test]
    public async Task TryIsExcluded_AConditionOverTheBudget_ReportsALimitStop()
    {
        var statics = new XsltStaticValues(1_000);
        var problems = new FakeProblemSink();

        var ok = TryExcluded(Loop(1_000), statics, problems);

        await Assert.That(ok).IsFalse();
        await Assert.That(problems.Problems.Count).IsEqualTo(1);
        await Assert.That(statics.Budget.IsExhausted).IsTrue();
    }

    [Test]
    public async Task TryIsExcluded_TwoConditions_ChargeOneBudget()
    {
        var statics = new XsltStaticValues();
        var problems = new FakeProblemSink();

        _ = TryExcluded(Loop(50), statics, problems);
        var afterOne = statics.Budget.Used;
        _ = TryExcluded(Loop(50), statics, problems);

        await Assert.That(afterOne).IsGreaterThan(0);
        await Assert.That(statics.Budget.Used).IsGreaterThan(afterOne);
        await Assert.That(problems.Problems.Count).IsEqualTo(0);
    }

    [Test]
    public async Task TryIsExcluded_ACancelledBuild_StopsTheCondition(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
#if NET8_0_OR_GREATER
        await source.CancelAsync();
#else
        source.Cancel();
#endif
        var statics = new XsltStaticValues(XsltStaticValues.DefaultWorkUnits, source.Token);

        await Assert
            .That(() => TryExcluded(Loop(100_000), statics, new FakeProblemSink()))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task TryIsExcluded_ManyConditions_BeginOneRunForABinding()
    {
        var counting = new CountingBinding(Binding);
        var statics = new XsltStaticValues();
        var problems = new FakeProblemSink();

        for (var i = 0; i < 5; i++)
        {
            _ = XsltUseWhen.TryIsExcluded(Element("true()"), counting, Scope(), problems, out _, statics);
        }

        await Assert.That(counting.Runs).IsEqualTo(1);
    }

    [Test]
    public async Task TryIsExcluded_WithoutStaticValues_BeginsARunOfItsOwnEachTime()
    {
        var counting = new CountingBinding(Binding);
        var problems = new FakeProblemSink();

        for (var i = 0; i < 3; i++)
        {
            _ = XsltUseWhen.TryIsExcluded(Element("true()"), counting, Scope(), problems, out _);
        }

        await Assert.That(counting.Runs).IsEqualTo(3);
    }

    [Test]
    public async Task TryAdd_ManyValues_BindEachValueOnce()
    {
        var counting = new CountingBinding(Binding);
        var statics = new XsltStaticValues();
        var location = default(DocumentLocation);

        for (var i = 0; i < 4; i++)
        {
            var ok = statics.TryAdd(
                counting,
                Scope(),
                $"v{i}",
                null,
                i == 0 ? "1" : $"$v{i - 1} + 1",
                null,
                in location,
                out _
            );
            await Assert.That(ok).IsTrue();
        }

        await Assert.That(counting.Runs).IsEqualTo(1);
        await Assert.That(statics.Names.Count).IsEqualTo(4);
    }

    [Test]
    public async Task ReleaseRun_ThenAnEvaluation_BeginsANewRun()
    {
        var counting = new CountingBinding(Binding);
        var statics = new XsltStaticValues();
        var problems = new FakeProblemSink();

        _ = XsltUseWhen.TryIsExcluded(Element("true()"), counting, Scope(), problems, out _, statics);
        statics.ReleaseRun();
        _ = XsltUseWhen.TryIsExcluded(Element("true()"), counting, Scope(), problems, out _, statics);

        await Assert.That(counting.Runs).IsEqualTo(2);
    }

    [Test]
    public async Task TryAcquire_AnotherBinding_ReplacesTheRun()
    {
        var first = new CountingBinding(Binding);
        var second = new CountingBinding(Binding);
        var statics = new XsltStaticValues();

        // The statics own the runs and dispose them when they replace or release them.
#pragma warning disable CA2000
        _ = statics.TryAcquire(first, out var one, out _);
        _ = statics.TryAcquire(second, out var two, out _);
        _ = statics.TryAcquire(second, out var again, out _);
#pragma warning restore CA2000

        await Assert.That(ReferenceEquals(one, two)).IsFalse();
        await Assert.That(ReferenceEquals(two, again)).IsTrue();
        await Assert.That(first.Runs + second.Runs).IsEqualTo(2);
    }
}
