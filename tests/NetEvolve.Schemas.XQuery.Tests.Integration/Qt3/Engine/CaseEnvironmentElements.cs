namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

using System.Xml.Linq;

/// <summary>
/// The <c>environment</c> elements of a case as the catalog wrote them: the one inside the case, the one that the case refers to in its test-set file, and
/// the one that it refers to in the catalog. The shared environment reader maps an absent and an undefined static base URI to the same value and does not
/// know the <c>sandpit</c> element; the XQuery 4.0 run reads those two from the elements, as the module resolver reads the modules.
/// </summary>
internal static class CaseEnvironmentElements
{
    private static readonly XNamespace Ns = "http://www.w3.org/2010/09/qt-fots-catalog";

    /// <summary>Reads the environment elements of a case.</summary>
    /// <param name="suiteRoot">The directory of the suite.</param>
    /// <param name="testSetFile">The test-set file of the case.</param>
    /// <param name="caseName">The name of the case.</param>
    /// <returns>Each element with the directory that its relative paths resolve against; empty when the case has no environment.</returns>
    public static List<(XElement Environment, string Directory)> Of(
        string suiteRoot,
        string testSetFile,
        string caseName
    )
    {
        var found = new List<(XElement, string)>();
        var set = XDocument.Load(testSetFile).Root!;
        var environment = set.Elements(Ns + "test-case")
            .FirstOrDefault(c => (string?)c.Attribute("name") == caseName)
            ?.Element(Ns + "environment");
        if (environment is null)
        {
            return found;
        }

        var directory = Path.GetDirectoryName(testSetFile)!;
        found.Add((environment, directory));
        if ((string?)environment.Attribute("ref") is { } reference)
        {
            var local = set.Elements(Ns + "environment").FirstOrDefault(e => (string?)e.Attribute("name") == reference);
            if (local is not null)
            {
                found.Add((local, directory));
            }
            else if (
                XDocument
                    .Load(Path.Combine(suiteRoot, "catalog.xml"))
                    .Root!.Elements(Ns + "environment")
                    .FirstOrDefault(e => (string?)e.Attribute("name") == reference) is
                { } global
            )
            {
                found.Add((global, suiteRoot));
            }
        }

        return found;
    }

    /// <summary>Gets a value indicating whether the environment of the case declares the static base URI <c>#UNDEFINED</c>.</summary>
    /// <param name="elements">The environment elements of the case.</param>
    /// <returns><see langword="true"/> when one of them does.</returns>
    public static bool DeclaresUndefinedBaseUri(IEnumerable<(XElement Environment, string Directory)> elements) =>
        elements.Any(e =>
            e.Environment.Elements(Ns + "static-base-uri")
                .Any(b => string.Equals((string?)b.Attribute("uri"), "#UNDEFINED", StringComparison.Ordinal))
        );

    /// <summary>Gets the collations that the environment of the case declares.</summary>
    /// <param name="elements">The environment elements of the case.</param>
    /// <returns>The collation URIs, each with the flag that makes it the default collation.</returns>
    public static List<(string Uri, bool IsDefault)> CollationsOf(
        IEnumerable<(XElement Environment, string Directory)> elements
    ) =>
        [
            .. elements
                .SelectMany(e => e.Environment.Elements(Ns + "collation"))
                .Where(c => c.Attribute("uri") is not null)
                .Select(c => ((string)c.Attribute("uri")!, (string?)c.Attribute("default") == "true")),
        ];

    /// <summary>Gets the expression of the <c>context-item</c> element of the environment of the case.</summary>
    /// <param name="elements">The environment elements of the case.</param>
    /// <returns>The <see langword="select"/> expression, or <see langword="null"/> when the environment declares no context item.</returns>
    public static string? ContextItemSelectOf(IEnumerable<(XElement Environment, string Directory)> elements) =>
        elements
            .Select(e => (string?)e.Environment.Element(Ns + "context-item")?.Attribute("select"))
            .FirstOrDefault(select => select is not null);

    /// <summary>Gets the sandpit directory that the environment of the case declares.</summary>
    /// <param name="elements">The environment elements of the case.</param>
    /// <param name="suiteRoot">The directory of the suite; a sandpit that is not below it is ignored.</param>
    /// <returns>The full path of the directory, or <see langword="null"/> when there is none.</returns>
    public static string? SandpitOf(IEnumerable<(XElement Environment, string Directory)> elements, string suiteRoot)
    {
        foreach (var (environment, directory) in elements)
        {
            if ((string?)environment.Element(Ns + "sandpit")?.Attribute("path") is not { } path)
            {
                continue;
            }

            var full = Path.GetFullPath(Path.Combine(directory, path));
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(suiteRoot)) + Path.DirectorySeparatorChar;
            return full.StartsWith(root, StringComparison.Ordinal) && Directory.Exists(full) ? full : null;
        }

        return null;
    }
}
