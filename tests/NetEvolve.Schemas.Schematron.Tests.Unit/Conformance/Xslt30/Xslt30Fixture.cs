namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.IO;

/// <summary>A synthetic suite on disk: a catalog, test sets, and files, all written by the test and deleted with it.</summary>
internal sealed class Xslt30Fixture : IDisposable
{
    internal const string CatalogNamespace = "http://www.w3.org/2012/10/xslt-test-catalog";

    public Xslt30Fixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "xslt30-fixture-" + Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string Write(string relativePath, string content)
    {
        var path = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public string WriteCatalog(params (string Name, string File)[] sets)
    {
        var entries = string.Concat(Array.ConvertAll(sets, s => $"<test-set name=\"{s.Name}\" file=\"{s.File}\"/>"));
        return Write("catalog.xml", $"<catalog xmlns=\"{CatalogNamespace}\">{entries}</catalog>");
    }

    public string WriteSet(string relativePath, string name, string body, string dependencies = "") =>
        Write(relativePath, $"<test-set xmlns=\"{CatalogNamespace}\" name=\"{name}\">{dependencies}{body}</test-set>");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the folder is in the temp directory.
        }
    }
}
