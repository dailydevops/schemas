namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Harness;

public class GoldenExpectationFileTests
{
    private const string Valid = """
        {
          "suite": "golden-rules",
          "expectations": [
            { "path": "docs/a.xml", "valid": false, "rules": ["BR-01", "BR-02"] },
            { "path": "docs/b.xml", "valid": true }
          ]
        }
        """;

    private static string Write(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), "golden-expect-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, json);
        return path;
    }

    private static async Task<GoldenSourceException> LoadFailsAsync(string json)
    {
        var path = Write(json);
        try
        {
            var ex = await Assert.ThrowsAsync<GoldenSourceException>(() =>
            {
                _ = GoldenExpectationFile.Load(path);
                return Task.CompletedTask;
            });
            await Assert.That(ex!.Message).Contains(path);
            return ex;
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task Load_ValidFile_ReturnsExpectations()
    {
        var path = Write(Valid);
        try
        {
            var result = GoldenExpectationFile.Load(path);

            await Assert.That(result).Count().IsEqualTo(2);
            await Assert.That(result[0].Source).IsEqualTo(new GoldenDocumentSource("golden-rules", "docs/a.xml"));
            await Assert.That(result[0].ExpectedValid).IsFalse();
            await Assert.That(result[0].ExpectedRuleIds).IsEquivalentTo(["BR-01", "BR-02"]);
            await Assert.That(result[1].ExpectedValid).IsTrue();
            await Assert.That(result[1].ExpectedRuleIds).IsEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task LoadRuleSet_ValidFile_BuildsRuleSetWithExpectations()
    {
        var path = Write(Valid);
        try
        {
            var validator = new FakeGoldenValidator(_ => new GoldenObservation(true, []));

            var ruleSet = GoldenExpectationFile.LoadRuleSet("rules-a", validator, path);

            await Assert.That(ruleSet.Name).IsEqualTo("rules-a");
            await Assert.That(ruleSet.Validator).IsSameReferenceAs(validator);
            await Assert.That(ruleSet.Expectations).Count().IsEqualTo(2);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task Load_MissingFile_ThrowsGoldenSourceExceptionNamingTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "golden-expect-missing-" + Guid.NewGuid().ToString("N") + ".json");

        var ex = await Assert.ThrowsAsync<GoldenSourceException>(() =>
        {
            _ = GoldenExpectationFile.Load(path);
            return Task.CompletedTask;
        });

        await Assert.That(ex!.Message).Contains(path);
    }

    [Test]
    public async Task Load_MalformedJson_ReportsFileAndLine()
    {
        var ex = await LoadFailsAsync("{\n  \"suite\": \"s\",\n  \"expectations\": [ oops ]\n}");

        await Assert.That(ex.Message).Contains("line 3");
    }

    [Test]
    [Arguments("""{ "expectations": [] }""", "suite")]
    [Arguments("""{ "suite": "s" }""", "expectations")]
    [Arguments("""{ "suite": 1, "expectations": [] }""", "suite")]
    [Arguments("""{ "suite": "s", "expectations": {} }""", "expectations")]
    [Arguments("""{ "suite": "s", "expectations": [ 1 ] }""", "expectations[0]")]
    [Arguments("""{ "suite": "s", "expectations": [ { "valid": true } ] }""", "expectations[0].path")]
    [Arguments("""{ "suite": "s", "expectations": [ { "path": "a.xml" } ] }""", "expectations[0].valid")]
    [Arguments(
        """{ "suite": "s", "expectations": [ { "path": "a.xml", "valid": true, "rules": "BR-01" } ] }""",
        "expectations[0].rules"
    )]
    [Arguments(
        """{ "suite": "s", "expectations": [ { "path": "a.xml", "valid": true, "rules": [ "" ] } ] }""",
        "expectations[0].rules[0]"
    )]
    [Arguments("""[]""", "root")]
    public async Task Load_InvalidShape_ReportsTheLocation(string json, string location)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(location);

        var ex = await LoadFailsAsync(json);

        await Assert.That(ex.Message).Contains(location);
    }

    [Test]
    public async Task Load_NullPath_ThrowsArgumentNullException() =>
        await Assert.That(() => GoldenExpectationFile.Load(null!)).Throws<ArgumentNullException>();
}
