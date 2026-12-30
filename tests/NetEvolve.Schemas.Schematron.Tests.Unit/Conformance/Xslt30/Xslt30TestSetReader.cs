namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

/// <summary>Reads a test set file of the W3C XSLT 3.0 catalog: environments by reference, local overrides, and the initial call.</summary>
internal static class Xslt30TestSetReader
{
    private static readonly XNamespace Ns = "http://www.w3.org/2012/10/xslt-test-catalog";

    public static Xslt30TestSet Read(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        var root = XDocument.Load(path).Root!;
        var name = (string?)root.Attribute("name")
            ?? throw new InvalidDataException($"The test set '{path}' has no name.");
        var environments = root.Elements(Ns + "environment")
            .Where(e => e.Attribute("name") is not null)
            .ToDictionary(e => (string)e.Attribute("name")!, e => e, StringComparer.Ordinal);
        var setDependencies = ReadDependencies(root.Element(Ns + "dependencies"));

        var cases = new List<Xslt30Case>();
        foreach (var element in root.Elements(Ns + "test-case"))
        {
            cases.Add(ReadCase(name, directory, element, environments));
        }

        return new Xslt30TestSet(name, setDependencies, cases);
    }

    private static Xslt30Case ReadCase(
        string set,
        string directory,
        XElement element,
        Dictionary<string, XElement> environments
    )
    {
        var test = element.Element(Ns + "test") ?? throw new InvalidDataException("A test case has no test element.");
        var environment = LocalOrReferenced(element, environments);

        var stylesheet = test.Element(Ns + "stylesheet") ?? environment?.Element(Ns + "stylesheet");
        var initialTemplate = test.Element(Ns + "initial-template");
        var initialMode = test.Element(Ns + "initial-mode");
        var contextSource = environment
            ?.Elements(Ns + "source")
            .Where(s => (string?)s.Attribute("role") == ".")
            .Select(s => new Xslt30Source(
                ".",
                Absolute(directory, (string?)s.Attribute("file")),
                (string?)s.Attribute("streaming") == "true"
            ))
            .FirstOrDefault();

        return new Xslt30Case
        {
            TestSet = set,
            Name = (string?)element.Attribute("name") ?? throw new InvalidDataException("A test case has no name."),
            StylesheetFile = Absolute(directory, (string?)stylesheet?.Attribute("file")),
            Packages =
            [
                .. test.Elements(Ns + "package")
                    .Concat(environment?.Elements(Ns + "package") ?? [])
                    .Select(p => (string?)p.Attribute("file") ?? (string?)p.Attribute("uri") ?? string.Empty),
            ],
            InitialTemplate = (string?)initialTemplate?.Attribute("name"),
            InitialMode = (string?)initialMode?.Attribute("name"),
            Namespaces = InScope((initialTemplate ?? initialMode) ?? test),
            Params =
            [
                .. test.Elements(Ns + "param")
                    .Select(p => new Xslt30Param(
                        (string?)p.Attribute("name") ?? string.Empty,
                        (string?)p.Attribute("select"),
                        (string?)p.Attribute("static") is "yes" or "true",
                        InScope(p)
                    )),
            ],
            ContextSource = contextSource,
            Dependencies = ReadDependencies(element.Element(Ns + "dependencies")),
            Expectation = element.Element(Ns + "result"),
        };
    }

    private static XElement? LocalOrReferenced(XElement element, Dictionary<string, XElement> environments)
    {
        var environment = element.Element(Ns + "environment");
        if (environment is null)
        {
            return null;
        }

        return environment.Attribute("ref") is { } reference && environments.TryGetValue(reference.Value, out var found)
            ? found
            : environment;
    }

    private static List<Xslt30Dependency> ReadDependencies(XElement? dependencies)
    {
        var list = new List<Xslt30Dependency>();
        foreach (var child in dependencies?.Elements() ?? [])
        {
            list.Add(
                new Xslt30Dependency(
                    child.Name.LocalName,
                    (string?)child.Attribute("value"),
                    (string?)child.Attribute("satisfied") != "false"
                )
            );
        }

        return list;
    }

    private static string? Absolute(string directory, string? file) =>
        file is null ? null : Path.GetFullPath(Path.Combine(directory, file.Replace('/', Path.DirectorySeparatorChar)));

    internal static Dictionary<string, string> InScope(XElement element)
    {
        var scope = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ancestor in element.AncestorsAndSelf())
        {
            foreach (var attribute in ancestor.Attributes().Where(a => a.IsNamespaceDeclaration))
            {
                var prefix = attribute.Name.Namespace == XNamespace.None ? string.Empty : attribute.Name.LocalName;
                _ = scope.TryAdd(prefix, attribute.Value);
            }
        }

        return scope;
    }
}
