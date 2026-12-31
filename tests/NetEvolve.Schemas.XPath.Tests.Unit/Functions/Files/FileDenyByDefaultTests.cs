namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Without an explicit opt-in of the host, no function of the EXPath File Module reads, writes, lists, or reveals anything about the file system.</summary>
public class FileDenyByDefaultTests
{
    private const string Absolute = "'/does/not/matter.txt'";

    public static IEnumerable<Func<string>> EveryFunction()
    {
        // One call per function of the module, whatever its arity.
        string[] calls =
        [
            "file:exists('a.txt')",
            "file:is-dir('sub')",
            "file:is-file('a.txt')",
            "file:is-absolute('a.txt')",
            "file:last-modified('a.txt')",
            "file:size('a.txt')",
            "file:append('a.txt', 'x')",
            "file:append-binary('a.txt', xs:base64Binary('AA=='))",
            "file:append-text('a.txt', 'x')",
            "file:append-text-lines('a.txt', 'x')",
            "file:copy('a.txt', 'c.txt')",
            "file:create-dir('d')",
            "file:create-temp-dir()",
            "file:create-temp-file()",
            "file:delete('a.txt')",
            "file:list('.')",
            "file:list-roots()",
            "file:move('a.txt', 'c.txt')",
            "file:read-binary('a.txt')",
            "file:read-text('a.txt')",
            "file:read-text-lines('a.txt')",
            "file:write('a.txt', 'x')",
            "file:write-binary('a.txt', xs:base64Binary('AA=='))",
            "file:write-text('a.txt', 'x')",
            "file:write-text-lines('a.txt', 'x')",
            "file:name('a.txt')",
            "file:parent('sub/a.txt')",
            "file:children('.')",
            "file:descendants('.')",
            "file:path-to-native('a.txt')",
            "file:path-to-uri('a.txt')",
            "file:resolve-path('a.txt')",
            "file:dir-separator()",
            "file:line-separator()",
            "file:path-separator()",
            "file:temp-dir()",
            "file:base-dir()",
            "file:current-dir()",
        ];
        foreach (var call in calls)
        {
            yield return () => call;
        }
    }

    [Test]
    [MethodDataSource(nameof(EveryFunction))]
    public async Task EveryFunction_WithoutPolicy_IsDenied(string call) =>
        await Assert.That(FileHarness.Code(call, access: null)).IsEqualTo(FileHarness.Denied);

    [Test]
    [MethodDataSource(nameof(EveryFunction))]
    public async Task EveryFunction_DenialRevealsNoPath(string call)
    {
        var message = FileHarness.Message(call, access: null);

        await Assert.That(message).DoesNotContain(Path.GetTempPath());
        await Assert.That(message).DoesNotContain("a.txt");
    }

    [Test]
    public async Task EvaluationContext_StartsWithoutFileAccess()
    {
        using var context = new XPathEvaluationContext();

        await Assert.That(context.FileAccess).IsNull();
    }

    [Test]
    public async Task EvaluationContext_Reset_KeepsTheHostPolicy()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();
        using var context = new XPathEvaluationContext { FileAccess = policy };

        context.Reset();

        await Assert.That(context.FileAccess).IsSameReferenceAs(policy);
    }

    [Test]
    public async Task ExistsOnAnAbsolutePath_WithoutPolicy_DoesNotAnswerFalse() =>
        await Assert.That(FileHarness.Code($"file:exists({Absolute})", access: null)).IsEqualTo(FileHarness.Denied);

    [Test]
    public async Task Policy_WithoutAnyRoot_IsRefused()
    {
        _ = await Assert.That(() => new XPathFileAccess([])).Throws<ArgumentException>();
        _ = await Assert.That(() => new XPathFileAccess([], [])).Throws<ArgumentException>();
        _ = await Assert.That(() => new XPathFileAccess([" "])).Throws<ArgumentException>();
        _ = await Assert.That(() => new XPathFileAccess(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Policy_WithANonPositiveLimit_IsRefused()
    {
        using var sandbox = new FileSandbox();

        _ = await Assert
            .That(() => new XPathFileAccess([sandbox.Root], maxReadBytes: 0))
            .Throws<ArgumentOutOfRangeException>();
        _ = await Assert
            .That(() => new XPathFileAccess([sandbox.Root], maxWriteBytes: 0))
            .Throws<ArgumentOutOfRangeException>();
        _ = await Assert
            .That(() => new XPathFileAccess([sandbox.Root], maxEntries: 0))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Policy_ABaseDirectoryOutsideTheRoots_IsRefused()
    {
        using var sandbox = new FileSandbox();

        _ = await Assert
            .That(() => new XPathFileAccess([sandbox.Root], baseDirectory: sandbox.Sibling))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task Policy_CopiesItsRoots()
    {
        using var sandbox = new FileSandbox();
        var roots = new List<string> { sandbox.Root };
        var policy = new XPathFileAccess(roots);

        roots.Add(sandbox.Sibling);

        await Assert.That(policy.ReadRoots.Count).IsEqualTo(1);
        await Assert
            .That(
                FileHarness.Code($"file:exists({FileHarness.Lit(Path.Combine(sandbox.Sibling, "secret.txt"))})", policy)
            )
            .IsEqualTo(FileHarness.Denied);
    }
}
