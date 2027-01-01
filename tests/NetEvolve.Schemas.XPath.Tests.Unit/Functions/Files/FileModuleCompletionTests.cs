namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Files;

/// <summary>The options map of the text readers, the file library property, the escapes of <c>file:name</c>, and the UTF-16 append.</summary>
public class FileModuleCompletionTests
{
    private const string Codepoints = " => string-to-codepoints() => string-join(',')";

    private static void Write(FileSandbox sandbox, string name, params byte[] bytes) =>
        FileSandbox.WriteBytes(sandbox.At(name), bytes);

    [Test]
    [Arguments("file:read-text('t.txt', { 'normalize-newlines': false() })", "97,13,10,98,13,99")]
    [Arguments("file:read-text('t.txt', { 'normalize-newlines': true() })", "97,10,98,10,99")]
    [Arguments("file:read-text('t.txt', { })", "97,10,98,10,99")]
    [Arguments("file:read-text('t.txt', { 'encoding': 'ISO-8859-1', 'unknown-key': 1 })", "97,10,98,10,99")]
    [Arguments("file:read-text('t.txt')", "97,10,98,10,99")]
    public async Task ReadText_OptionsMap_NormalizesNewlinesByDefault(string query, string expected)
    {
        using var sandbox = new FileSandbox();
        Write(sandbox, "t.txt", 0x61, 0x0D, 0x0A, 0x62, 0x0D, 0x63);

        await Assert.That(FileHarness.Run(query + Codepoints, sandbox.ReadOnly())).IsEqualTo("string:" + expected);
    }

    [Test]
    public async Task ReadText_OptionsMap_EncodingOverridesAndEmptyInfers()
    {
        using var sandbox = new FileSandbox();
        Write(sandbox, "le.txt", 0x61, 0x00, 0x0D, 0x00, 0x0A, 0x00, 0x62, 0x00);
        Write(sandbox, "bom.txt", 0xFF, 0xFE, 0x61, 0x00, 0x0D, 0x00, 0x0A, 0x00, 0x62, 0x00);
        var policy = sandbox.ReadOnly();

        await Assert
            .That(FileHarness.Run("file:read-text('le.txt', { 'encoding': 'UTF-16LE' })" + Codepoints, policy))
            .IsEqualTo("string:97,10,98");
        await Assert
            .That(
                FileHarness.Run(
                    "file:read-text('bom.txt', { 'encoding': (), 'normalize-newlines': false() })" + Codepoints,
                    policy
                )
            )
            .IsEqualTo("string:97,13,10,98");
    }

    [Test]
    public async Task ReadTextLines_OptionsMap_SplitsTheSameWhateverTheNormalization()
    {
        using var sandbox = new FileSandbox();
        Write(sandbox, "t.txt", 0x61, 0x0D, 0x0A, 0x62);
        var policy = sandbox.ReadOnly();

        await Assert
            .That(FileHarness.Run("file:read-text-lines('t.txt', { 'normalize-newlines': false() })", policy))
            .IsEqualTo("string:a, string:b");
        await Assert
            .That(FileHarness.Run("file:read-text-lines('t.txt', { 'encoding': 'UTF-8' })", policy))
            .IsEqualTo("string:a, string:b");
    }

    [Test]
    [Arguments("file:read-text('n.txt', { 'encoding': 'UTF-8', 'fallback': false() })")]
    [Arguments("file:read-text('n.txt', { 'fallback': false() })")]
    [Arguments("file:read-text('n.txt', { })")]
    [Arguments("file:read-text-lines('n.txt', { 'encoding': 'UTF-8', 'fallback': false() })")]
    public async Task ReadText_WithoutFallback_StaysAnIoError(string query)
    {
        using var sandbox = new FileSandbox();
        Write(sandbox, "n.txt", 0x55, 0x00, 0x0A);

        await Assert.That(FileHarness.Code(query, sandbox.ReadOnly())).IsEqualTo(FileHarness.Err("io-error"));
    }

