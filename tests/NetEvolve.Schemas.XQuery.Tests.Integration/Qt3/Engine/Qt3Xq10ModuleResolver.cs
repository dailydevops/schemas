namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

using System.Xml.Linq;
using NetEvolve.Schemas.XQuery.Modules;

/// <summary>
/// The module resolver of one QT3 case: it serves the <c>module</c> entries of the case and of its environment, and nothing else. A request without a
/// location hint gets every module of the target namespace; a request with one gets the modules of the namespace whose <c>location</c> attribute or file
/// path matches the hint. The module text is read from the pinned suite by the runner, never by the engine.
/// </summary>
internal sealed class Qt3Xq10ModuleResolver : IXQueryModuleResolver, Api.IXQueryModuleResolver
{
    private static readonly XNamespace Ns = "http://www.w3.org/2010/09/qt-fots-catalog";

    private readonly List<Entry> _entries;
    private readonly bool _matchesCatalogPath;

    private Qt3Xq10ModuleResolver(List<Entry> entries, bool matchesCatalogPath = false)
    {
        _entries = entries;
        _matchesCatalogPath = matchesCatalogPath;
    }

    /// <summary>Gets a value indicating whether the case lists no module.</summary>
    public bool IsEmpty => _entries.Count == 0;

    /// <summary>Reads the modules of a case: its own <c>module</c> entries and those of the environment it uses.</summary>
    /// <param name="suiteRoot">The directory of the suite.</param>
    /// <param name="testSetFile">The test-set file of the case.</param>
    /// <param name="caseName">The name of the case.</param>
    /// <param name="matchesCatalogPath"><see langword="true"/> to let a location hint select a module by the path that the catalog gives in its <see langword="file"/> attribute, relative to the test-set file (XQuery 4.0); the hint must equal that path, so no other file is reachable.</param>
    /// <returns>The resolver; it serves nothing when the case lists no module, so that <c>fn:load-xquery-module</c> still reads its <c>content</c> option and denies every location.</returns>
    public static Qt3Xq10ModuleResolver ForCase(
        string suiteRoot,
        string testSetFile,
        string caseName,
        bool matchesCatalogPath = false
    )
    {
        var set = XDocument.Load(testSetFile).Root!;
        var testCase = set.Elements(Ns + "test-case").FirstOrDefault(c => (string?)c.Attribute("name") == caseName);
        if (testCase is null)
        {
            return new Qt3Xq10ModuleResolver([]);
        }

        var entries = new List<Entry>();
        var directory = Path.GetDirectoryName(testSetFile)!;
        Add(entries, testCase.Elements(Ns + "module"), directory);
        var environment = testCase.Element(Ns + "environment");
        if (environment is not null)
        {
            Add(entries, environment.Elements(Ns + "module"), directory);
            if ((string?)environment.Attribute("ref") is { } reference)
            {
                var local = set.Elements(Ns + "environment")
                    .FirstOrDefault(e => (string?)e.Attribute("name") == reference);
                if (local is not null)
                {
                    Add(entries, local.Elements(Ns + "module"), directory);
                }
                else
                {
                    var catalog = XDocument.Load(Path.Combine(suiteRoot, "catalog.xml")).Root!;
                    var global = catalog
                        .Elements(Ns + "environment")
                        .FirstOrDefault(e => (string?)e.Attribute("name") == reference);
                    if (global is not null)
                    {
                        Add(entries, global.Elements(Ns + "module"), suiteRoot);
                    }
                }
            }
        }

        return new Qt3Xq10ModuleResolver(entries, matchesCatalogPath);
    }

    /// <summary>Serves <c>fn:load-xquery-module</c> from the same modules: the first module of the namespace that the hint, if any, selects.</summary>
    bool Api.IXQueryModuleResolver.TryResolve(
        string targetNamespace,
        string? locationHint,
        CancellationToken cancellationToken,
        out string? moduleSource
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var entry in _entries)
        {
            if (
                string.Equals(entry.Uri, targetNamespace, StringComparison.Ordinal)
                && (locationHint is null || entry.Matches(locationHint, _matchesCatalogPath))
            )
            {
                moduleSource = File.ReadAllText(entry.File);
                return true;
            }
        }

        moduleSource = null;
        return false;
    }

    public IReadOnlyList<XQueryModuleSource> Resolve(XQueryModuleRequest request)
    {
        var found = new List<XQueryModuleSource>();
        foreach (var entry in _entries)
        {
            if (
                string.Equals(entry.Uri, request.TargetNamespace, StringComparison.Ordinal)
                && (request.LocationHint is null || entry.Matches(request.LocationHint, _matchesCatalogPath))
            )
            {
                found.Add(new XQueryModuleSource(new Uri(entry.File).AbsoluteUri, File.ReadAllText(entry.File)));
            }
        }

        return found;
    }

    private static void Add(List<Entry> entries, IEnumerable<XElement> modules, string directory)
    {
        foreach (var module in modules)
        {
            entries.Add(
                new Entry(
                    (string)module.Attribute("uri")!,
                    Path.GetFullPath(Path.Combine(directory, (string)module.Attribute("file")!)),
                    (string?)module.Attribute("location"),
                    (string)module.Attribute("file")!
                )
            );
        }
    }

    private sealed record Entry(string Uri, string File, string? Location, string CatalogPath)
    {
        public bool Matches(string hint, bool matchesCatalogPath) =>
            string.Equals(Location, hint, StringComparison.Ordinal)
            || string.Equals(Path.GetFileName(File), hint, StringComparison.Ordinal)
            || (matchesCatalogPath && string.Equals(CatalogPath, hint, StringComparison.Ordinal));
    }
}
