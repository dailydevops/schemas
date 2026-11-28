namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Harness;

using System.Text.Json;

/// <summary>Reads golden expectations from a JSON file that lives next to the fixtures of a rule set package.</summary>
/// <remarks>
/// The file is <c>{ "suite": "&lt;suite key&gt;", "expectations": [ { "path": "docs/a.xml", "valid": false,
/// "rules": ["BR-01"] } ] }</c>. <c>rules</c> is optional and defaults to none. Every error names the file and the
/// location inside it.
/// </remarks>
internal static class GoldenExpectationFile
{
    /// <summary>Loads the expectations of a file.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The expectations in file order.</returns>
    /// <exception cref="GoldenSourceException">The file cannot be read or is malformed.</exception>
    public static IReadOnlyList<GoldenExpectation> Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(path));
        }
        catch (JsonException ex)
        {
            throw new GoldenSourceException(
                $"Golden expectation file '{path}' is not valid JSON at line {ex.LineNumber + 1}: {ex.Message}",
                ex
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new GoldenSourceException($"Golden expectation file '{path}' cannot be read: {ex.Message}", ex);
        }

        using (document)
        {
            return Read(path, document.RootElement);
        }
    }

    /// <summary>Loads a rule set whose expectations come from a file.</summary>
    /// <param name="name">The rule set name.</param>
    /// <param name="validator">The validator built for the rule set.</param>
    /// <param name="path">The expectation file path.</param>
    /// <returns>The rule set.</returns>
    /// <exception cref="GoldenSourceException">The file cannot be read or is malformed.</exception>
    public static GoldenRuleSet LoadRuleSet(string name, IGoldenValidator validator, string path) =>
        new(name, validator, Load(path));

    private static List<GoldenExpectation> Read(string file, JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Fail(file, "root", "must be an object");
        }

        var suite = Text(file, root, "suite", "suite");
        if (!root.TryGetProperty("expectations", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            throw Fail(file, "expectations", "must be an array");
        }

        var result = new List<GoldenExpectation>();
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var at = $"expectations[{index++}]";
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw Fail(file, at, "must be an object");
            }

            var documentPath = Text(file, item, "path", $"{at}.path");
            if (
                !item.TryGetProperty("valid", out var valid)
                || valid.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            )
            {
                throw Fail(file, $"{at}.valid", "must be true or false");
            }

            result.Add(
                new GoldenExpectation(
                    new GoldenDocumentSource(suite, documentPath),
                    Rules(file, item, $"{at}.rules"),
                    valid.GetBoolean()
                )
            );
        }

        return result;
    }

    private static List<string> Rules(string file, JsonElement item, string at)
    {
        var rules = new List<string>();
        if (!item.TryGetProperty("rules", out var array))
        {
            return rules;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            throw Fail(file, at, "must be an array of rule ids");
        }

        foreach (var rule in array.EnumerateArray())
        {
            var text = rule.ValueKind == JsonValueKind.String ? rule.GetString() : null;
            if (string.IsNullOrWhiteSpace(text))
            {
                throw Fail(file, $"{at}[{rules.Count}]", "must be a non-empty string");
            }

            rules.Add(text);
        }

        return rules;
    }

    private static string Text(string file, JsonElement owner, string property, string at)
    {
        if (
            owner.TryGetProperty(property, out var value)
            && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString())
        )
        {
            return value.GetString()!;
        }

        throw Fail(file, at, "must be a non-empty string");
    }

    private static GoldenSourceException Fail(string file, string at, string problem) =>
        new($"Golden expectation file '{file}': '{at}' {problem}.");
}
