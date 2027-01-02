namespace NetEvolve.Schemas.Tests.Unit.Testing;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.IO;

internal sealed class TemporaryFolderTests
{
    [Test]
    public async Task Dispose_RemovesTheFolderWithItsContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var folder = new TemporaryFolder("nes-folder");
        var nested = Directory.CreateDirectory(folder.Combine("a", "b")).FullName;
        await File.WriteAllTextAsync(Path.Combine(nested, "file.txt"), "x", cancellationToken);
        File.SetAttributes(Path.Combine(nested, "file.txt"), FileAttributes.ReadOnly);

        folder.Dispose();

        await Assert.That(Directory.Exists(folder.Path)).IsFalse();
    }

    [Test]
    public async Task Dispose_CalledTwice_DoesNotThrow()
    {
        var folder = new TemporaryFolder("nes-folder");

        folder.Dispose();

        await Assert.That(folder.Dispose).ThrowsNothing();
    }

    [Test]
    public async Task Dispose_WithDirectoryLinkOutOfTheFolder_KeepsTheTarget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var outside = new TemporaryFolder("nes-outside");
        var sentinel = outside.Combine("sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "keep", cancellationToken);
        var folder = new TemporaryFolder("nes-folder");
        try
        {
            _ = Directory.CreateSymbolicLink(folder.Combine("link"), outside.Path);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            folder.Dispose();
            return;
        }

        folder.Dispose();

        await Assert.That(Directory.Exists(folder.Path)).IsFalse();
        await Assert.That(File.Exists(sentinel)).IsTrue();
    }

    [Test]
    public async Task Dispose_WithFileLinkOutOfTheFolder_KeepsTheTarget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var outside = new TemporaryFolder("nes-outside");
        var sentinel = outside.Combine("sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "keep", cancellationToken);
        var folder = new TemporaryFolder("nes-folder");
        try
        {
            _ = File.CreateSymbolicLink(folder.Combine("link.txt"), sentinel);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            folder.Dispose();
            return;
        }

        folder.Dispose();

        await Assert.That(Directory.Exists(folder.Path)).IsFalse();
        await Assert.That(await File.ReadAllTextAsync(sentinel, cancellationToken)).IsEqualTo("keep");
    }
}