    [Test]
    public async Task ReadText_WithFallback_ReplacesWhatXmlDoesNotAllow()
    {
        using var sandbox = new FileSandbox();
        Write(sandbox, "n.txt", 0x55, 0x00, 0x3D, 0xFF, 0x0A);
        var policy = sandbox.ReadOnly();

        await Assert
            .That(
                FileHarness.Run("file:read-text('n.txt', { 'encoding': (), 'fallback': true() })" + Codepoints, policy)
            )
            .IsEqualTo("string:85,65533,61,65533,10");
        await Assert
            .That(FileHarness.Run("file:read-text-lines('n.txt', { 'fallback': true() })" + Codepoints, policy))
            .IsEqualTo("string:85,65533,61,65533");
    }

    [Test]
    [Arguments("file:read-text('a.txt', { 'encoding': 1 })", "err:XPTY0004")]
    [Arguments("file:read-text('a.txt', { 'fallback': 'yes' })", "err:XPTY0004")]
    [Arguments("file:read-text('a.txt', { 'normalize-newlines': (true(), false()) })", "err:XPTY0004")]
    [Arguments("file:read-text('a.txt', 1)", "err:XPTY0004")]
    [Arguments("file:read-text('a.txt', { 'encoding': 'nope' })", "unknown-encoding")]
    public async Task ReadText_BadOptions_AreRefused(string query, string expected)
    {
        using var sandbox = new FileSandbox();
        var code = FileHarness.Code(query, sandbox.ReadOnly());

        await Assert.That(code).IsEqualTo(expected == "unknown-encoding" ? FileHarness.Err(expected) : expected[4..]);
    }

    [Test]
    public async Task ReadText_OptionsMap_KeepsTheConfinement()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();
        var options = ", { 'encoding': 'UTF-8', 'fallback': true() })";

