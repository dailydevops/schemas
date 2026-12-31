namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Writes need an opt-in of their own, in roots of their own, and every read, write, and listing is bounded.</summary>
public class FileWriteAndLimitTests
{
    [Test]
    [Arguments("file:write-text('n.txt', 'x')")]
    [Arguments("file:write-text-lines('n.txt', 'x')")]
    [Arguments("file:write-binary('n.txt', xs:base64Binary('AA=='))")]
    [Arguments("file:append-text('a.txt', 'x')")]
    [Arguments("file:append-text-lines('a.txt', 'x')")]
    [Arguments("file:append-binary('a.txt', xs:base64Binary('AA=='))")]
    [Arguments("file:create-dir('newdir')")]
    [Arguments("file:delete('a.txt')")]
    [Arguments("file:delete('sub', true())")]
    public async Task ReadOnlyPolicy_DeniesEveryMutator_AndChangesNothing(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha");
        await Assert.That(File.Exists(sandbox.At("n.txt"))).IsFalse();
        await Assert.That(Directory.Exists(sandbox.At("newdir"))).IsFalse();
        await Assert.That(File.Exists(sandbox.At("sub/b.txt"))).IsTrue();
    }

    [Test]
    public async Task WriteRoot_IsSeparateFromTheReadRoot()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Sibling], baseDirectory: sandbox.Root);

        // A read root is not writable.
        await Assert.That(FileHarness.Code("file:write-text('n.txt', 'x')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("n.txt"))).IsFalse();

        // A write root is not readable, and a write into it needs a path inside it.
        var target = Path.Combine(sandbox.Sibling, "w.txt");
        await Assert.That(FileHarness.Run($"file:write-text({FileHarness.Lit(target)}, 'x')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(target)).IsEqualTo("x");
        await Assert
            .That(FileHarness.Code($"file:read-text({FileHarness.Lit(target)})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:exists({FileHarness.Lit(target)})", policy))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task WriteOutsideTheWriteRoot_IsDenied_ExistingOrNot()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert
            .That(FileHarness.Code($"file:write-text({FileHarness.Lit(sandbox.Outside)}, 'x')", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:write-text({FileHarness.Lit(sandbox.Outside + ".new")}, 'x')", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:write-text('../new.txt', 'x')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:create-dir('../d')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:delete('../outside.txt')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileSandbox.ReadText(sandbox.Outside)).IsEqualTo("outside");
        await Assert.That(File.Exists(sandbox.Outside + ".new")).IsFalse();
    }

    [Test]
    [Arguments(5, "string:alpha")]
    [Arguments(6, "string:alpha")]
    public async Task ReadLimit_AllowsAFileUpToTheLimit(long limit, string expected)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Run("file:read-text('a.txt')", sandbox.ReadOnly(limit))).IsEqualTo(expected);
    }

    [Test]
    public async Task ReadLimit_RefusesAFileOneByteOverTheLimit()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly(maxReadBytes: 4);
        var limit = FileHarness.Err("limit-exceeded");

        await Assert.That(FileHarness.Code("file:read-text('a.txt')", policy)).IsEqualTo(limit);
        await Assert.That(FileHarness.Code("file:read-text-lines('a.txt')", policy)).IsEqualTo(limit);
        await Assert.That(FileHarness.Code("file:read-binary('a.txt')", policy)).IsEqualTo(limit);
    }

    [Test]
    public async Task ReadLimit_CountsTheBytesRead_NotTheLengthTheFileSystemReports()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteBytes(sandbox.At("big.bin"), new byte[100]);
        var policy = sandbox.ReadOnly(maxReadBytes: 10);

        await Assert
            .That(FileHarness.Code("file:read-binary('big.bin')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));

        // A chunk within the limit of a larger file is read, and a chunk above it is not.
        await Assert
            .That(FileHarness.Run("bin:length(file:read-binary('big.bin', 90, 10))", policy))
            .IsEqualTo("integer:10");
        await Assert
            .That(FileHarness.Code("file:read-binary('big.bin', 0, 11)", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }

    [Test]
    public async Task ReadLimit_AppliesToTheOctetsOfEveryTextRead()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteText(sandbox.At("lines.txt"), "one\ntwo\nthree\n");

        await Assert
            .That(FileHarness.Code("file:read-text-lines('lines.txt')", sandbox.ReadOnly(maxReadBytes: 13)))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert
            .That(FileHarness.Run("count(file:read-text-lines('lines.txt'))", sandbox.ReadOnly(maxReadBytes: 14)))
            .IsEqualTo("integer:3");
    }

    [Test]
    public async Task WriteLimit_AllowsTheLimit_AndRefusesOneByteOver()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite(maxWriteBytes: 4);

        await Assert.That(FileHarness.Run("file:write-text('w.txt', 'abcd')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.txt"))).IsEqualTo("abcd");

        await Assert
            .That(FileHarness.Code("file:write-text('w2.txt', 'abcde')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("w2.txt"))).IsFalse();
    }

    [Test]
    public async Task WriteLimit_CountsTheEncodedOctets_NotTheCharacters()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite(maxWriteBytes: 3);

        // Two characters, four octets in UTF-8.
        await Assert
            .That(FileHarness.Code("file:write-text('w.txt', codepoints-to-string((233, 233)))", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("w.txt"))).IsFalse();
    }

    [Test]
    public async Task WriteLimit_AppendChecksTheExistingBytesPlusTheNewOnes()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite(maxWriteBytes: 7);

        // a.txt holds five octets.
        await Assert.That(FileHarness.Run("file:append-text('a.txt', 'ab')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alphaab");
        await Assert
            .That(FileHarness.Code("file:append-text('a.txt', 'c')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert
            .That(FileHarness.Code("file:append-binary('a.txt', xs:base64Binary('AA=='))", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alphaab");
    }

    [Test]
    public async Task WriteLimit_WriteBinaryAtAnOffsetChecksTheResultingSize()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite(maxWriteBytes: 6);

        await Assert
            .That(FileHarness.Code("file:write-binary('a.txt', xs:base64Binary('AAAA'), 4)", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha");
        await Assert
            .That(FileHarness.Run("file:write-binary('a.txt', xs:base64Binary('AA=='), 4)", policy))
            .IsEqualTo("()");
        await Assert.That(FileSandbox.ReadBytes(sandbox.At("a.txt")).Length).IsEqualTo(5);
    }

    [Test]
    public async Task EntryLimit_BoundsListingsAtTheLimitAndOverIt()
    {
        using var sandbox = new FileSandbox();
        for (var i = 0; i < 3; i++)
        {
            FileSandbox.WriteText(sandbox.At($"f{i}.txt"), "x");
        }

        // The directory holds a.txt, sub, f0, f1, f2: five entries.
        await Assert
            .That(FileHarness.Run("count(file:list('.'))", sandbox.ReadOnly(maxEntries: 5)))
            .IsEqualTo("integer:5");
        await Assert
            .That(FileHarness.Run("count(file:children('.'))", sandbox.ReadOnly(maxEntries: 5)))
            .IsEqualTo("integer:5");
        await Assert
            .That(FileHarness.Code("file:list('.')", sandbox.ReadOnly(maxEntries: 4)))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert
            .That(FileHarness.Code("file:children('.')", sandbox.ReadOnly(maxEntries: 4)))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }

    [Test]
    public async Task EntryLimit_CountsTheLinksThatAreLeftOut()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("l1"), sandbox.Outside, directory: false);
        FileSandbox.Link(sandbox.At("l2"), sandbox.Outside, directory: false);

        // a.txt, sub, and two links are four entries; two of them are listed.
        await Assert
            .That(FileHarness.Run("count(file:list('.'))", sandbox.ReadOnly(maxEntries: 4)))
            .IsEqualTo("integer:2");
        await Assert
            .That(FileHarness.Code("file:list('.')", sandbox.ReadOnly(maxEntries: 3)))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }

    [Test]
    public async Task RecursiveForms_AreDeniedInsteadOfWalkingATree()
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code("file:list('.', true())", sandbox.ReadOnly())).IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:size('sub', true())", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:delete('sub', true())", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("sub/b.txt"))).IsTrue();
    }

    [Test]
    public async Task DeferredFunctions_AreDeniedEvenWithWriteAccess()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert.That(FileHarness.Code("file:copy('a.txt', 'c.txt')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:move('a.txt', 'c.txt')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:create-temp-file()", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:create-temp-dir()", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:temp-dir()", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:list-roots()", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:descendants('.')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:write('a.txt', 'x')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:append('a.txt', 'x')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("c.txt"))).IsFalse();
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha");
    }
}
