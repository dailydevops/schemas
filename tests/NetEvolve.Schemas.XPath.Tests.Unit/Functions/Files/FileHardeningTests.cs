namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Files;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>Confinement, budget, and disclosure guarantees of the file module that go beyond the plain path checks.</summary>
public class FileHardeningTests
{
    [Test]
    public async Task Root_InAnotherSpelling_IsReplacedByTheConfiguredSpelling()
    {
        Skip.Unless(OperatingSystem.IsWindows(), "Roots are matched ignoring case on Windows only.");
        using var sandbox = new FileSandbox();
        var other = FileHarness.Lit(Path.Combine(sandbox.Root.ToUpperInvariant(), "a.txt"));
        var policy = new XPathFileAccess([sandbox.Root], baseDirectory: sandbox.Root.ToUpperInvariant());

        await Assert.That(FileHarness.Run($"file:path-to-native({other})", policy)).Contains(sandbox.At("a.txt"));
        await Assert.That(FileHarness.Run("file:base-dir()", policy)).Contains(sandbox.Root);
    }

    [Test]
    public async Task TextLines_AboveTheLimit_AreRefusedWhileTheyAreCollected()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadWrite(maxWriteBytes: 8);

        // The strict encoding would fail on the last line; the limit has to stop the collection before that.
        await Assert
            .That(FileHarness.Code("file:write-text-lines('n.txt', ('abcd', 'efgh', 'é'), 'US-ASCII')", policy))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(File.Exists(sandbox.At("n.txt"))).IsFalse();
    }

    [Test]
    public async Task TextLines_ObserveCancellationAndTheWorkBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var sandbox = new FileSandbox();
        const string Call = "file:write-text-lines('n.txt', for $i in 1 to 600 return 'x')";

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        using var context = new XPathEvaluationContext
        {
            FileAccess = sandbox.ReadWrite(),
            CancellationToken = cancelled.Token,
        };
        _ = await Assert.That(() => FileHarness.Run(Call, context)).Throws<OperationCanceledException>();

        using var budgeted = new XPathEvaluationContext
        {
            FileAccess = sandbox.ReadWrite(),
            WorkBudget = new XPathWorkBudget(900),
        };
        _ = await Assert.That(() => FileHarness.Run(Call, budgeted)).Throws<XPathException>();
        await Assert.That(File.Exists(sandbox.At("n.txt"))).IsFalse();
    }

    [Test]
    public async Task TotalWrittenBytes_AreCappedPerContext()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root], maxTotalWriteBytes: 10);
        using var context = new XPathEvaluationContext { FileAccess = policy };

        _ = FileHarness.Run("file:write-text('n.txt', '123456')", context);
        await Assert
            .That(FileHarness.Code("file:write-text('n.txt', '123456')", context))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert
            .That(FileHarness.Code("file:write-binary('n.txt', xs:hexBinary('0000000000'), 0)", context))
            .IsEqualTo(FileHarness.Err("limit-exceeded"));
        await Assert.That(FileSandbox.ReadText(sandbox.At("n.txt"))).IsEqualTo("123456");

        context.Reset();
        context.FileAccess = policy;
        await Assert.That(FileHarness.Code("file:write-text('n.txt', '123456')", context)).IsEqualTo("none");
    }

    [Test]
    public async Task CreatedEntries_AreCappedPerContext()
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root], maxCreatedEntries: 2);
        using var context = new XPathEvaluationContext { FileAccess = policy };
        var limit = FileHarness.Err("limit-exceeded");

        // Three missing levels are refused as a whole.
        await Assert.That(FileHarness.Code("file:create-dir('x/y/z')", context)).IsEqualTo(limit);
        await Assert.That(Directory.Exists(sandbox.At("x"))).IsFalse();

        _ = FileHarness.Run("file:create-dir('x'), file:write-text('f', ''), file:delete('f')", context);
        await Assert.That(FileHarness.Code("file:write-text('g', '')", context)).IsEqualTo(limit);
        await Assert.That(FileHarness.Code("file:create-dir('y')", context)).IsEqualTo(limit);
        await Assert.That(FileHarness.Code("file:write-text('a.txt', 'kept')", context)).IsEqualTo("none");
    }

    [Test]
    public async Task NewCaps_HaveFiniteDefaults_AndRefuseValuesBelowOne()
    {
        using var sandbox = new FileSandbox();
        var policy = sandbox.ReadOnly();

        await Assert.That(policy.MaxTotalWriteBytes).IsEqualTo(16_777_216L);
        await Assert.That(policy.MaxCreatedEntries).IsEqualTo(1_000);
        _ = await Assert
            .That(() => new XPathFileAccess([sandbox.Root], maxTotalWriteBytes: 0))
            .Throws<ArgumentOutOfRangeException>();
        _ = await Assert
            .That(() => new XPathFileAccess([sandbox.Root], maxCreatedEntries: 0))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments("C:x.txt")]
    [Arguments("C:")]
    [Arguments("\\a.txt")]
    [Arguments("/a.txt")]
    public async Task RootedButNotFullyQualifiedPaths_AreDenied(string path)
    {
        Skip.Unless(OperatingSystem.IsWindows(), "Only Windows has rooted paths that are not fully qualified.");
        using var sandbox = new FileSandbox();
        var literal = FileHarness.Lit(path ?? string.Empty);

        await Assert
            .That(FileHarness.Code($"file:resolve-path({literal})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:resolve-path({literal}, file:base-dir())", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
        await Assert
            .That(FileHarness.Code($"file:exists({literal})", sandbox.ReadOnly()))
            .IsEqualTo(FileHarness.Denied);
    }

    [Test]
    public async Task DirectoryThatIsARootInAnotherSpelling_IsNotDeleted()
    {
        using var sandbox = new FileSandbox();
        var nested = sandbox.At("LongDirectoryName");
        _ = Directory.CreateDirectory(nested);
        var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root, sandbox.At("longdirectoryname")]);

        await Assert.That(FileHarness.Code("file:delete('LongDirectoryName')", policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(Directory.Exists(nested)).IsTrue();
    }

    [Test]
    public async Task DirectoryThatARootLinksTo_IsNotDeleted()
    {
        using var sandbox = new FileSandbox();
        var real = sandbox.At("real");
        var alias = sandbox.Root + "-alias";
        _ = Directory.CreateDirectory(real);
        FileSandbox.Link(alias, real, directory: true);
        try
        {
            var policy = new XPathFileAccess([sandbox.Root], [sandbox.Root, alias]);

            await Assert.That(FileHarness.Code("file:delete('real')", policy)).IsEqualTo(FileHarness.Denied);
            await Assert.That(Directory.Exists(real)).IsTrue();
        }
        finally
        {
            Directory.Delete(alias);
        }
    }

    [Test]
    [Arguments("file:write-text('sub', 'x')")]
    [Arguments("file:write-text('missing/f', 'x')")]
    [Arguments("file:create-dir('a.txt')")]
    [Arguments("file:delete('sub')")]
    [Arguments("file:append-text('a.txt', '1234')")]
    [Arguments("file:write-binary('a.txt', xs:hexBinary('00'), 99)")]
    [Arguments("file:write-binary('a.txt', xs:hexBinary(''), 0)")]
    public async Task WriteOnlyRoot_RevealsNothingAboutItsContent(string call)
    {
        using var sandbox = new FileSandbox();
        var policy = new XPathFileAccess([], [sandbox.Root], maxWriteBytes: 8);

        await Assert.That(FileHarness.Code(call, policy)).IsEqualTo(FileHarness.Denied);
        await Assert.That(FileHarness.Message(call, policy)).Contains("the write is not possible.");
    }

    [Test]
    public async Task HandleThatLeadsOutsideTheRoot_IsRefused()
    {
        Skip.Unless(OperatingSystem.IsWindows() || OperatingSystem.IsLinux(), "No handle path on this platform.");
        using var sandbox = new FileSandbox();
        FileSandbox.Link(sandbox.At("out"), sandbox.Sibling, directory: true);

        using var inside = File.OpenRead(sandbox.At("a.txt"));
        HandlePath.Verify(inside, sandbox.Root);
        using var outside = File.OpenRead(sandbox.At(Path.Combine("out", "secret.txt")));
        _ = await Assert.That(() => HandlePath.Verify(outside, sandbox.Root)).Throws<XPathException>();
    }

    [Test]
    public async Task HandleBelowARootThatIsALink_IsAccepted()
    {
        using var sandbox = new FileSandbox();
        var alias = sandbox.Root + "-alias";
        FileSandbox.Link(alias, sandbox.Root, directory: true);
        try
        {
            var policy = new XPathFileAccess([alias], [alias]);

            await Assert
                .That(FileHarness.Run("file:write-text('n.txt', 'x'), file:read-text('n.txt')", policy))
                .Contains("x");
        }
        finally
        {
            Directory.Delete(alias);
        }
    }
}
