namespace NetEvolve.Schemas.Tests.Unit.Testing;

using System;
using System.Diagnostics;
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

    [Test]
    public async Task Dispose_WithReadOnlyDirectory_RemovesTheFolder()
    {
        var folder = new TemporaryFolder("nes-folder");
        var nested = Directory.CreateDirectory(folder.Combine("read-only"));
        nested.Attributes |= FileAttributes.ReadOnly;

        folder.Dispose();

        await Assert.That(Directory.Exists(folder.Path)).IsFalse();
    }

    // Junctions need no special rights, unlike symbolic links, so this also runs on an unelevated Windows.
    [Test]
    public async Task Dispose_WithJunctionOutOfTheFolder_KeepsTheTarget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Skip.Unless(OperatingSystem.IsWindows(), "Junctions exist only on Windows.");
        using var outside = new TemporaryFolder("nes-outside");
        var sentinel = outside.Combine("sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "keep", cancellationToken);
        var folder = new TemporaryFolder("nes-folder");
        var link = folder.Combine("junction");
        var info = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{outside.Path}\"")
        {
            RedirectStandardOutput = true,
        };
        using (var process = Process.Start(info)!)
        {
            _ = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
        }

        await Assert.That(File.Exists(Path.Combine(link, "sentinel.txt"))).IsTrue();

        folder.Dispose();

        await Assert.That(Directory.Exists(folder.Path)).IsFalse();
        await Assert.That(File.Exists(sentinel)).IsTrue();
    }

    [Test]
    public async Task Combine_AppendsTheSegmentsToThePathOfTheFolder()
    {
        using var folder = new TemporaryFolder("nes-folder");

        await Assert.That(folder.Combine("a", "b.txt")).IsEqualTo(Path.Combine(folder.Path, "a", "b.txt"));
    }

    [Test]
    public async Task Delete_SingleReadOnlyFile_RemovesTheFile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var folder = new TemporaryFolder("nes-folder");
        var file = folder.Combine("single.txt");
        await File.WriteAllTextAsync(file, "x", cancellationToken);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        TemporaryFolder.Delete(file);

        await Assert.That(File.Exists(file)).IsFalse();
    }

    [Test]
    public async Task Delete_MissingPath_DoesNothing()
    {
        using var folder = new TemporaryFolder("nes-folder");

        await Assert.That(() => TemporaryFolder.Delete(folder.Combine("missing"))).ThrowsNothing();
    }

    [Test]
    public async Task Delete_DirectoryLinkItself_RemovesOnlyTheLink(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var outside = new TemporaryFolder("nes-outside");
        var sentinel = outside.Combine("sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "keep", cancellationToken);
        using var folder = new TemporaryFolder("nes-folder");
        var link = folder.Combine("link");
        try
        {
            _ = Directory.CreateSymbolicLink(link, outside.Path);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            return;
        }

        TemporaryFolder.Delete(link);

        await Assert.That(Directory.Exists(link)).IsFalse();
        await Assert.That(File.Exists(sentinel)).IsTrue();
    }

    [Test]
    public async Task Delete_EmptyPath_Throws() =>
        await Assert.That(() => TemporaryFolder.Delete(string.Empty)).Throws<ArgumentException>();

    [Test]
    public async Task Constructor_EmptyPrefix_Throws() =>
        await Assert.That(() => new TemporaryFolder(string.Empty)).Throws<ArgumentException>();
}
