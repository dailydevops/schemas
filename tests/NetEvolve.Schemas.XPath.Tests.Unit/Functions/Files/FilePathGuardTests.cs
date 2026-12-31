namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The confinement of an allowed access to the roots of the host: no traversal, no sibling directory with the same prefix, no link or junction
/// that leaves the root, and the same refusal whether the target exists or not.
/// </summary>
public class FilePathGuardTests
{
    [Test]
    [Arguments("file:read-text('../outside.txt')")]
    [Arguments("file:exists('../outside.txt')")]
    [Arguments("file:exists('../nothing-here.txt')")]
    [Arguments("file:is-file('../outside.txt')")]
    [Arguments("file:size('../outside.txt')")]
    [Arguments("file:list('..')")]
    [Arguments("file:children('../')")]
    [Arguments("file:read-text('sub/../../outside.txt')")]
    [Arguments("file:read-text('sub/../a.txt')")]
    [Arguments("file:read-text('./../outside.txt')")]
    [Arguments("file:read-binary('..')")]
    public async Task Traversal_IsDenied(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task AbsolutePath_OutsideTheRoots_IsDenied_ExistingOrNot()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();

        await Assert
            .That(FileHarness.Code($"file:read-text({FileHarness.Lit(sandbox.Outside)})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:exists({FileHarness.Lit(sandbox.Outside)})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:exists({FileHarness.Lit(sandbox.Outside + ".missing")})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:exists('/etc/passwd')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:list('/')", policy)).IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task SiblingDirectory_WithTheRootAsPrefix_IsDenied()
    {
        using var sandbox = new FileSandbox();
        var secret = Path.Combine(sandbox.Sibling, "secret.txt");

        await Assert
            .That(FileHarness.Code($"file:read-text({FileHarness.Lit(secret)})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:list({FileHarness.Lit(sandbox.Sibling)})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task FileUri_WithAnEncodedTraversal_IsDenied()
    {
        using var sandbox = new FileSandbox();
        var uri = "file:///" + sandbox.Root.Replace('\\', '/').TrimStart('/') + "/%2e%2e/outside.txt";
        var slash = "file://" + sandbox.Root.Replace('\\', '/') + "/sub%2f..%2f..%2foutside.txt";

        await Assert
            .That(FileHarness.Code($"file:read-text({FileHarness.Lit(uri)})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:read-text({FileHarness.Lit(slash)})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task FileUri_WithAForeignAuthorityOrAQuery_IsDenied()
    {
        using var sandbox = new FileSandbox();
        var path = sandbox.Root.Replace('\\', '/');

        await Assert
            .That(
                FileHarness.Code(
                    $"file:exists({FileHarness.Lit("file://evil.example" + path + "/a.txt")})",
                    sandbox.ReadOnly()
                )
            )
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(
                FileHarness.Code($"file:exists({FileHarness.Lit("file://" + path + "/a.txt?x=1")})", sandbox.ReadOnly())
            )
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:exists('http://example.org/a.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task FileUri_InsideTheRoot_IsRead()
    {
        using var sandbox = new FileSandbox();
        var uri = "file:///" + sandbox.Root.Replace('\\', '/').TrimStart('/') + "/a.txt";

        await Assert
            .That(FileHarness.Run($"file:read-text({FileHarness.Lit(uri)})", sandbox.ReadOnly()))
            .IsEqualTo("string:alpha");
    }

    [Test]
    [Arguments(9)]
    [Arguments(10)]
    [Arguments(13)]
    [Arguments(127)]
    public async Task ControlCharacter_InAPath_IsDenied(int codePoint)
    {
        using var sandbox = new FileSandbox();
        var call = $"file:exists('a' || codepoints-to-string({codePoint}) || '.txt')";

        await Assert.That(FileHarness.Code(call, sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task BackslashSegments_AreNotASeparatorOnUnix_AndStayInsideOnWindows()
    {
        using var sandbox = new FileSandbox();

        // On Unix a backslash is refused; on Windows it separates, so the traversal is the same one.
        await Assert
            .That(FileHarness.Code("file:exists('..\\outside.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task FileLink_ToAFileOutsideTheRoot_IsDenied()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("link.txt"), sandbox.Outside, directory: false);

        await Assert
            .That(FileHarness.Code("file:read-text('link.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:exists('link.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:size('link.txt')", sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task FileLink_ToAFileInsideTheRoot_IsDenied_TooBecauseNoLinkIsFollowed()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("inner.txt"), sandbox.At("a.txt"), directory: false);

        await Assert
            .That(FileHarness.Code("file:read-text('inner.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task DirectoryLink_ToADirectoryOutsideTheRoot_IsDenied()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("out"), sandbox.Sibling, directory: true);

        await Assert.That(FileHarness.Code("file:list('out')", sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:read-text('out/secret.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:is-dir('out')", sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task LinkInAParentComponent_IsDenied_ForAFileThatDoesNotExist()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("out"), sandbox.Sibling, directory: true);

        await Assert
            .That(FileHarness.Code("file:exists('out/nothing.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:write-text('out/new.txt', 'x')", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "new.txt"))).IsFalse();
    }

    [Test]
    public async Task DanglingLink_ToAPathOutsideTheRoot_IsNotWrittenThrough()
    {
        using var sandbox = new FileSandbox();
        var target = Path.Combine(sandbox.Sibling, "created-through-link.txt");
        FileSandbox.Link(sandbox.At("dangling.txt"), target, directory: false);

        await Assert
            .That(FileHarness.Code("file:write-text('dangling.txt', 'x')", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:append-text('dangling.txt', 'x')", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:write-binary('dangling.txt', xs:base64Binary('AA=='))", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(target)).IsFalse();
    }

    [Test]
    public async Task Link_InAListing_IsLeftOut()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("link.txt"), sandbox.Outside, directory: false);
        FileSandbox.Link(sandbox.At("out"), sandbox.Sibling, directory: true);

        await Assert
            .That(FileHarness.Run("file:list('.') => sort() => string-join(',')", sandbox.ReadOnly()))
            .IsEqualTo("string:a.txt,sub/");
        await Assert.That(FileHarness.Run("count(file:children('.'))", sandbox.ReadOnly())).IsEqualTo("integer:2");
    }

    [Test]
    public async Task LinkAsTheDeleteTarget_IsNotFollowed_AndNotDeleted()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("out"), sandbox.Sibling, directory: true);

        await Assert.That(FileHarness.Code("file:delete('out')", sandbox.ReadWrite())).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "secret.txt"))).IsTrue();
    }

    [Test]
    public async Task Root_CannotBeDeleted_EvenWithWriteAccess()
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code("file:delete('.')", sandbox.ReadWrite())).IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:delete({FileHarness.Lit(sandbox.Root)})", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(Directory.Exists(sandbox.Root)).IsTrue();
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
    }

    [Test]
    public async Task NestedRoot_IsARoot_WhicheverRootMatchesFirst()
    {
        using var sandbox = new FileSandbox();
        var nested = sandbox.At("out");
        _ = Directory.CreateDirectory(nested);
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root, nested]);

        // The directory is configured as a root, so it cannot be deleted or overwritten although the outer root matches first.
        await Assert
            .That(FileHarness.Code($"file:delete({FileHarness.Lit(nested)})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:delete('out')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:write-text('out', 'x')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(Directory.Exists(nested)).IsTrue();

        // What is inside it is not a root.
        await Assert
            .That(FileHarness.Run("file:write-text('out/f.txt', 'x'), file:delete('out/f.txt')", policy))
            .IsEqualTo("()");
    }

    [Test]
    public async Task Roots_AreReadOnlyCollections()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root]);

        await Assert.That(policy.ReadRoots is List<string>).IsFalse();
        await Assert.That(policy.WriteRoots is List<string>).IsFalse();
        await Assert.That(new XPathFileAccess([sandbox.Root]).WriteRoots.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Root_CannotBeMovedOrOverwritten()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Code($"file:write-text({FileHarness.Lit(sandbox.Root)}, 'x')", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:move('.', 'x')", sandbox.ReadWrite())).IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task Parent_OfARoot_IsNotRevealed()
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Run("file:parent('.')", sandbox.ReadOnly())).IsEqualTo("()");
        await Assert
            .That(FileHarness.Code($"file:resolve-path({FileHarness.Lit(sandbox.Outside)})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }
}
