namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

public class Qt4FileAccessTests
{
    private const string Write = "Q{http://expath.org/ns/file}write-text('a.txt', 'new')";
    private const string Read = "Q{http://expath.org/ns/file}read-text('a.txt')";

    private static string Suite(TempDirectory temp)
    {
        var sandpit = Directory.CreateDirectory(Path.Combine(temp.Path, "sandpit")).FullName;
        File.WriteAllText(Path.Combine(sandpit, "a.txt"), "old");
        return WriteSuite(temp, ("file-x", TestCase("c1")), ("other", TestCase("c1")));
    }

    private static Qt3Case Query(string query, string testSet = "file-x", params Qt3Dependency[] dependencies) =>
        new(testSet, "c1", query, null, null, new Qt3Assertion("none"), dependencies);

    private static object? Single(EngineResult result) =>
        result.Kind == EngineResultKind.Value && result.Items.Count == 1 ? result.Items[0] : null;

    [Test]
    public async Task Evaluate_FileTestSet_GivesEveryQueryAFreshCopyOfTheSandpit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), XPathVersion.V40);

        var before = Single(engine.Evaluate(Query(Read)));
        _ = engine.Evaluate(Query(Write));
        var assertion = Single(engine.Evaluate(Query(Read) with { ResultVariable = [] }));
        var nextRun = Single(engine.Evaluate(Query(Read)));

        await Assert.That(before).IsEqualTo("old");
        await Assert.That(assertion).IsEqualTo("new");
        await Assert.That(nextRun).IsEqualTo("old");
        await Assert
            .That(await File.ReadAllTextAsync(Path.Combine(temp.Path, "sandpit", "a.txt"), cancellationToken))
            .IsEqualTo("old");
    }

    [Test]
    public async Task Evaluate_ExtendedFunctions_WorkInsideTheCaseDirectoryOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), XPathVersion.V40);
        var outside = Path.Combine(temp.Path, "outside");

        var copy = engine.Evaluate(
            Query("Q{http://expath.org/ns/file}copy('a.txt', 'b.txt'), Q{http://expath.org/ns/file}read-text('b.txt')")
        );
        var created = engine.Evaluate(
            Query("Q{http://expath.org/ns/file}create-temp-dir('t', '') ! Q{http://expath.org/ns/file}is-dir(.)")
        );
        var escape = engine.Evaluate(
            Query($"Q{{http://expath.org/ns/file}}copy('a.txt', '{new Uri(outside).AbsoluteUri}')")
        );

        await Assert.That(copy.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(copy.Items[^1]).IsEqualTo("old");
        await Assert.That(created.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(escape.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(escape.ErrorCode.LocalName).IsEqualTo("access-denied");
        await Assert.That(File.Exists(outside)).IsFalse();
        await Assert.That(File.Exists(Path.Combine(temp.Path, "sandpit", "b.txt"))).IsFalse();
    }

    [Test]
    public async Task Evaluate_PathOutsideTheSandbox_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), XPathVersion.V40);
        var suiteFile = new Uri(Path.Combine(temp.Path, "catalog.xml")).AbsoluteUri;

        var result = engine.Evaluate(Query($"Q{{http://expath.org/ns/file}}read-text('{suiteFile}')"));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode.LocalName).IsEqualTo("access-denied");
    }

    [Test]
    public async Task Evaluate_WriteToTheBaseDirectory_ReportsADirectoryAndLeavesItIntact(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), XPathVersion.V40);

        var result = engine.Evaluate(Query("Q{http://expath.org/ns/file}write-text('.', 'x')"));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode.LocalName).IsEqualTo("is-dir");
        await Assert.That(File.Exists(Path.Combine(temp.Path, "sandpit", "a.txt"))).IsTrue();
    }

    [Test]
    [Arguments("Q{http://expath.org/ns/file}read-text('../catalog.xml')")]
    [Arguments("Q{http://expath.org/ns/file}write-text('../../x.txt', 'x')")]
    public async Task Evaluate_PathAboveTheCaseDirectory_IsDenied(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), XPathVersion.V40);

        var result = engine.Evaluate(Query(query));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode.LocalName).IsEqualTo("access-denied");
    }

    [Test]
    public async Task Evaluate_CaseThatRequiresTheFeature_HasFileAccess(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), XPathVersion.V40);

        var result = engine.Evaluate(Query(Write, "other", new Qt3Dependency("feature", "expath-file", true)));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
    }

    [Test]
    [Arguments("other", XPathVersion.V40)]
    [Arguments("file-x", XPathVersion.V31)]
    public async Task Evaluate_AnyOtherCase_KeepsFileAccessDenied(
        string testSet,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var temp = new TempDirectory();
        var engine = new Qt3Engine(Suite(temp), version);

        var result = engine.Evaluate(Query(Read, testSet));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
    }
}
