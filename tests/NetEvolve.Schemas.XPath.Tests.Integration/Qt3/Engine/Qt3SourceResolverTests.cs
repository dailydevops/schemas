namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>The resolver of the environment sources and resources: absolute and relative URIs, text and document requests.</summary>
public class Qt3SourceResolverTests
{
    [Test]
    public async Task Resolve_TextRequestForAResourceUri_ReturnsTheFileBytes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var directory = new TempDirectory();
        var file = Path.Combine(directory.Path, "text.txt");
        await File.WriteAllTextAsync(file, "hello", cancellationToken);
        var resolver = new Qt3SourceResolver([], [new Qt3Resource(file, "http://example.com/text.txt")], null);
        var request = new ResourceRequest(
            ResourceKind.XPathText,
            "http://example.com/text.txt",
            null,
            "http://example.com/text.txt"
        );

        var result = resolver.Resolve(request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
        await Assert.That(System.Text.Encoding.UTF8.GetString(result.Content.ToArray())).IsEqualTo("hello");
    }

    [Test]
    public async Task Resolve_RelativeResourceUri_IsResolvedAgainstTheStaticBaseUri(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var directory = new TempDirectory();
        var file = Path.Combine(directory.Path, "text.txt");
        await File.WriteAllTextAsync(file, "hello", cancellationToken);
        var resolver = new Qt3SourceResolver([], [new Qt3Resource(file, "sub/text.txt")], "http://example.com/base/");
        var request = new ResourceRequest(
            ResourceKind.XPathText,
            "sub/text.txt",
            "http://example.com/base/",
            "http://example.com/base/sub/text.txt"
        );

        var result = resolver.Resolve(request, cancellationToken);

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.Found);
    }

    [Test]
    public async Task Resolve_UnknownUri_IsNotFound(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resolver = new Qt3SourceResolver([], [], null);

        var result = resolver.Resolve(
            new ResourceRequest(
                ResourceKind.XPathText,
                "http://example.com/none.txt",
                null,
                "http://example.com/none.txt"
            ),
            cancellationToken
        );

        await Assert.That(result.Status).IsEqualTo(ResourceStatus.NotFound);
    }

    [Test]
    public async Task ResolveCollection_DirectoryUnderTheRoot_ListsTheXmlFilesInOrdinalOrder(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var directory = new TempDirectory();
        var sub = Directory.CreateDirectory(Path.Combine(directory.Path, "col")).FullName;
        await File.WriteAllTextAsync(Path.Combine(sub, "b.xml"), "<b/>", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(sub, "a.xml"), "<a/>", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(sub, "skip.txt"), "x", cancellationToken);
        var resolver = new Qt3SourceResolver([], [], null, directory.Path);
        var uri = new Uri(sub + Path.DirectorySeparatorChar).AbsoluteUri;

        var members = resolver.ResolveCollection(
            new ResourceRequest(ResourceKind.XPathDocument, uri, null, uri),
            cancellationToken
        );

        await Assert.That(members).IsNotNull();
        await Assert
            .That(members!.Select(m => Path.GetFileName(new Uri(m).LocalPath)))
            .IsEquivalentTo(["a.xml", "b.xml"]);
        await Assert
            .That(
                resolver
                    .Resolve(
                        new ResourceRequest(ResourceKind.XPathDocument, members![0], null, members[0]),
                        cancellationToken
                    )
                    .Status
            )
            .IsEqualTo(ResourceStatus.Found);
    }

    [Test]
    public async Task ResolveCollection_DirectoryOutsideTheRootOrNoRoot_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var directory = new TempDirectory();
        using var other = new TempDirectory();
        var uri = new Uri(other.Path + Path.DirectorySeparatorChar).AbsoluteUri;
        var request = new ResourceRequest(ResourceKind.XPathDocument, uri, null, uri);

        await Assert
            .That(new Qt3SourceResolver([], [], null, directory.Path).ResolveCollection(request, cancellationToken))
            .IsNull();
        await Assert.That(new Qt3SourceResolver([], [], null).ResolveCollection(request, cancellationToken)).IsNull();
    }
}