        await Assert
            .That(FileHarness.Code("file:read-text('../outside.txt'" + options, policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(
                FileHarness.Code("file:read-text-lines('" + sandbox.Outside.Replace('\\', '/') + "'" + options, policy)
            )
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:read-text('a.txt'" + options, (XPathFileAccess?)null))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task ReadText_OptionsMap_StillHonorsTheReadLimit()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(
                FileHarness.Code("file:read-text('a.txt', { 'fallback': true() })", sandbox.ReadOnly(maxReadBytes: 2))
            )
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }

    [Test]
    public async Task SupportsFileLibrary_ReportsTheGrantOfTheHost()
    {
        using var sandbox = new FileSandbox();
        const string Query = "system-properties()?#supports-file-library";

        await Assert.That(FileHarness.Run(Query, (XPathFileAccess?)null)).IsEqualTo("boolean:False");
        await Assert.That(FileHarness.Run(Query, sandbox.ReadOnly())).IsEqualTo("boolean:True");
        using var context = new XPathEvaluationContext { FileAccess = sandbox.ReadOnly() };
        await Assert.That(FileHarness.Run(Query, context)).IsEqualTo("boolean:True");
        context.Reset();
        await Assert.That(FileHarness.Run(Query, context)).IsEqualTo("boolean:False");
    }

    [Test]
    [Arguments("file:name('file:///tmp/my%20file.txt')", "my file.txt")]
    [Arguments("file:name('file:///tmp/dir%20x/')", "dir x")]
    [Arguments("file:name('file:///tmp/caf%C3%A9.txt')", "café.txt")]
    [Arguments("file:name('file:///tmp/plain.txt')", "plain.txt")]
    [Arguments("file:name('file:///tmp/bad%zz.txt')", "bad%zz.txt")]
    [Arguments("file:name('file:///tmp/bad%C3.txt')", "bad%C3.txt")]
    [Arguments("file:name('file:///tmp/a%00b')", "a%00b")]
    [Arguments("file:name('file:///tmp/a%01b')", "a%01b")]
    [Arguments("file:name('file:///tmp/a%EF%BF%BEb')", "a%EF%BF%BEb")]
    [Arguments("file:name('file:///tmp/a%2Fb')", "a%2Fb")]
    [Arguments("file:name('file:///tmp/a%5Cb')", "a%5Cb")]
    [Arguments("file:name('/tmp/my%20file.txt')", "my%20file.txt")]
    public async Task Name_DecodesTheEscapesOfAFileUri_Only(string query, string expected)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Run(query, sandbox.ReadOnly())).IsEqualTo("string:" + expected);
    }

    [Test]
    public async Task Name_WithoutAGrant_IsStillDenied() =>
        await Assert
            .That(FileHarness.Code("file:name('file:///tmp/my%20file.txt')", (XPathFileAccess?)null))
            .IsEqualTo(FileHarness.Denied);

    [Test]
    public async Task AppendText_Utf16_WritesOneByteOrderMarkAndKeepsTheOrderOfTheFile()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        _ = FileHarness.Run(
            "file:delete('u.txt'), file:append-text('u.txt', 'a', 'UTF-16'), file:append-text('u.txt', 'b', 'UTF-16'), file:append-text('u.txt', 'c', 'UTF-16')",
            policy
        );
        await Assert
            .That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("u.txt"))))
            .IsEqualTo("FEFF006100620063");

        Write(sandbox, "le.txt", 0xFF, 0xFE, 0x61, 0x00);
        _ = FileHarness.Run("file:append-text('le.txt', 'b', 'UTF-16')", policy);
        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("le.txt")))).IsEqualTo("FFFE61006200");

        Write(sandbox, "bare.txt", 0x00, 0x61);
        _ = FileHarness.Run("file:append-text('bare.txt', 'b', 'UTF-16')", policy);
        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("bare.txt")))).IsEqualTo("00610062");
    }

    [Test]
    public async Task WriteText_Utf16_AndOtherEncodings_AreUnchanged()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();

        _ = FileHarness.Run("file:write-text('w.txt', 'a', 'UTF-16')", policy);
        _ = FileHarness.Run("file:append-text('u8.txt', 'é', 'UTF-8')", policy);

        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("w.txt")))).IsEqualTo("0061");
        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("u8.txt")))).IsEqualTo("C3A9");
    }

    [Test]
    public async Task AppendText_Utf16_StaysInsideTheWriteRoot_AndTheLimit()
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.Code("file:append-text('../outside.txt', 'a', 'UTF-16')", sandbox.ReadWrite()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code("file:append-text('x.txt', 'abc', 'UTF-16')", sandbox.ReadWrite(maxWriteBytes: 7)))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("x.txt"))).IsFalse();
    }

    [Test]
    public async Task AppendText_Utf16_InAWriteOnlyRoot_ReadsNothingAndWritesNoMark()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Sibling]);

        _ = FileHarness.Run(
            "file:append-text('" + sandbox.Sibling.Replace('\\', '/') + "/w.txt', 'a', 'UTF-16')",
            policy
        );

        await Assert
            .That(Convert.ToHexString(FileSandbox.ReadBytes(Path.Combine(sandbox.Sibling, "w.txt"))))
            .IsEqualTo("0061");
    }

    [Test]
    public async Task AppendText_Utf16_ThroughALinkIntoAWriteOnlyArea_ReadsNothing()
    {
        Skip.Unless(OperatingSystem.IsWindows() || OperatingSystem.IsLinux(), "No handle path on this platform.");
        using var sandbox = new FileSandbox();
        var readRoot = sandbox.At("pub");
        var writeOnly = sandbox.At("secret");
        _ = Directory.CreateDirectory(readRoot);
        _ = Directory.CreateDirectory(writeOnly);
        var secret = Path.Combine(writeOnly, "s.txt");
        FileSandbox.WriteBytes(secret, [0xFF, 0xFE]);
        // The link stands for one that appears after the guard has accepted the path, so the guard is not asked here.
        var link = Path.Combine(readRoot, "link");
        FileSandbox.Link(link, writeOnly, directory: true);
        var policy = new XPathFileAccess([readRoot], [sandbox.Root]);
        var target = new GuardedPath(Path.Combine(link, "s.txt"), false, false, readable: true);
        var opened = false;

        _ = await Assert
            .That(() => FileWriting.Open(policy, target, _ => opened = true, readHead: true))
            .Throws<XPathException>();
        await Assert.That(opened).IsFalse();
    }

    [Test]
    public async Task AppendText_Utf16_ToAFileWithContent_ReservesNoByteOrderMark()
    {
        using var sandbox = new FileSandbox();
        Write(sandbox, "full.txt", 0x00, 0x61, 0x00, 0x62);
        var policy = sandbox.ReadWrite(maxWriteBytes: 6);

        _ = FileHarness.Run("file:append-text('full.txt', 'c', 'UTF-16')", policy);

        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("full.txt")))).IsEqualTo("006100620063");
        await Assert
            .That(FileHarness.Code("file:append-text('full.txt', 'd', 'UTF-16')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }
}
