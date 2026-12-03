namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using System.Xml.Linq;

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
        var sources = new List<Qt3Source>();
        foreach (var source in environment.Elements(Ns + "source"))
        {
            var file = (string?)source.Attribute("file");
            if (file is not null)
            {
                sources.Add(
                    new Qt3Source(
                        (string?)source.Attribute("role") ?? ".",
                        Path.GetFullPath(Path.Combine(directory, file)),
                        (string?)source.Attribute("uri")
                    )
                );
            }
        }

        var parameters = new List<Qt3Param>();
        foreach (var parameter in environment.Elements(Ns + "param"))
        {
            parameters.Add(new Qt3Param((string)parameter.Attribute("name")!, (string?)parameter.Attribute("select")));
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

        var baseElement = environment.Element(Ns + "static-base-uri");
        var baseUri = (string?)baseElement?.Attribute("uri");
        if (baseElement is null && (resources.Count > 0 || sources.Exists(s => s.Uri is not null)))
        {
            // The catalog leaves the base open; the folder of the declaring file lets a relative source uri resolve.
            baseUri = new Uri(
                Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar
            ).AbsoluteUri;
        }
        return new Qt3Environment(
            sources,
            parameters,
            namespaces,
            resources,
            string.Equals(baseUri, "#UNDEFINED", StringComparison.Ordinal) ? null : baseUri
        );
    }
}
