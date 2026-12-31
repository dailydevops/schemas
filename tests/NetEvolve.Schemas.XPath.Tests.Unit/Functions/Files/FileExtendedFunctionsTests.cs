namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The functions of the File Module that need a second opt-in of the host (<see cref="XPathFileAccess.WithExtendedFunctions"/>): serializing writes,
/// copying and moving, walking a tree, temporary files, and the recursive forms. Without the opt-in every one of them stays denied.
/// </summary>
public class FileExtendedFunctionsTests
{
    private static XPathFileAccess Extended(
        FileSandbox sandbox,
        int maxEntries = 1_000,
        int maxCreatedEntries = 1_000
    ) =>
        new XPathFileAccess(
            [sandbox.Root],
            [sandbox.Root],
            maxEntries: maxEntries,
            maxCreatedEntries: maxCreatedEntries
        ).WithExtendedFunctions();

    private static string Run(string expression, XPathFileAccess policy) => FileHarness.Run(expression, policy);

    [Test]
    public async Task WithExtendedFunctions_IsAnotherPolicy_AndTheDefaultIsOff()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite();
        var extended = policy.WithExtendedFunctions();

        await Assert.That(policy.AllowExtendedFunctions).IsFalse();
        await Assert.That(extended.AllowExtendedFunctions).IsTrue();
        await Assert.That(extended).IsNotSameReferenceAs(policy);
        await Assert.That(extended.ReadRoots).IsEquivalentTo(policy.ReadRoots);
        await Assert.That(extended.WriteRoots).IsEquivalentTo(policy.WriteRoots);
        await Assert.That(extended.MaxEntries).IsEqualTo(policy.MaxEntries);
        await Assert.That(policy.WithExtendedFunctions(false).AllowExtendedFunctions).IsFalse();
    }

    [Test]
    [Arguments("file:write('n.txt', 'x')")]
    [Arguments("file:append('a.txt', 'x')")]
    [Arguments("file:copy('a.txt', 'c.txt')")]
    [Arguments("file:move('a.txt', 'c.txt')")]
    [Arguments("file:descendants('.')")]
    [Arguments("file:create-temp-file()")]
    [Arguments("file:create-temp-dir()")]
    [Arguments("file:temp-dir()")]
    [Arguments("file:list-roots()")]
    [Arguments("file:delete('sub', true())")]
    [Arguments("file:size('sub', true())")]
    [Arguments("file:list('.', true())")]
    public async Task WriteAccessAlone_StillDeniesTheExtendedFunctions(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, sandbox.ReadWrite())).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("c.txt"))).IsFalse();
        await Assert.That(File.Exists(sandbox.At("sub/b.txt"))).IsTrue();
    }

    [Test]
    public async Task Write_SerializesTheItemsWithTheParameters()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        _ = Run("file:write('w.txt', 'a<b&c')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.txt"))).IsEqualTo("a&lt;b&amp;c");

        _ = Run("file:write('w.txt', 1 to 5)", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.txt"))).IsEqualTo("1 2 3 4 5");

        _ = Run("file:write('w.json', map { 'a': 1 }, map { 'method': 'json' })", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.json"))).IsEqualTo("{\"a\":1}");

        _ = Run("file:write('w.txt', (1, 2), ())", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("w.txt"))).IsEqualTo("1 2");
    }

    [Test]
    public async Task Append_AddsToTheFile_AndWritesTheByteOrderMarkOnce()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        _ = Run("file:write-text('ap.txt', ''), file:append('ap.txt', ('a', 'b')), file:append('ap.txt', 'c')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("ap.txt"))).IsEqualTo("a bc");

        _ = Run("file:append('t.txt', ('a', 'b', 'c'), map { 'method': 'text', 'item-separator': '-' })", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("t.txt"))).IsEqualTo("a-b-c");

        _ = Run(
            "file:append('bom.txt', 'a', { 'method': 'text', 'byte-order-mark': true() }), file:append('bom.txt', 'b', { 'method': 'text', 'byte-order-mark': true() })",
            policy
        );
        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("bom.txt")))).IsEqualTo("EFBBBF6162");
    }

    [Test]
    [Arguments("file:write('.', 'x')", "{http://expath.org/ns/file}access-denied")]
    [Arguments("file:write('sub', 'x')", "{http://expath.org/ns/file}is-dir")]
    [Arguments("file:write('missing/w.txt', 'x')", "{http://expath.org/ns/file}no-dir")]
    [Arguments("file:write('w.txt', 'x', map { 'method': 'nope' })", "SESU0013")]
    public async Task Write_ReportsTheErrorsOfTheModule(string call, string code)
    {
        using var sandbox = new FileSandbox();
        var actual = FileHarness.Code(call, Extended(sandbox));

        await Assert.That(actual.EndsWith(code, StringComparison.Ordinal) || actual == code).IsTrue();
    }

    [Test]
    public async Task Write_RefusesAboveTheLimit_BeforeTheFileIsTouched()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root], maxWriteBytes: 8).WithExtendedFunctions();

        await Assert
            .That(FileHarness.Code("file:write('a.txt', string-join((1 to 100) ! 'x'))", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha");
    }

    [Test]
    public async Task Copy_ACopyOfAFileOverwritesTheTarget_IntoADirectory_AndKeepsTheSource()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        await Assert.That(Run("file:copy('a.txt', 'c.txt')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("c.txt"))).IsEqualTo("alpha");
        FileSandbox.WriteText(sandbox.At("c.txt"), "old");
        _ = Run("file:copy('a.txt', 'c.txt')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("c.txt"))).IsEqualTo("alpha");

        _ = Run("file:copy('a.txt', 'sub')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("sub/a.txt"))).IsEqualTo("alpha");
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
    }

    [Test]
    public async Task Copy_ACopyOfADirectory_CreatesParents_AndCopiesIntoAnExistingDirectory()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        _ = Run("file:copy('sub', 'new/deep/copy')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("new/deep/copy/b.txt"))).IsEqualTo("beta");

        _ = Directory.CreateDirectory(sandbox.At("target"));
        _ = Run("file:copy('sub', 'target')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("target/sub/b.txt"))).IsEqualTo("beta");
        await Assert.That(File.Exists(sandbox.At("sub/b.txt"))).IsTrue();
    }

    [Test]
    public async Task Copy_OntoItself_ChangesNothing()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        await Assert.That(Run("file:copy('a.txt', '.')", policy)).IsEqualTo("()");
        await Assert.That(Run("file:copy('sub', '.')", policy)).IsEqualTo("()");
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha");
        await Assert.That(FileSandbox.ReadText(sandbox.At("sub/b.txt"))).IsEqualTo("beta");
    }

    [Test]
    [Arguments("file:copy('sub', 'sub/inner')")]
    [Arguments("file:move('sub', 'sub/inner')")]
    public async Task CopyAndMove_OfADirectoryIntoItself_AreCyclic(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, Extended(sandbox))).IsEqualTo(FileHarness.Err("cyclic"));
        await Assert.That(Directory.Exists(sandbox.At("sub/inner"))).IsFalse();
    }

    [Test]
    public async Task Copy_OfAMissingSource_IsNotFound_AndOfADirectoryOntoAFile_Exists()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        await Assert.That(FileHarness.Code("file:copy('nope', 'x')", policy)).IsEqualTo(FileHarness.Err("not-found"));
        await Assert.That(FileHarness.Code("file:copy('sub', 'a.txt')", policy)).IsEqualTo(FileHarness.Err("exists"));
        await Assert.That(FileSandbox.ReadText(sandbox.At("a.txt"))).IsEqualTo("alpha");
    }

    [Test]
    public async Task Copy_NeedsAReadRootForTheSource_AndAWriteRootForTheTarget()
    {
        using var sandbox = new FileSandbox();
        var writeOnly = new XPathFileAccess(
            [sandbox.Sibling],
            [sandbox.Root],
            baseDirectory: sandbox.Sibling
        ).WithExtendedFunctions();
        var source = FileHarness.Lit(Path.Combine(sandbox.Sibling, "secret.txt"));

        // The source is read; the target is written: both roots matter.
        await Assert
            .That(FileHarness.Code($"file:copy({source}, {FileHarness.Lit(sandbox.At("leak.txt"))})", writeOnly))
            .IsEqualTo("none");
        await Assert.That(FileSandbox.ReadText(sandbox.At("leak.txt"))).IsEqualTo("secret");

        // The target outside the write roots is refused, and so is a source that is only a write root.
        await Assert
            .That(
                FileHarness.Code(
                    $"file:copy({source}, {FileHarness.Lit(Path.Combine(sandbox.Sibling, "x.txt"))})",
                    writeOnly
                )
            )
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(
                FileHarness.Code(
                    $"file:copy({FileHarness.Lit(sandbox.At("a.txt"))}, {FileHarness.Lit(sandbox.At("z.txt"))})",
                    writeOnly
                )
            )
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("z.txt"))).IsFalse();
    }

    [Test]
    public async Task Copy_CountsEveryCreatedEntry_AndCreatesNothingWhenTheLimitWouldBePassed()
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("big/d1"));
        FileSandbox.WriteText(sandbox.At("big/f1.txt"), "1");
        FileSandbox.WriteText(sandbox.At("big/d1/f2.txt"), "2");
        var policy = Extended(sandbox, maxCreatedEntries: 3);

        await Assert
            .That(FileHarness.Code("file:copy('big', 'copy')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(Directory.Exists(sandbox.At("copy"))).IsFalse();
    }

    [Test]
    public async Task Copy_DoesNotFollowOrCopyALinkInsideTheTree()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("sub/link.txt"), sandbox.Outside, directory: false);

        _ = Run("file:copy('sub', 'copy')", Extended(sandbox));

        await Assert.That(File.Exists(sandbox.At("copy/b.txt"))).IsTrue();
        await Assert.That(File.Exists(sandbox.At("copy/link.txt"))).IsFalse();
    }

    [Test]
    public async Task Move_RenamesAFileOrADirectory_AndCreatesParents()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        _ = Run("file:move('a.txt', 'moved.txt')", policy);
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsFalse();
        await Assert.That(FileSandbox.ReadText(sandbox.At("moved.txt"))).IsEqualTo("alpha");

        _ = Run("file:move('sub', 'new/sub/moved')", policy);
        await Assert.That(Directory.Exists(sandbox.At("sub"))).IsFalse();
        await Assert.That(FileSandbox.ReadText(sandbox.At("new/sub/moved/b.txt"))).IsEqualTo("beta");
    }

    [Test]
    public async Task Move_IntoADirectory_OverwritesAFile_AndRefusesADirectoryThatIsThere()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);
        _ = Directory.CreateDirectory(sandbox.At("target"));
        _ = Run("file:move('a.txt', 'target')", policy);
        await Assert.That(FileSandbox.ReadText(sandbox.At("target/a.txt"))).IsEqualTo("alpha");

        _ = Directory.CreateDirectory(sandbox.At("target/sub"));
        await Assert.That(FileHarness.Code("file:move('sub', 'target')", policy)).IsEqualTo(FileHarness.Err("exists"));
        await Assert.That(FileSandbox.ReadText(sandbox.At("sub/b.txt"))).IsEqualTo("beta");
    }

    [Test]
    public async Task Move_NeedsAWriteRootForTheSource_SoAReadOnlyTreeCannotBeEmptied()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess(
            [sandbox.Root],
            [sandbox.Sibling],
            baseDirectory: sandbox.Root
        ).WithExtendedFunctions();
        var target = FileHarness.Lit(Path.Combine(sandbox.Sibling, "stolen.txt"));

        await Assert
            .That(FileHarness.Code($"file:move({FileHarness.Lit(sandbox.At("a.txt"))}, {target})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "stolen.txt"))).IsFalse();
    }

    [Test]
    [Arguments("file:move('.', 'x')")]
    [Arguments("file:move('sub', '.')")]
    public async Task Move_NeverMovesARootOrIntoOne(string call)
    {
        using var sandbox = new FileSandbox();

        var code = FileHarness.Code(call, Extended(sandbox));

        await Assert
            .That(code is "none" || code == FileHarness.Denied || code.EndsWith("exists", StringComparison.Ordinal))
            .IsTrue();
        await Assert.That(Directory.Exists(sandbox.Root)).IsTrue();
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
        await Assert.That(File.Exists(sandbox.At("sub/b.txt"))).IsTrue();
    }

    [Test]
    public async Task Move_OfTheRoot_IsDenied()
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code("file:move('.', 'x')", Extended(sandbox))).IsEqualTo(FileHarness.Denied);
        await Assert.That(Directory.Exists(sandbox.Root)).IsTrue();
    }

    [Test]
    public async Task Descendants_ListsEveryFileAndDirectory_WithATrailingSeparatorForDirectories()
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("sub/deep"));
        FileSandbox.WriteText(sandbox.At("sub/deep/c.txt"), "c");
        var policy = Extended(sandbox);

        var all = Run("file:descendants('.') ! substring-after(translate(., '\\', '/'), '/root/')", policy);
        var items = all.Split(", ");
        string[] expected =
        [
            "string:a.txt",
            "string:sub/",
            "string:sub/b.txt",
            "string:sub/deep/",
            "string:sub/deep/c.txt",
        ];
        Array.Sort(items, StringComparer.Ordinal);
        Array.Sort(expected, StringComparer.Ordinal);

        await Assert.That(items).IsEquivalentTo(expected);
    }

    [Test]
    [Arguments("count(file:descendants('.', map { 'depth': 0 }))", "integer:2")]
    [Arguments("count(file:descendants('.', map { 'depth': 1 }))", "integer:4")]
    [Arguments("count(file:descendants('.', map { 'depth': () }))", "integer:5")]
    [Arguments("count(file:descendants('.', map { 'depth': 99 }))", "integer:5")]
    [Arguments("count(file:descendants('.', map { 'filter': file:is-dir#1 }))", "integer:2")]
    [Arguments("count(file:descendants('.', map { 'filter': fn($p) { ends-with($p, '.txt') } }))", "integer:3")]
    [Arguments("count(file:descendants('.', map { 'filter': fn($p) { () } }))", "integer:0")]
    [Arguments("count(file:descendants('.', map { 'recurse': fn($d) { false() } }))", "integer:2")]
    [Arguments("count(file:descendants('.', map { 'recurse': fn($d) { () } }))", "integer:2")]
    [Arguments("count(file:descendants('.', map { 'recurse': fn($d) { not(contains($d, 'deep')) } }))", "integer:4")]
    [Arguments("count(file:descendants('.', {}))", "integer:5")]
    [Arguments("count(file:descendants('.', ()))", "integer:5")]
    public async Task Descendants_AppliesTheOptions(string expression, string expected)
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("sub/deep"));
        FileSandbox.WriteText(sandbox.At("sub/deep/c.txt"), "c");

        await Assert.That(Run(expression, Extended(sandbox))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("file:descendants('missing')", "not-found")]
    [Arguments("file:descendants('a.txt')", "no-dir")]
    public async Task Descendants_ReportsTheErrorsOfTheModule(string call, string local)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, Extended(sandbox))).IsEqualTo(FileHarness.Err(local));
    }

    [Test]
    public async Task Descendants_StopsAtTheEntryLimitWhileWalking()
    {
        using var sandbox = new FileSandbox();
        for (var i = 0; i < 20; i++)
        {
            FileSandbox.WriteText(sandbox.At($"sub/f{i}.txt"), "x");
        }

        await Assert
            .That(FileHarness.Code("file:descendants('.')", Extended(sandbox, maxEntries: 5)))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }

    [Test]
    public async Task Descendants_NeitherFollowsNorNamesALink()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("lnk"), sandbox.Sibling, directory: true);

        var names = Run(
            "file:descendants('.') ! substring-after(translate(., '\\', '/'), '/root/')",
            Extended(sandbox)
        );

        await Assert.That(names.Contains("lnk", StringComparison.Ordinal)).IsFalse();
        await Assert.That(names.Contains("secret", StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task RecursiveForms_WalkTheTree_WithoutFollowingLinks()
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("sub/deep"));
        FileSandbox.WriteText(sandbox.At("sub/deep/c.txt"), "ccc");
        FileSandbox.Link(sandbox.At("sub/lnk"), sandbox.Sibling, directory: true);
        var policy = Extended(sandbox);

        await Assert.That(Run("file:size('.', true())", policy)).IsEqualTo("integer:12");
        await Assert.That(Run("file:size('sub', true())", policy)).IsEqualTo("integer:7");
        await Assert.That(Run("count(file:list('sub', true()))", policy)).IsEqualTo("integer:3");
        await Assert.That(Run("count(file:list('.', true(), '*.txt'))", policy)).IsEqualTo("integer:3");

        _ = Run("file:delete('sub', true())", policy);
        await Assert.That(Directory.Exists(sandbox.At("sub"))).IsFalse();
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "secret.txt"))).IsTrue();
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
    }

    [Test]
    public async Task RecursiveDelete_OfAMissingPath_IsQuiet_AndNeverDeletesARoot()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        await Assert.That(Run("file:delete('missing', true())", policy)).IsEqualTo("()");
        await Assert.That(FileHarness.Code("file:delete('.', true())", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
    }

    [Test]
    public async Task RecursiveForms_StopAtTheEntryLimit_BeforeDeletingAnything()
    {
        using var sandbox = new FileSandbox();
        for (var i = 0; i < 20; i++)
        {
            FileSandbox.WriteText(sandbox.At($"sub/f{i}.txt"), "x");
        }

        var policy = Extended(sandbox, maxEntries: 5);

        await Assert
            .That(FileHarness.Code("file:delete('sub', true())", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert
            .That(FileHarness.Code("file:size('sub', true())", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert
            .That(FileHarness.Code("file:list('sub', true())", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("sub/f0.txt"))).IsTrue();
    }

    [Test]
    public async Task CreateTempFile_CreatesAnEmptyFileInTheWriteRoot_WithAFreshNameEachTime()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        var first = Run("file:create-temp-file('pre', '.tmp')", policy);
        var second = Run("file:create-temp-file('pre', '.tmp')", policy);

        await Assert.That(first).IsNotEqualTo(second);
        await Assert
            .That(Run("let $f := file:create-temp-file('Z', '.t') return (file:is-file($f), file:size($f))", policy))
            .IsEqualTo("boolean:True, integer:0");
        await Assert
            .That(Run("let $f := file:create-temp-file() return file:is-file($f)", policy))
            .IsEqualTo("boolean:True");
        await Assert
            .That(
                Run(
                    "let $f := file:create-temp-file('Q', '.t') return starts-with(file:name($f), 'Q') and ends-with($f, '.t')",
                    policy
                )
            )
            .IsEqualTo("boolean:True");
        await Assert.That(Directory.GetFiles(sandbox.Root, "pre*.tmp").Length).IsEqualTo(2);
    }

    [Test]
    public async Task CreateTempDir_CreatesADirectory_AlsoInASubdirectoryOfTheWriteRoot()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        await Assert.That(Run("file:is-dir(file:create-temp-dir('K'))", policy)).IsEqualTo("boolean:True");
        await Assert.That(Run("file:is-dir(file:create-temp-dir())", policy)).IsEqualTo("boolean:True");
        await Assert.That(Run("file:is-dir(file:create-temp-dir((), '.tmp'))", policy)).IsEqualTo("boolean:True");
        await Assert.That(Run("file:is-dir(file:create-temp-dir(''))", policy)).IsEqualTo("boolean:True");
        await Assert.That(Run("file:is-dir(file:create-temp-dir('p', '.d', 'sub'))", policy)).IsEqualTo("boolean:True");
        await Assert.That(Directory.GetDirectories(sandbox.At("sub"), "p*.d").Length).IsEqualTo(1);
        await Assert
            .That(Run("file:create-temp-dir('x') ne file:create-temp-dir('x')", policy))
            .IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("file:create-temp-file('../x')")]
    [Arguments("file:create-temp-file('a/b')")]
    [Arguments("file:create-temp-file('a', '/x')")]
    [Arguments("file:create-temp-file('a:b')")]
    [Arguments("file:create-temp-dir('a\\\\b')")]
    [Arguments("file:create-temp-dir((), 'x/')")]
    [Arguments("file:create-temp-dir('a', 'b', '..')")]
    [Arguments("file:create-temp-file('a', 'b', '../root-evil')")]
    public async Task CreateTemp_RefusesNamesThatLeaveTheDirectory(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, Extended(sandbox))).IsEqualTo(FileHarness.Denied);
        await Assert.That(Directory.GetFileSystemEntries(sandbox.Sibling).Length).IsEqualTo(1);
    }

    [Test]
    public async Task CreateTemp_NeedsAWriteRoot_AndCountsTheCreatedEntries()
    {
        using var sandbox = new FileSandbox();
        var readOnly = sandbox.ReadOnly();
        var limited = Extended(sandbox, maxCreatedEntries: 1);
        using var context = new XPathEvaluationContext { FileAccess = limited };

        await Assert
            .That(
                FileHarness.Code("file:create-temp-file()", new XPathFileAccess([sandbox.Root]).WithExtendedFunctions())
            )
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(readOnly.AllowExtendedFunctions).IsFalse();
        await Assert.That(FileHarness.Code("file:create-temp-file()", context)).IsEqualTo("none");
        await Assert
            .That(FileHarness.Code("file:create-temp-file()", context))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
    }

    [Test]
    public async Task TempDirAndListRoots_ReturnOnlyWhatTheHostConfigured()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);

        var temp = Run("file:temp-dir()", policy);
        await Assert
            .That(
                temp.Contains(
                    Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)
                        + Path.DirectorySeparatorChar
                        + "xpath-file-",
                    StringComparison.Ordinal
                )
            )
            .IsTrue();
        await Assert
            .That(
                temp.EndsWith(
                    Path.DirectorySeparatorChar + "root" + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal
                )
            )
            .IsTrue();

        var roots = Run("file:list-roots()", policy);
        await Assert.That(roots).IsEqualTo("string:" + sandbox.Root + Path.DirectorySeparatorChar);
        await Assert
            .That(Run("every $r in file:list-roots() satisfies file:is-dir($r) and file:is-absolute($r)", policy))
            .IsEqualTo("boolean:True");
    }

    [Test]
    public async Task ListRoots_NamesNoRootThatIsOnlyWritable()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess(
            [sandbox.Root],
            [sandbox.Sibling],
            baseDirectory: sandbox.Root
        ).WithExtendedFunctions();

        var roots = Run("file:list-roots()", policy);

        await Assert.That(roots.Contains("-evil", StringComparison.Ordinal)).IsFalse();
        await Assert.That(FileHarness.Code("file:temp-dir()", policy)).IsEqualTo("none");
    }

    [Test]
    [Arguments("file:descendants('.')")]
    [Arguments("file:copy('a.txt', 'c.txt')")]
    [Arguments("file:write('w.txt', 'x')")]
    [Arguments("file:list-roots()")]
    public async Task UnderXPath31_TheExtendedFunctions_AreUnknown_AndNothingIsWritten(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert
            .That(FileHarness.CodeAt(call, Extended(sandbox), NetEvolve.Schemas.XPath.Api.XPathVersion.V31))
            .IsEqualTo("XPST0017");
        await Assert.That(File.Exists(sandbox.At("c.txt"))).IsFalse();
        await Assert.That(File.Exists(sandbox.At("w.txt"))).IsFalse();
    }

    [Test]
    public async Task Descendants_ACallbackThatSwapsADirectoryForALink_CannotMakeTheWalkLeaveTheRoot()
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("sub/a"));
        FileSandbox.WriteText(sandbox.At("sub/a/x.txt"), "x");
        _ = Directory.CreateDirectory(sandbox.At("other"));
        FileSandbox.Link(sandbox.At("other/a"), sandbox.Sibling, directory: true);

        // At the directory sub/a the callback moves sub away and puts other in its place, so sub/a is the link when the walk enters it.
        const string recurse =
            "fn($d) { if (ends-with(translate($d, '\\', '/'), 'sub/a/')) then (file:move('sub', 'old'), file:move('other', 'sub'), true()) else true() }";
        var code = FileHarness.Code($"file:descendants('.', map {{ 'recurse': {recurse} }})", Extended(sandbox));

        await Assert.That(code).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "secret.txt"))).IsTrue();
    }

    [Test]
    public async Task Copy_ADestinationThatIsRefusedPartWayThrough_CreatesNothing()
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("src/link"));
        FileSandbox.WriteText(sandbox.At("src/a.txt"), "a");
        FileSandbox.WriteText(sandbox.At("src/link/x.txt"), "x");

        // The target tree already holds a link under the name of a directory of the source: the copy into it is refused as a whole.
        _ = Directory.CreateDirectory(sandbox.At("dst/src"));
        FileSandbox.Link(sandbox.At("dst/src/link"), sandbox.Sibling, directory: true);

        await Assert.That(FileHarness.Code("file:copy('src', 'dst')", Extended(sandbox))).IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(sandbox.At("dst/src/a.txt"))).IsFalse();
        await Assert.That(File.Exists(Path.Combine(sandbox.Sibling, "x.txt"))).IsFalse();
        await Assert.That(FileHarness.Code("file:copy('src', 'dst/copy')", Extended(sandbox))).IsEqualTo("none");
    }

    [Test]
    public async Task Copy_ASourceNameThatTheGuardRefuses_IsRefusedBeforeAnythingIsCreated()
    {
        using var sandbox = new FileSandbox();
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        _ = Directory.CreateDirectory(sandbox.At("src"));
        FileSandbox.WriteText(sandbox.At("src/a.txt"), "a");
        FileSandbox.WriteText(sandbox.At("src/b:c.txt"), "b");

        await Assert
            .That(FileHarness.Code("file:copy('src', 'copy')", Extended(sandbox)))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(Directory.Exists(sandbox.At("copy"))).IsFalse();
    }

    [Test]
    public async Task Copy_MergesIntoAnExistingDirectoryOfTheSameName_AndOverwritesFiles()
    {
        using var sandbox = new FileSandbox();
        var policy = Extended(sandbox);
        _ = Directory.CreateDirectory(sandbox.At("target/sub"));
        FileSandbox.WriteText(sandbox.At("target/sub/b.txt"), "old");
        FileSandbox.WriteText(sandbox.At("target/sub/keep.txt"), "keep");

        _ = Run("file:copy('sub', 'target')", policy);

        await Assert.That(FileSandbox.ReadText(sandbox.At("target/sub/b.txt"))).IsEqualTo("beta");
        await Assert.That(FileSandbox.ReadText(sandbox.At("target/sub/keep.txt"))).IsEqualTo("keep");
    }

    [Test]
    public async Task Move_OfAFileOntoAFile_ReplacesIt()
    {
        using var sandbox = new FileSandbox();
        FileSandbox.WriteText(sandbox.At("t.txt"), "old");

        _ = Run("file:move('a.txt', 't.txt')", Extended(sandbox));

        await Assert.That(FileSandbox.ReadText(sandbox.At("t.txt"))).IsEqualTo("alpha");
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsFalse();
    }

    [Test]
    public async Task Move_BetweenTwoWriteRoots_IsChargedItsSize()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess(
            [sandbox.Root, sandbox.Sibling],
            [sandbox.Root, sandbox.Sibling],
            baseDirectory: sandbox.Root,
            maxWriteBytes: 3
        ).WithExtendedFunctions();
        var target = FileHarness.Lit(Path.Combine(sandbox.Sibling, "moved.txt"));

        // "alpha" is five octets: above the write limit of three, which a move across roots (possibly volumes) is bound by.
        await Assert
            .That(FileHarness.Code($"file:move('a.txt', {target})", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("a.txt"))).IsTrue();
    }

    [Test]
    [Arguments("file:list('missing', true())", "not-found")]
    [Arguments("file:list('a.txt', true())", "no-dir")]
    [Arguments("file:size('missing', true())", "not-found")]
    [Arguments("file:move('missing', 'x')", "not-found")]
    [Arguments("file:move('sub', 'a.txt')", "exists")]
    [Arguments("file:create-temp-file('a', 'b', 'missing')", "no-dir")]
    [Arguments("file:create-temp-dir('a', 'b', 'a.txt')", "no-dir")]
    public async Task ExtendedFunctions_ReportTheErrorsOfTheModule(string call, string local)
    {
        using var sandbox = new FileSandbox();
        await Assert.That(FileHarness.Code(call, Extended(sandbox))).IsEqualTo(FileHarness.Err(local));
    }

    [Test]
    [Arguments("file:descendants('.', map { 'depth': -1 })")]
    [Arguments("file:descendants('.', map { 'depth': 'x' })")]
    [Arguments("file:descendants('.', 1)")]
    [Arguments("file:descendants('.', map { 'filter': 1 })")]
    [Arguments("file:descendants('.', map { 'recurse': 1 })")]
    public async Task Descendants_RefusesOptionsOfTheWrongType(string call)
    {
        using var sandbox = new FileSandbox();

        await Assert.That(FileHarness.Code(call, Extended(sandbox))).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Copy_OfAFileOntoADirectoryUnderItsName_IsADirectoryError()
    {
        using var sandbox = new FileSandbox();
        _ = Directory.CreateDirectory(sandbox.At("target/a.txt"));

        await Assert
            .That(FileHarness.Code("file:copy('a.txt', 'target')", Extended(sandbox)))
            .IsEqualTo(FileHarness.Err("is-dir"));
        await Assert
            .That(FileHarness.Code("file:move('a.txt', 'target')", Extended(sandbox)))
            .IsEqualTo(FileHarness.Err("is-dir"));
    }

    [Test]
    public async Task Copy_OfAFileAboveTheWriteLimit_IsRefusedBeforeAnythingIsCreated()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root], maxWriteBytes: 3).WithExtendedFunctions();

        await Assert
            .That(FileHarness.Code("file:copy('a.txt', 'c.txt')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("c.txt"))).IsFalse();
    }

    [Test]
    public async Task Copy_CountsTheOctetsAgainstTheTotalOfTheContext()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root], maxTotalWriteBytes: 8).WithExtendedFunctions();
        using var context = new XPathEvaluationContext { FileAccess = policy };

        await Assert.That(FileHarness.Code("file:copy('a.txt', 'c1.txt')", context)).IsEqualTo("none");
        await Assert
            .That(FileHarness.Code("file:copy('a.txt', 'c2.txt')", context))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("c2.txt"))).IsFalse();
    }

    [Test]
    public async Task WriteOnlyRoot_GivesTheUniformErrorForTreeFunctions()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess(
            [sandbox.Root],
            [sandbox.Sibling],
            baseDirectory: sandbox.Root
        ).WithExtendedFunctions();
        var many = Path.Combine(sandbox.Sibling, "many");
        _ = Directory.CreateDirectory(many);
        for (var i = 0; i < 4; i++)
        {
            FileSandbox.WriteText(Path.Combine(many, $"f{i}.txt"), "x");
        }

        var limited = new XPathFileAccess(
            [sandbox.Root],
            [sandbox.Sibling],
            baseDirectory: sandbox.Root,
            maxEntries: 2
        ).WithExtendedFunctions();

        await Assert
            .That(FileHarness.Code($"file:delete({FileHarness.Lit(many)}, true())", limited))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(File.Exists(Path.Combine(many, "f0.txt"))).IsTrue();
        await Assert.That(FileHarness.Code($"file:delete({FileHarness.Lit(many)}, true())", policy)).IsEqualTo("none");
        await Assert.That(Directory.Exists(many)).IsFalse();
    }

    [Test]
    public async Task Write_ToAWriteOnlyRoot_AndAppendAboveTheLimit_BehaveLikeTheTextFunctions()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess(
            [sandbox.Root],
            [sandbox.Sibling],
            baseDirectory: sandbox.Root,
            maxWriteBytes: 4
        ).WithExtendedFunctions();
        var target = FileHarness.Lit(Path.Combine(sandbox.Sibling, "w.txt"));

        await Assert
            .That(FileHarness.Code($"file:write({target}, 'abc', map {{ 'method': 'text' }})", policy))
            .IsEqualTo("none");
        await Assert
            .That(FileHarness.Code($"file:append({target}, 'de', map {{ 'method': 'text' }})", policy))
            .IsEqualTo(FileHarness.Denied);
        await Assert.That(FileSandbox.ReadText(Path.Combine(sandbox.Sibling, "w.txt"))).IsEqualTo("abc");
    }

    [Test]
    public async Task Write_WithAnEncoding_EncodesTheText()
    {
        using var sandbox = new FileSandbox();

        _ = Run("file:write('e.txt', 'ä', map { 'method': 'text', 'encoding': 'ISO-8859-1' })", Extended(sandbox));

        await Assert.That(Convert.ToHexString(FileSandbox.ReadBytes(sandbox.At("e.txt")))).IsEqualTo("E4");
    }

    [Test]
    public async Task CreateTemp_InAWriteOnlyRoot_AndWithoutAWriteRoot_BehavesAsDocumented()
    {
        using var sandbox = new FileSandbox();
        var readOnly = new XPathFileAccess([sandbox.Root]).WithExtendedFunctions();

        await Assert.That(FileHarness.Code("file:temp-dir()", readOnly)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Code("file:list-roots()", readOnly)).IsEqualTo("none");
        await Assert.That(FileHarness.Code("file:create-temp-dir()", readOnly)).IsEqualTo(FileHarness.Denied);
    }
}
