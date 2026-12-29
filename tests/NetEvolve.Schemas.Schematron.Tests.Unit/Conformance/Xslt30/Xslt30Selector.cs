namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;

/// <summary>
/// Selects the streaming sets of the catalog: a test set whose name starts with <c>strm</c> or whose file lies under <c>tests/strm</c>.
/// The catalog drives the selection, not a directory listing. A case is excluded only when a dependency cannot be met.
/// </summary>
internal static class Xslt30Selector
{
    private static readonly XNamespace Ns = "http://www.w3.org/2012/10/xslt-test-catalog";

    public static Xslt30Selection Select(string suiteRoot)
    {
        var catalog = XDocument.Load(Path.Combine(suiteRoot, "catalog.xml")).Root!;
        var sets = new List<Xslt30TestSet>();
        var cases = new List<Xslt30Case>();
        var exclusions = new List<Xslt30Exclusion>();
        foreach (var entry in catalog.Elements(Ns + "test-set"))
        {
            var name = (string?)entry.Attribute("name") ?? string.Empty;
            var file = (string?)entry.Attribute("file") ?? string.Empty;
            if (!IsStreamingSet(name, file))
            {
                continue;
            }

            var set = Xslt30TestSetReader.Read(Path.Combine(suiteRoot, file.Replace('/', Path.DirectorySeparatorChar)));
            var included = new List<Xslt30Case>();
            foreach (var testCase in set.Cases)
            {
                var reason = Xslt30DependencyRules.UnmetReason([.. set.Dependencies, .. testCase.Dependencies]);
                if (reason is null)
                {
                    included.Add(testCase);
                }
                else
                {
                    exclusions.Add(new Xslt30Exclusion(testCase.Id, reason));
                }
            }

            cases.AddRange(included);
            sets.Add(set with { Cases = included });
        }

        return new Xslt30Selection(sets, cases, exclusions);
    }

    internal static bool IsStreamingSet(string name, string file) =>
        name.StartsWith("strm", StringComparison.Ordinal) || file.StartsWith("tests/strm/", StringComparison.Ordinal);
}
