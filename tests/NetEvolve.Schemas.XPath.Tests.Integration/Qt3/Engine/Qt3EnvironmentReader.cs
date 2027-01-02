namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using System.Xml.Linq;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>Reads an <c>environment</c> element of the catalog, a test set, or a test case.</summary>
internal static class Qt3EnvironmentReader
{
    private static readonly XNamespace Ns = "http://www.w3.org/2010/09/qt-fots-catalog";

    /// <summary>Reads one environment.</summary>
    /// <param name="environment">The <c>environment</c> element.</param>
    /// <param name="directory">The directory of the file that declares it; the file attributes are relative to it.</param>
    /// <returns>The environment.</returns>
    public static Qt3Environment Read(XElement environment, string directory)
    {
        var sources = ReadSources(environment, directory);

        var collections = new List<Qt3Collection>();
        foreach (var collection in environment.Elements(Ns + "collection"))
        {
            var members = ReadSources(collection, directory);
            if (members.Count > 0)
            {
                collections.Add(new Qt3Collection((string?)collection.Attribute("uri") ?? string.Empty, members));
            }
        }

        var parameters = new List<Qt3Param>();
        foreach (var parameter in environment.Elements(Ns + "param"))
        {
            parameters.Add(new Qt3Param(ExpandName(parameter)!, (string?)parameter.Attribute("select")));
        }

        var namespaces = new List<Qt3Namespace>();
        foreach (var binding in environment.Elements(Ns + "namespace"))
        {
            namespaces.Add(
                new Qt3Namespace(
                    (string?)binding.Attribute("prefix") ?? string.Empty,
                    (string)binding.Attribute("uri")!
                )
            );
        }

        var resources = new List<Qt3Resource>();
        foreach (var resource in environment.Elements(Ns + "resource"))
        {
            var file = (string?)resource.Attribute("file");
            var uri = (string?)resource.Attribute("uri");
            if (file is not null && uri is not null)
            {
                resources.Add(new Qt3Resource(Path.GetFullPath(Path.Combine(directory, file)), uri));
            }
        }

        var decimalFormats = new List<Qt3DecimalFormat>();
        foreach (var element in environment.Elements(Ns + "decimal-format"))
        {
            decimalFormats.Add(new Qt3DecimalFormat(ExpandName(element), ReadFormat(element)));
        }

        var schemas = new List<Qt3Schema>();
        foreach (var schema in environment.Elements(Ns + "schema"))
        {
            var file = (string?)schema.Attribute("file");
            if (file is not null)
            {
                schemas.Add(
                    new Qt3Schema(
                        (string?)schema.Attribute("uri") ?? string.Empty,
                        Path.GetFullPath(Path.Combine(directory, file))
                    )
                );
            }
        }

        var baseElement = environment.Element(Ns + "static-base-uri");
        var baseUri = (string?)baseElement?.Attribute("uri");
        var assumed = baseElement is null && (resources.Count > 0 || sources.Exists(s => s.Uri is not null));
        if (assumed)
        {
            // The catalog leaves the base open; the folder of the declaring file lets a relative source uri resolve.
            baseUri = new Uri(
                Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar
            ).AbsoluteUri;
        }
        var undefined = string.Equals(baseUri, "#UNDEFINED", StringComparison.Ordinal);
        return new Qt3Environment(
            sources,
            parameters,
            namespaces,
            resources,
            collections,
            decimalFormats,
            schemas,
            undefined ? null : baseUri,
            ReadModules(environment, directory),
            undefined,
            assumed
        );
    }

    /// <summary>Reads the <c>module</c> children of an environment or a test case.</summary>
    /// <param name="parent">The element.</param>
    /// <param name="directory">The directory of the file that declares it; the file attributes are relative to it.</param>
    /// <returns>The modules.</returns>
    public static List<Qt3Module> ReadModules(XElement parent, string directory)
    {
        var modules = new List<Qt3Module>();
        foreach (var module in parent.Elements(Ns + "module"))
        {
            var file = (string?)module.Attribute("file");
            var uri = (string?)module.Attribute("uri");
            if (file is not null && uri is not null)
            {
                modules.Add(new Qt3Module(Path.GetFullPath(Path.Combine(directory, file)), uri));
            }
        }

        return modules;
    }

    // A prefix of the name is bound by the declarations in scope at the element, not by the namespaces of the environment.
    private static string? ExpandName(XElement element)
    {
        var name = (string?)element.Attribute("name");
        var colon = name?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        return colon > 0 && element.GetNamespaceOfPrefix(name![..colon]) is { } uri
            ? $"Q{{{uri.NamespaceName}}}{name[(colon + 1)..]}"
            : name;
    }

    private static List<Qt3Source> ReadSources(XElement parent, string directory)
    {
        var sources = new List<Qt3Source>();
        foreach (var source in parent.Elements(Ns + "source"))
        {
            var file = (string?)source.Attribute("file");
            if (file is not null)
            {
                sources.Add(
                    new Qt3Source(
                        // A source without a role is the context item, unless it has a uri: then it is only a resource that fn:doc serves.
                        (string?)source.Attribute("role")
                            ?? (source.Attribute("uri") is null ? "." : string.Empty),
                        Path.GetFullPath(Path.Combine(directory, file)),
                        (string?)source.Attribute("uri"),
                        (string?)source.Attribute("validation")
                    )
                );
            }
        }
        return sources;
    }

    private static XPathDecimalFormat ReadFormat(XElement element)
    {
        var format = new XPathDecimalFormat();
        format.DecimalSeparator = Get(element, "decimal-separator", format.DecimalSeparator);
        format.GroupingSeparator = Get(element, "grouping-separator", format.GroupingSeparator);
        format.ExponentSeparator = Get(element, "exponent-separator", format.ExponentSeparator);
        format.MinusSign = Get(element, "minus-sign", format.MinusSign);
        format.Percent = Get(element, "percent", format.Percent);
        format.PerMille = Get(element, "per-mille", format.PerMille);
        format.ZeroDigit = Get(element, "zero-digit", format.ZeroDigit);
        format.Digit = Get(element, "digit", format.Digit);
        format.PatternSeparator = Get(element, "pattern-separator", format.PatternSeparator);
        format.Infinity = Get(element, "infinity", format.Infinity);
        format.NaN = Get(element, "NaN", format.NaN);
        return format;
    }

    private static string Get(XElement element, string name, string fallback) =>
        (string?)element.Attribute(name) ?? fallback;
}
