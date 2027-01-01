namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>
/// The QT4 engine serves the files that the test sets of the resource functions place relative to the test-set file, and nothing else.
/// </summary>
public class Qt4ResourceServingTests
{
    private const string Undefined = "<environment><static-base-uri uri=\"#UNDEFINED\"/></environment>";

    private static EngineResult Evaluate(
        string testSet,
        string query,
        XPathVersion version,
        string environment = "",
        Action<string>? prepare = null
    )
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            (
                testSet,
                $"<test-case name=\"c1\">{environment}<test>{query}</test><result><assert-true/></result></test-case>"
            )
        );
        File.WriteAllText(Path.Combine(directory.Path, "text.txt"), "hello");
        prepare?.Invoke(directory.Path);
        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];

        return new Qt3Engine(root, version).Evaluate(testCase);
    }

    [Test]
    public async Task Evaluate_V40ResourceTestSet_ServesAFileRelativeToTheTestSetFile()
    {
        var result = Evaluate("fn-unparsed-text", "unparsed-text('text.txt') = 'hello'", XPathVersion.V40);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items).HasSingleItem();
        await Assert.That(result.Items[0] is true).IsTrue();
    }

    [Test]
    public async Task Evaluate_V40ResourceTestSetWithUndefinedStaticBaseUri_RaisesFOUT1170()
    {
        var result = Evaluate("fn-unparsed-text", "unparsed-text('text.txt')", XPathVersion.V40, Undefined);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V31ResourceTestSet_DoesNotServeTheFile()
    {
        var result = Evaluate("fn-unparsed-text", "unparsed-text('text.txt')", XPathVersion.V31);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V40TestSetOutsideTheList_DoesNotServeTheFile()
    {
        var result = Evaluate("fn-other", "unparsed-text('text.txt')", XPathVersion.V40);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V40ResourceTestSet_DoesNotServeAFileOutsideTheSuite(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var outside = new TempDirectory();
        var secret = Path.Combine(outside.Path, "secret.txt");
        await File.WriteAllTextAsync(secret, "secret", cancellationToken);

        var result = Evaluate("fn-unparsed-text", $"unparsed-text('{new Uri(secret).AbsoluteUri}')", XPathVersion.V40);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V40ResourceTestSet_DoesNotServeAFileThatARelativePathReachesOutsideTheSuite(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var secret = Path.Combine(Path.GetTempPath(), $"qt4-secret-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(secret, "secret", cancellationToken);
        try
        {
            var result = Evaluate(
                "fn-unparsed-text",
                $"unparsed-text('../{Path.GetFileName(secret)}')",
                XPathVersion.V40
            );

            await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
            await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
        }
        finally
        {
            File.Delete(secret);
        }
    }

    [Test]
    [Arguments("fn-json-doc")]
    [Arguments("fn-update")]
    public async Task Evaluate_V40JsonDocTestSet_ResolvesARelativeReferenceAgainstTheTestSetFile(string testSet)
    {
        var result = Evaluate(testSet, "json-doc('data.json')?a = 1", XPathVersion.V40, prepare: directory =>
            File.WriteAllText(Path.Combine(directory, "data.json"), "{\"a\":1}")
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items).HasSingleItem();
        await Assert.That(result.Items[0] is true).IsTrue();
    }

    [Test]
    public async Task Evaluate_V40CharTestSet_ServesAJsonResourceOfASubdirectoryOfTheTestSet()
    {
        var result = Evaluate("fn-char", "json-doc('char/entities.json')?a = 1", XPathVersion.V40, prepare: directory =>
        {
            _ = Directory.CreateDirectory(Path.Combine(directory, "char"));
            File.WriteAllText(Path.Combine(directory, "char", "entities.json"), "{\"a\":1}");
        });

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items).HasSingleItem();
        await Assert.That(result.Items[0] is true).IsTrue();
    }

    [Test]
    public async Task Evaluate_V40JsonDocTestSetWithUndefinedStaticBaseUri_RaisesFOUT1170()
    {
        var result = Evaluate("fn-json-doc", "json-doc('data.json')", XPathVersion.V40, Undefined, directory =>
            File.WriteAllText(Path.Combine(directory, "data.json"), "{\"a\":1}")
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V31JsonDocTestSet_DoesNotServeTheFile()
    {
        var result = Evaluate("fn-json-doc", "json-doc('data.json')", XPathVersion.V31, prepare: directory =>
            File.WriteAllText(Path.Combine(directory, "data.json"), "{\"a\":1}")
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V40JsonToXmlTestSet_GivesTheResultTheStaticBaseUri()
    {
        var result = Evaluate(
            "fn-json-to-xml",
            "static-base-uri() eq base-uri(fn:json-to-xml('true'))",
            XPathVersion.V40
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items).HasSingleItem();
        await Assert.That(result.Items[0] is true).IsTrue();
    }

    [Test]
    public async Task Evaluate_V40JsonToXmlTestSet_DoesNotServeAFile()
    {
        var result = Evaluate("fn-json-to-xml", "unparsed-text('text.txt')", XPathVersion.V40);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOUT1170"));
    }

    [Test]
    public async Task Evaluate_V40JsonToXmlTestSetWithUndefinedStaticBaseUri_KeepsItUndefined()
    {
        var result = Evaluate("fn-json-to-xml", "empty(static-base-uri())", XPathVersion.V40, Undefined);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items[0] is true).IsTrue();
    }
}
