namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;

/// <summary>The behavior of the functions of the EXPath File Module 4.0 that a host has opted into.</summary>
public class FileFunctionTests
{
    private static string Sep => Path.DirectorySeparatorChar.ToString();

    [Test]
    public async Task Separators_AreThoseOfThePlatform()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();

        await Assert.That(FileHarness.Run("file:dir-separator()", policy)).IsEqualTo("string:" + Sep);
        await Assert.That(FileHarness.Run("file:path-separator()", policy)).IsEqualTo("string:" + Path.PathSeparator);
        await Assert.That(FileHarness.Run("file:line-separator()", policy)).IsEqualTo("string:" + Environment.NewLine);
    }

    [Test]
    public async Task BaseDir_AndCurrentDir_AreTheConfiguredBaseDirectory_WithATrailingSeparator()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();
        var expected = "string:" + sandbox.Root + Sep;

        await Assert.That(FileHarness.Run("file:base-dir()", policy)).IsEqualTo(expected);
        await Assert.That(FileHarness.Run("file:current-dir()", policy)).IsEqualTo(expected);
    }

    [Test]
    public async Task RelativePaths_ResolveAgainstTheBaseDirectory_NotTheProcessDirectory()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], baseDirectory: sandbox.At("sub"));

        await Assert.That(FileHarness.Run("file:read-text('b.txt')", policy)).IsEqualTo("string:beta");
        await Assert.That(FileHarness.Run("file:exists('a.txt')", policy)).IsEqualTo("boolean:False");
    }

    [Test]
    [Arguments("file:name('/x/y/hello.txt')", "string:hello.txt")]
    [Arguments("file:name('/x/y/dir/')", "string:dir")]
    [Arguments("file:name('')", "string:")]
    [Arguments("file:name('/')", "string:")]
    [Arguments("file:is-absolute('a/b')", "boolean:False")]
    [Arguments("file:is-absolute('')", "boolean:False")]
    public async Task PathFunctions_WorkOnTheText(string call, string expected)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Run(call, sandbox.ReadOnly())).IsEqualTo(expected);
    }

    [Test]
    public async Task IsAbsolute_IsTrueForARootedPath()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Run($"file:is-absolute({FileHarness.Lit(sandbox.Root)})", sandbox.ReadOnly()))
            .IsEqualTo("boolean:True");
    }

    [Test]
    public async Task ResolvePath_ReturnsAnAbsolutePathInsideTheRoot()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Run("file:resolve-path('a.txt')", sandbox.ReadOnly()))
            .IsEqualTo("string:" + sandbox.At("a.txt"));
        await Assert
            .That(FileHarness.Run("file:resolve-path('sub/')", sandbox.ReadOnly()))
            .IsEqualTo("string:" + sandbox.At("sub") + Sep);
        await Assert
            .That(
                FileHarness.Run(
                    "file:resolve-path('x.txt', file:base-dir() || 'sub' || file:dir-separator())",
                    sandbox.ReadOnly()
                )
            )
            .IsEqualTo("string:" + sandbox.At("sub") + Sep + "x.txt");
    }

    [Test]
    public async Task PathToUri_ReturnsAFileUri()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(
                FileHarness.Run("file:path-to-uri('a.txt') => string() => starts-with('file:///')", sandbox.ReadOnly())
            )
            .IsEqualTo("boolean:True");
        await Assert
            .That(
                FileHarness.Run("file:path-to-uri('a.txt') => string() => ends-with('/root/a.txt')", sandbox.ReadOnly())
            )
            .IsEqualTo("boolean:True");
    }

    [Test]
    public async Task PathToNative_NeedsTheTargetToExist_AndDirectoriesEndInASeparator()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Run("file:path-to-native('a.txt')", sandbox.ReadOnly()))
            .IsEqualTo("string:" + sandbox.At("a.txt"));
        await Assert
            .That(FileHarness.Run("file:path-to-native('sub')", sandbox.ReadOnly()))
            .IsEqualTo("string:" + sandbox.At("sub") + Sep);
        await Assert
            .That(FileHarness.Code("file:path-to-native('nothing.txt')", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Err("not-found"));
    }

    [Test]
    public async Task Parent_ReturnsTheDirectory_AndNothingAboveTheRoot()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Run("file:parent('sub/b.txt')", sandbox.ReadOnly()))
            .IsEqualTo("string:" + sandbox.At("sub") + Sep);
        await Assert
            .That(FileHarness.Run("file:parent('a.txt')", sandbox.ReadOnly()))
            .IsEqualTo("string:" + sandbox.Root + Sep);
        await Assert.That(FileHarness.Run("file:parent('.')", sandbox.ReadOnly())).IsEqualTo("()");
    }

    [Test]
    [Arguments("file:exists('a.txt')", "boolean:True")]
    [Arguments("file:exists('sub')", "boolean:True")]
    [Arguments("file:exists('nothing.txt')", "boolean:False")]
    [Arguments("file:exists('.')", "boolean:True")]
    [Arguments("file:is-file('a.txt')", "boolean:True")]
    [Arguments("file:is-file('sub')", "boolean:False")]
    [Arguments("file:is-file('nothing.txt')", "boolean:False")]
    [Arguments("file:is-dir('sub')", "boolean:True")]
    [Arguments("file:is-dir('a.txt')", "boolean:False")]
    [Arguments("file:is-dir('.')", "boolean:True")]
    [Arguments("file:size('a.txt')", "integer:5")]
    [Arguments("file:size('sub')", "integer:0")]
    [Arguments("file:last-modified('a.txt') instance of xs:dateTime", "boolean:True")]
    [Arguments("timezone-from-dateTime(file:last-modified('a.txt')) = xs:dayTimeDuration('PT0S')", "boolean:True")]
    public async Task Queries_AnswerForTheFilesOfTheRoot(string call, string expected)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Run(call, sandbox.ReadOnly())).IsEqualTo(expected);
    }

    [Test]
    [Arguments("file:size('nothing.txt')", "not-found")]
    [Arguments("file:last-modified('nothing.txt')", "not-found")]
    [Arguments("file:read-text('nothing.txt')", "not-found")]
    [Arguments("file:read-binary('nothing.txt')", "not-found")]
    [Arguments("file:read-text('sub')", "is-dir")]
    [Arguments("file:read-binary('sub')", "is-dir")]
    [Arguments("file:read-text('a.txt', 'no-such-encoding')", "unknown-encoding")]
    [Arguments("file:list('nothing')", "not-found")]
    [Arguments("file:list('a.txt')", "no-dir")]
    [Arguments("file:children('nothing')", "not-found")]
    [Arguments("file:children('a.txt')", "no-dir")]
    [Arguments("file:read-binary('a.txt', -1)", "out-of-range")]
    [Arguments("file:read-binary('a.txt', 0, -1)", "out-of-range")]
    [Arguments("file:read-binary('a.txt', 3, 3)", "out-of-range")]
    [Arguments("file:read-binary('a.txt', 6)", "out-of-range")]
    public async Task Errors_AreThoseOfTheSpecification(string call, string code)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, sandbox.ReadOnly())).IsEqualTo(FileHarness.Err(code));
    }

    [Test]
    public async Task ReadText_DecodesWithTheEncoding_AndSkipsAByteOrderMark()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteBytes(sandbox.At("bom.txt"), [0xEF, 0xBB, 0xBF, 0x41, 0xC3, 0xA9]);
        FileSandbox.WriteBytes(sandbox.At("latin.txt"), [0x41, 0xE9]);
        var policy = sandbox.ReadOnly();

        await Assert
            .That(FileHarness.Run("string-to-codepoints(file:read-text('bom.txt')) => string-join(',')", policy))
            .IsEqualTo("string:65,233");
        await Assert
            .That(
                FileHarness.Run(
                    "string-to-codepoints(file:read-text('latin.txt', 'ISO-8859-1')) => string-join(',')",
                    policy
                )
            )
            .IsEqualTo("string:65,233");
        await Assert
            .That(FileHarness.Code("file:read-text('latin.txt')", policy))
            .IsEqualTo(FileHarness.Err("io-error"));
    }

    [Test]
    public async Task ReadTextLines_SplitsAtEveryNewlineSequence()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteBytes(sandbox.At("l.txt"), "one\r\ntwo\rthree\n\nfive\n"u8.ToArray());

        await Assert
            .That(FileHarness.Run("file:read-text-lines('l.txt') => string-join('|')", sandbox.ReadOnly()))
            .IsEqualTo("string:one|two|three||five");
    }

    [Test]
    public async Task ReadBinary_ReturnsTheRequestedRange()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();

        await Assert.That(FileHarness.Run("file:read-binary('a.txt')", policy)).IsEqualTo("b64:616C706861");
        await Assert.That(FileHarness.Run("file:read-binary('a.txt', 1, 2)", policy)).IsEqualTo("b64:6C70");
        await Assert.That(FileHarness.Run("file:read-binary('a.txt', 3)", policy)).IsEqualTo("b64:6861");
        await Assert.That(FileHarness.Run("file:read-binary('a.txt', 5)", policy)).IsEqualTo("b64:");
    }

    [Test]
    [Arguments("file:read-binary('a.txt', length := 2)", "b64:616C")]
    [Arguments("file:read-binary('a.txt', offset := 3)", "b64:6861")]
    [Arguments("file:read-binary(file := 'a.txt', offset := 1, length := 1)", "b64:6C")]
    [Arguments("file:list('.', pattern := '*.txt')", "string:a.txt")]
    public async Task KeywordArguments_BindByTheNamesOfTheSpecification(string call, string expected)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Run(call, sandbox.ReadOnly())).IsEqualTo(expected);
    }

    [Test]
    public async Task List_AndChildren_ReturnTheEntriesOfADirectory()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();

        await Assert
            .That(FileHarness.Run("file:list('.') => sort() => string-join('|')", policy))
            .IsEqualTo("string:a.txt|sub" + Sep);
        await Assert.That(FileHarness.Run("file:list('.', (), '*.txt')", policy)).IsEqualTo("string:a.txt");
        await Assert.That(FileHarness.Run("file:list('.', false(), '?.txt')", policy)).IsEqualTo("string:a.txt");
        await Assert.That(FileHarness.Run("file:list('sub')", policy)).IsEqualTo("string:b.txt");
        await Assert
            .That(FileHarness.Run("file:children('.') => sort() => string-join('|')", policy))
            .IsEqualTo("string:" + sandbox.At("a.txt") + "|" + sandbox.At("sub") + Sep);
    }

    [Test]
    public async Task WriteText_CreatesAndOverwrites_AndWriteTextLines_AddsTheLineSeparator()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert.That(FileHarness.Run("file:write-text('n.txt', 'one')", policy)).IsEqualTo("()");
        await Assert.That(FileHarness.Run("file:write-text('n.txt', 'two')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("n.txt"))).IsEqualTo("two");

        await Assert.That(FileHarness.Run("file:write-text-lines('l.txt', ('a', 'b'))", policy)).IsEqualTo("()");
        await Assert
            .That(FileSandbox.ReadText(sandbox.At("l.txt")))
            .IsEqualTo("a" + Environment.NewLine + "b" + Environment.NewLine);

        await Assert
            .That(FileHarness.Run("file:write-text('e.txt', codepoints-to-string(233), 'ISO-8859-1')", policy))
            .IsEqualTo("()");
        await Assert.That(FileSandbox.ReadBytes(sandbox.At("e.txt"))).IsEquivalentTo(new byte[] { 0xE9 });
    }

    [Test]
    public async Task Append_AddsToTheEnd_AndCreatesAMissingFile()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert.That(FileHarness.Run("file:append-text('a.txt', '!')", policy)).IsEqualTo("()");
        await Assert.That(FileHarness.Run("file:append-text-lines('a.txt', 'x')", policy)).IsEqualTo("()");
        await Assert
            .That(FileHarness.Run("file:append-binary('a.txt', xs:base64Binary('Wg=='))", policy))
            .IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha!x" + Environment.NewLine + "Z");

        await Assert.That(FileHarness.Run("file:append-text('fresh.txt', 'x')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("fresh.txt"))).IsEqualTo("x");
    }

    [Test]
    public async Task WriteBinary_OverwritesOrPatchesAtAnOffset()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert
            .That(FileHarness.Run("file:write-binary('w.bin', xs:base64Binary('QUJD'))", policy))
            .IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.bin"))).IsEqualTo("ABC");
        await Assert
            .That(FileHarness.Run("file:write-binary('w.bin', xs:base64Binary('RQ=='), 0)", policy))
            .IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.bin"))).IsEqualTo("EBC");
        await Assert
            .That(FileHarness.Run("file:write-binary('w.bin', xs:base64Binary('RA=='), 3)", policy))
            .IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.bin"))).IsEqualTo("EBCD");
        await Assert
            .That(FileHarness.Code("file:write-binary('w.bin', xs:base64Binary('RA=='), 9)", policy))
            .IsEqualTo(FileHarness.Err("out-of-range"));
        await Assert
            .That(FileHarness.Code("file:write-binary('w.bin', xs:base64Binary('RA=='), -1)", policy))
            .IsEqualTo(FileHarness.Err("out-of-range"));
    }

    [Test]
    public async Task Write_NeedsAnExistingParent_AndRefusesADirectory()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert
            .That(FileHarness.Code("file:write-text('missing/n.txt', 'x')", policy))
            .IsEqualTo(FileHarness.Err("no-dir"));
        await Assert.That(FileHarness.Code("file:write-text('sub', 'x')", policy)).IsEqualTo(FileHarness.Err("is-dir"));
        await Assert
            .That(FileHarness.Code("file:append-text('missing/n.txt', 'x')", policy))
            .IsEqualTo(FileHarness.Err("no-dir"));
        await Assert
            .That(FileHarness.Code("file:write-text('n.txt', 'x', 'no-such-encoding')", policy))
            .IsEqualTo(FileHarness.Err("unknown-encoding"));
        await Assert.That(File.Exists(sandbox.At("n.txt"))).IsFalse();
    }

    [Test]
    public async Task CreateDir_CreatesParents_AndDoesNothingForAnExistingDirectory()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert.That(FileHarness.Run("file:create-dir('x/y/z')", policy)).IsEqualTo("()");
        await Assert.That(Directory.Exists(sandbox.At("x/y/z"))).IsTrue();
        await Assert.That(FileHarness.Run("file:create-dir('x/y/z')", policy)).IsEqualTo("()");
        await Assert.That(FileHarness.Run("file:create-dir('.')", policy)).IsEqualTo("()");
        await Assert.That(FileHarness.Code("file:create-dir('a.txt')", policy)).IsEqualTo(FileHarness.Err("exists"));
        await Assert
            .That(FileHarness.Code("file:create-dir('a.txt/below')", policy))
            .IsEqualTo(FileHarness.Err("exists"));
    }

    [Test]
    public async Task Delete_RemovesAFileOrAnEmptyDirectory_AndRefusesANonEmptyOne()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();
        _ = Directory.CreateDirectory(sandbox.At("empty"));

        await Assert.That(FileHarness.Run("file:delete('a.txt')", policy)).IsEqualTo("()");
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsFalse();
        await Assert.That(FileHarness.Run("file:delete('empty')", policy)).IsEqualTo("()");
        await Assert.That(Directory.Exists(sandbox.At("empty"))).IsFalse();
        await Assert.That(FileHarness.Code("file:delete('sub')", policy)).IsEqualTo(FileHarness.Err("is-dir"));
        await Assert.That(File.Exists(sandbox.At("sub/b.txt"))).IsTrue();
        await Assert.That(FileHarness.Run("file:delete('nothing.txt')", policy)).IsEqualTo("()");
    }

    [Test]
    public async Task Functions_AreNotFolded_EachCallReadsTheFileSystemAgain()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        await Assert.That(FileHarness.Run("file:exists('n.txt')", policy)).IsEqualTo("boolean:False");
        await Assert
            .That(FileHarness.Run("file:write-text('n.txt', 'x'), file:exists('n.txt')", policy))
            .IsEqualTo("boolean:True");
        await Assert.That(FileHarness.Run("file:exists('n.txt')", policy)).IsEqualTo("boolean:True");
    }
}
