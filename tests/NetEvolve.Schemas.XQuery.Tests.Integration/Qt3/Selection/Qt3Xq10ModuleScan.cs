namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using System.Xml.Linq;

/// <summary>Finds the cases that need module files: a <c>module</c> element in the case, in its inline environment, or in the named environment it refers to.</summary>
internal static class Qt3Xq10ModuleScan
{
    private static readonly XNamespace Ns = "http://www.w3.org/2010/09/qt-fots-catalog";

    public static HashSet<string> Scan(string suiteRoot)
    {
        var catalog = XDocument.Load(Path.Combine(suiteRoot, "catalog.xml")).Root!;
        var global = NamedWithModules(catalog);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in catalog.Elements(Ns + "test-set"))
        {
            var set = XDocument.Load(Path.Combine(suiteRoot, (string)entry.Attribute("file")!)).Root!;
            var name = (string)set.Attribute("name")!;
            var local = NamedWithModules(set);
            foreach (var testCase in set.Elements(Ns + "test-case"))
            {
                var environment = testCase.Element(Ns + "environment");
                var reference = (string?)environment?.Attribute("ref");
                if (
                    testCase.Element(Ns + "module") is not null
                    || environment?.Element(Ns + "module") is not null
                    || (reference is not null && (local.Contains(reference) || global.Contains(reference)))
                )
                {
                    _ = ids.Add($"{name}/{(string)testCase.Attribute("name")!}");
                }
            }
        }
        return ids;
    }

    private static HashSet<string> NamedWithModules(XElement parent)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var environment in parent.Elements(Ns + "environment"))
        {
            if (environment.Element(Ns + "module") is not null)
            {
                _ = names.Add((string)environment.Attribute("name")!);
            }
        }
        return names;
    }
}
