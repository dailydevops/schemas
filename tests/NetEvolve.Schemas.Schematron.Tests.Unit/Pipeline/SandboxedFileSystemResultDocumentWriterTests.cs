namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.IO;

/// <summary>The file system writer of <c>xsl:result-document</c>: nothing outside the root, no links, no overwrite by default (#2717).</summary>
public sealed class SandboxedFileSystemResultDocumentWriterTests : IDisposable
{
    private readonly TemporaryFolder _folder = new("nes");
    private readonly string _base;
    private readonly string _root;
    private readonly string _outside;

    public SandboxedFileSystemResultDocumentWriterTests()
    {
        _base = _folder.Path;
        _root = Path.Combine(_base, "root");
        _outside = Path.Combine(_base, "outside");
        _ = Directory.CreateDirectory(_root);
        _ = Directory.CreateDirectory(_outside);
    }

    public void Dispose() => _folder.Dispose();

    private static void Write(SandboxedFileSystemResultDocumentWriter writer, string path, string text = "new") =>
        writer.Write(new SchematronResultDocument(path, "text", System.Text.Encoding.UTF8.GetBytes(text)), default);

    [Test]
    public async Task Write_CreatesTheDirectoriesAndTheFile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Write(new SandboxedFileSystemResultDocumentWriter(_root), "a/b/out.txt");

        var text = await File.ReadAllTextAsync(Path.Combine(_root, "a", "b", "out.txt"), cancellationToken);

        _ = await Assert.That(text).IsEqualTo("new");
        _ = await Assert.That(Directory.GetFiles(Path.Combine(_root, "a", "b")).Length).IsEqualTo(1);
    }

    [Test]
    public async Task Write_OverAnExistingFile_IsRefusedByDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(_root, "out.txt");
        await File.WriteAllTextAsync(path, "old", cancellationToken);
        var writer = new SandboxedFileSystemResultDocumentWriter(_root);

        _ = await Assert.That(() => Write(writer, "out.txt")).Throws<IOException>();
        _ = await Assert.That(await File.ReadAllTextAsync(path, cancellationToken)).IsEqualTo("old");
        _ = await Assert.That(Directory.GetFiles(_root).Length).IsEqualTo(1);
    }

    [Test]
    public async Task Write_WithAllowOverwrite_Replaces(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(_root, "out.txt");
        await File.WriteAllTextAsync(path, "old", cancellationToken);

        Write(new SandboxedFileSystemResultDocumentWriter(_root, allowOverwrite: true), "out.txt");

        _ = await Assert.That(await File.ReadAllTextAsync(path, cancellationToken)).IsEqualTo("new");
    }

    [Test]
    [Arguments("CON")]
    [Arguments("nul.txt")]
    [Arguments("a/LPT1.xml")]
    [Arguments("out.")]
    [Arguments("out ")]
    [Arguments("a /out")]
    [Arguments("a<b")]
    [Arguments("a*b")]
    public async Task Write_WithANameThatWindowsChanges_IsRefused(string path)
    {
        var writer = new SandboxedFileSystemResultDocumentWriter(_root);

        _ = await Assert.That(() => Write(writer, path)).Throws<IOException>();
        _ = await Assert.That(Directory.GetFileSystemEntries(_root)).IsEmpty();
    }

    [Test]
    public async Task Write_ThroughADirectoryLink_IsRefused()
    {
        Link(Path.Combine(_root, "link"), _outside, directory: true);
        var writer = new SandboxedFileSystemResultDocumentWriter(_root, allowOverwrite: true);

        _ = await Assert.That(() => Write(writer, "link/out.txt")).Throws<IOException>();
        _ = await Assert.That(() => Write(writer, "link/sub/out.txt")).Throws<IOException>();
        _ = await Assert.That(Directory.GetFileSystemEntries(_outside)).IsEmpty();
    }

    [Test]
    public async Task Write_OverAFileLink_IsRefused(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var target = Path.Combine(_outside, "target.txt");
        await File.WriteAllTextAsync(target, "old", cancellationToken);
        Link(Path.Combine(_root, "out.txt"), target, directory: false);
        var writer = new SandboxedFileSystemResultDocumentWriter(_root, allowOverwrite: true);

        _ = await Assert.That(() => Write(writer, "out.txt")).Throws<IOException>();
        _ = await Assert.That(await File.ReadAllTextAsync(target, cancellationToken)).IsEqualTo("old");
    }

    [Test]
    public async Task Write_OverADirectory_IsRefused()
    {
        _ = Directory.CreateDirectory(Path.Combine(_root, "out"));
        var writer = new SandboxedFileSystemResultDocumentWriter(_root, allowOverwrite: true);

        _ = await Assert.That(() => Write(writer, "out")).Throws<IOException>();
    }

    [Test]
    public async Task Write_DefaultDocument_Throws()
    {
        var writer = new SandboxedFileSystemResultDocumentWriter(_root);

        _ = await Assert.That(() => writer.Write(default, default)).Throws<ArgumentException>();
    }

    // Creating a symbolic link needs a privilege on Windows; a directory junction does not.
    private static void Link(string path, string target, bool directory)
    {
        try
        {
            _ = directory ? Directory.CreateSymbolicLink(path, target) : File.CreateSymbolicLink(path, target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!directory || !OperatingSystem.IsWindows())
            {
                Skip.Test("The host cannot create symbolic links.");
                return;
            }

            using var process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo("cmd", $"/c mklink /J \"{path}\" \"{target}\"")
                {
                    CreateNoWindow = true,
                }
            )!;
            process.WaitForExit();
        }
    }
}
