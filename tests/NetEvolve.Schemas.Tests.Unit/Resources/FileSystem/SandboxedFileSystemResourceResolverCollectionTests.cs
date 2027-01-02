namespace NetEvolve.Schemas.Tests.Unit.Resources.FileSystem;

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Testing.IO;

internal sealed class SandboxedFileSystemResourceResolverCollectionTests : IDisposable
{
    private readonly TemporaryFolder _folder = new("nes-sandbox-col");
    private readonly string _workspace;
    private readonly string _root;

    public SandboxedFileSystemResourceResolverCollectionTests()
    {
        _workspace = _folder.Path;
        _root = Path.Combine(_workspace, "root");
        _ = Directory.CreateDirectory(Path.Combine(_root, "dir", "nested"));
        File.WriteAllText(Path.Combine(_root, "dir", "b.xml"), "<b/>");
        File.WriteAllText(Path.Combine(_root, "dir", "a.xml"), "<a/>");
        File.WriteAllText(Path.Combine(_root, "dir", "nested", "c.xml"), "<c/>");
        File.WriteAllText(Path.Combine(_root, "top.xml"), "<t/>");
        File.WriteAllText(Path.Combine(_workspace, "outside.xml"), "<o/>");
    }

    public void Dispose() => _folder.Dispose();

    private System.Collections.Generic.IReadOnlyList<string>? List(string reference, bool allow = true)
    {
        var request = new ResourceRequest(ResourceKind.XPathDocument, reference, baseUri: null, resolvedUri: null);
        return new SandboxedFileSystemResourceResolver(_root, allow).ResolveCollection(
            in request,
            CancellationToken.None
        );
    }

    [Test]
    public async Task ResolveCollection_ByDefault_DeniesEveryCollection(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var request = new ResourceRequest(ResourceKind.XPathDocument, "dir", baseUri: null, resolvedUri: null);
        var resolver = new SandboxedFileSystemResourceResolver(_root);

        await Assert.That(resolver.ResolveCollection(in request, cancellationToken)).IsNull();
        await Assert.That(List("dir", allow: false)).IsNull();
    }

    [Test]
    [Arguments("dir")]
    [Arguments("dir/")]
    public async Task ResolveCollection_Enabled_ListsTheDirectFilesSortedAndNotTheSubdirectories(string reference)
    {
        var members = List(reference);

        await Assert.That(members).IsNotNull();
        await Assert.That(members!.Select(m => Path.GetFileName(m)).ToArray()).IsEquivalentTo(["a.xml", "b.xml"]);
        await Assert.That(members[0].StartsWith("file:///", StringComparison.Ordinal)).IsTrue();
        await Assert.That(members[0].EndsWith("/root/dir/a.xml", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    public async Task ResolveCollection_Members_CanBeResolvedAsResources(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new SandboxedFileSystemResourceResolver(_root, allowDirectoryEnumeration: true);
        var list = new ResourceRequest(ResourceKind.XPathDocument, "dir", baseUri: null, resolvedUri: null);
        var member = resolver.ResolveCollection(in list, cancellationToken)![0];
        var request = new ResourceRequest(ResourceKind.XPathDocument, member, baseUri: null, resolvedUri: member);

        using var result = resolver.Resolve(in request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
    }

    [Test]
    [Arguments("top.xml")]
    [Arguments("missing")]
    [Arguments("../")]
    [Arguments("dir/../../")]
    [Arguments("http://example.com/dir")]
    [Arguments("file:///")]
    public async Task ResolveCollection_ForAFileAMissingDirectoryOrAnEscape_ReturnsNull(string reference) =>
        await Assert.That(List(reference)).IsNull();
}
