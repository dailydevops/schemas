namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>The refusal and error paths of the file module: malformed <c>file:</c> URIs, paths that cannot be inspected, limits, and file system errors.</summary>
public class FileRefusalTests
{
    [Test]
    [Arguments("file:", "must have an absolute path")]
    [Arguments("file:a.txt", "must have an absolute path")]
    [Arguments("file://localhost", "must have an absolute path")]
    [Arguments("file://evil", "with an authority")]
    [Arguments("file:///a.txt#x", "a query or a fragment")]
    [Arguments("file:///%", "bad escape")]
    [Arguments("file:///%2", "bad escape")]
    [Arguments("file:///%zz", "bad escape")]
    [Arguments("file:///%4g", "bad escape")]
    [Arguments("file:///%41é", "raw non-ASCII")]
    [Arguments("file:///%FF", "invalid escape sequence")]
    [Arguments("file:///%09", "control character")]
    [Arguments("file:///%7f", "control character")]
    [Arguments("file:///a%5Cb", "has a separator")]
    public async Task MalformedFileUri_IsDeniedForItsReason(string reference, string reason)
    {
        ArgumentNullException.ThrowIfNull(reference);
        using var sandbox = new FileSandbox();
        var call = $"file:exists({FileHarness.Lit(reference)})";

        await Assert.That(FileHarness.Code(call, sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Message(call, sandbox.ReadOnly())).Contains(reason);
    }

    [Test]
    public async Task FileUri_OfTheFileSystemRoot_IsDenied()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Code("file:exists('file:///')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task FileUri_WithLocalhostAndEscapes_StaysInsideTheRoot()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteText(sandbox.At("é J.txt"), "accent");
        var root = "file://localhost/" + sandbox.Root.Replace('\\', '/').TrimStart('/');
        var policy = sandbox.ReadOnly();

        await Assert
            .That(FileHarness.Run($"file:read-text({FileHarness.Lit(root + "/%c3%A9%20%4a.txt")})", policy))
            .IsEqualTo("string:accent");
        await Assert
            .That(FileHarness.Run($"file:resolve-path({FileHarness.Lit(root + "/sub/")})", policy))
            .IsEqualTo("string:" + sandbox.At("sub") + Path.DirectorySeparatorChar);

        // A function on the text normalizes "..", and the result must still be inside a root.
        await Assert
            .That(FileHarness.Code($"file:resolve-path({FileHarness.Lit(root + "/%2e%2e/outside.txt")})", policy))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task PathComponent_ThatCannotBeInspected_IsNeverAccepted()
    {
        using var sandbox = new FileSandbox();
        var name = new string('n', 300);

        // Windows may report such a name as missing instead; either way nothing is found and nothing is written.
        await Assert.That(FileHarness.Code($"file:read-text('{name}')", sandbox.ReadOnly())).IsNotEqualTo("none");
        await Assert
            .That(FileHarness.Code($"file:write-text('{name}/f', 'x')", sandbox.ReadWrite()))
            .IsNotEqualTo("none");
        if (!OperatingSystem.IsWindows())
        {
            await Assert
                .That(FileHarness.Message($"file:exists('{name}')", sandbox.ReadOnly()))
                .Contains("cannot be inspected");
        }
    }

    [Test]
    public async Task WriteOnlyRoot_HidesThatAPathHasALink()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("out"), sandbox.Sibling, directory: true);
        var policy = new XPathFileAccess([], [sandbox.Root]);

        await Assert
            .That(FileHarness.Message("file:write-text('out/new.txt', 'x')", policy))
            .Contains("the write is not possible.");
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "new.txt"))).IsFalse();
    }

    [Test]
    public async Task Policy_TheBaseDirectory_MayLieInAWriteRootOnly()
    {
        using var sandbox = new FileSandbox();

        await Assert.That(new XPathFileAccess([], [sandbox.Root]).BaseDirectory).IsEqualTo(sandbox.Root);
        await Assert
            .That(new XPathFileAccess([sandbox.Sibling], [sandbox.Root], sandbox.At("sub")).BaseDirectory)
            .IsEqualTo(sandbox.At("sub"));
    }

    [Test]
    [Arguments("file:exists('')", "boolean:True")]
    [Arguments("file:name('')", "string:")]
    [Arguments("file:name('/')", "string:")]
    [Arguments("file:list('.', (), '*b')", "string:sub{sep}")]
    [Arguments("file:list('.', (), 'a.txt*')", "string:a.txt")]
    [Arguments("file:list('.', (), '*.t?t')", "string:a.txt")]
    [Arguments("file:list('.', (), 'a*z*')", "()")]
    [Arguments("file:list('.', (), 'a')", "()")]
    [Arguments("ends-with(string(file:path-to-uri('sub/')), '/sub/')", "boolean:True")]
    public async Task PathAndPatternEdges_AreAnswered(string call, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Run(call, sandbox.ReadOnly()))
            .IsEqualTo(expected.Replace("{sep}", Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal));
    }

    [Test]
    public async Task ResolvePath_RefusesARelativeOrUriBase()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Code("file:resolve-path('a.txt', 'rel/')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Err("is-relative"));
        await Assert
            .That(FileHarness.Code("file:resolve-path('a.txt', 'file:x')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    [Arguments("file:read-text('a.txt', 5)", "access-denied")]
    [Arguments("file:read-text('bad.txt')", "io-error")]
    [Arguments("file:write-text('n.txt', 'é', 'US-ASCII')", "io-error")]
    public async Task ContentAndOptions_ThatCannotBeHonored_AreRefused(string call, string code)
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteBytes(sandbox.At("bad.txt"), [0x41, 0x01]);

        await Assert.That(FileHarness.Code(call, sandbox.ReadWrite())).IsEqualTo(FileHarness.Err(code));
        await Assert.That(File.Exists(sandbox.At("n.txt"))).IsFalse();
    }

    [Test]
    public async Task ContextLimits_BoundTextReadsAndListings()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteText(sandbox.At("empty.txt"), string.Empty);
        FileSandbox.WriteText(sandbox.At("lines.txt"), "1\n2\n3\n");
        FileSandbox.WriteText(sandbox.At("long.txt"), new string('x', 200));

        await Assert.That(FileHarness.Run("file:read-text-lines('empty.txt')", sandbox.ReadOnly())).IsEqualTo("()");

        using var items = new XPathEvaluationContext
        {
            FileAccess = sandbox.ReadOnly(),
            Limits = XPathLimits.Default.WithMaxSequenceSize(2),
        };
        _ = await Assert
            .That(() => FileHarness.Run("file:read-text-lines('lines.txt')", items))
            .Throws<XPathException>();
        await Assert.That(FileHarness.Code("file:list('.')", items)).IsEqualTo(FileHarness.Err("limit-exceeded"));

        using var characters = new XPathEvaluationContext
        {
            FileAccess = sandbox.ReadOnly(),
            Limits = XPathLimits.Default.WithMaxStringLength(100),
        };
        _ = await Assert.That(() => FileHarness.Run("file:read-text('long.txt')", characters)).Throws<XPathException>();
    }

    [Test]
    [Arguments("file:read-text('locked.txt')", "could not be read")]
    [Arguments("file:list('locked')", "could not be listed")]
    [Arguments("file:delete('frozen/f.txt')", "could not be deleted")]
    [Arguments("file:create-dir('frozen/new')", "could not be created")]
    [Arguments("file:write-text('frozen/new.txt', 'x')", "could not be written")]
    public async Task FileSystemRefusal_IsAnIoError_AndHiddenInAWriteOnlyRoot(string call, string reason)
    {
        if (OperatingSystem.IsWindows())
        {
            Skip.Test("Permissions are set as Unix file modes.");
            return;
        }

        Skip.When(Environment.IsPrivilegedProcess, "A privileged process ignores file modes.");
        using var sandbox = new FileSandbox();
        var locked = sandbox.At("locked");
        var frozen = sandbox.At("frozen");
        _ = Directory.CreateDirectory(locked);
        _ = Directory.CreateDirectory(frozen);
        FileSandbox.WriteText(Path.Combine(frozen, "f.txt"), "kept");
        FileSandbox.WriteText(sandbox.At("locked.txt"), "secret");
        File.SetUnixFileMode(sandbox.At("locked.txt"), UnixFileMode.None);
        File.SetUnixFileMode(locked, UnixFileMode.None);
        File.SetUnixFileMode(frozen, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            await Assert.That(FileHarness.Code(call, sandbox.ReadWrite())).IsEqualTo(FileHarness.Err("io-error"));
            await Assert.That(FileHarness.Message(call, sandbox.ReadWrite())).Contains(reason);

            // Without a read root, the failure tells nothing: a read is outside, and every failed write reads the same.
            await Assert
                .That(FileHarness.Code(call, new XPathFileAccess([], [sandbox.Root])))
                .IsEqualTo(FileHarness.Denied);
        }
        finally
        {
            const UnixFileMode All = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            File.SetUnixFileMode(sandbox.At("locked.txt"), All);
            File.SetUnixFileMode(locked, All);
            File.SetUnixFileMode(frozen, All);
        }
    }
}
