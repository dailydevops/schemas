namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using NetEvolve.Schemas.XPath.Context;

/// <summary>A disposable directory with a <c>root</c> that a policy confines access to, next to a sibling directory and a file outside the root.</summary>
internal sealed class FileSandbox : IDisposable
{
    private readonly string _base;

    internal FileSandbox()
    {
        _base = Path.Combine(Path.GetTempPath(), "xpath-file-" + Guid.NewGuid().ToString("N"));
        Root = Path.Combine(_base, "root");
        Sibling = Root + "-evil";
        Outside = Path.Combine(_base, "outside.txt");
        _ = Directory.CreateDirectory(Root);
        _ = Directory.CreateDirectory(Sibling);
        File.WriteAllText(Outside, "outside");
        File.WriteAllText(Path.Combine(Sibling, "secret.txt"), "secret");
        File.WriteAllText(Path.Combine(Root, "a.txt"), "alpha");
        _ = Directory.CreateDirectory(Path.Combine(Root, "sub"));
        File.WriteAllText(Path.Combine(Root, "sub", "b.txt"), "beta");
    }

    internal string Root { get; }

    internal string Sibling { get; }

    internal string Outside { get; }

    internal string At(string relative) => Path.Combine(Root, relative);

    internal XPathFileAccess ReadOnly(long maxReadBytes = 1_048_576, int maxEntries = 1_000) =>
        new([Root], maxReadBytes: maxReadBytes, maxEntries: maxEntries);

    internal XPathFileAccess ReadWrite(
        long maxReadBytes = 1_048_576,
        long maxWriteBytes = 1_048_576,
        int maxEntries = 1_000
    ) => new([Root], [Root], maxReadBytes: maxReadBytes, maxWriteBytes: maxWriteBytes, maxEntries: maxEntries);

    internal static string ReadText(string path) => File.ReadAllText(path);

    internal static byte[] ReadBytes(string path) => File.ReadAllBytes(path);

    internal static void WriteText(string path, string text) => File.WriteAllText(path, text);

    internal static void WriteBytes(string path, byte[] bytes) => File.WriteAllBytes(path, bytes);

    /// <summary>Creates a link; a host that cannot create one skips the test.</summary>
    internal static void Link(string path, string target, bool directory)
    {
        try
        {
            _ = directory ? Directory.CreateSymbolicLink(path, target) : File.CreateSymbolicLink(path, target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Skip.Test("The host cannot create symbolic links.");
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_base, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temporary directory that cannot be removed is left to the operating system.
        }
    }
}
