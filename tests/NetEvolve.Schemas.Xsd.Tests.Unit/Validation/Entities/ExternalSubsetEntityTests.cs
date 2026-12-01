namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Entities;

using System;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;

/// <summary>An entity declared in the external subset is visible to the entity listener once the reader loads that subset (#1668).</summary>
public class ExternalSubsetEntityTests
{
    private sealed class SubsetResolver : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            ResourceResult.Found(
                new ReadOnlyMemory<byte>(
                    Encoding.UTF8.GetBytes("<!NOTATION g SYSTEM \"g\"><!ENTITY pic SYSTEM \"p.gif\" NDATA g>")
                ),
                null
            );
    }

    [Test]
    public async Task Entity_DeclaredInTheExternalSubset_IsAnUnparsedEntity()
    {
        var options = XmlReaderOptions
            .Default.WithDtdProcessing(true)
            .WithBaseUri("http://example.org/doc.xml")
            .WithExternalAccess(
                DtdValidationOptions
                    .Default.WithResolver(new SubsetResolver())
                    .WithAllowExternalSubset(true)
                    .WithAllowExternalParameterEntities(true)
            );

        var issues = EntityFixture.Run(
            EntityFixture.Schema(),
            "<!DOCTYPE r SYSTEM \"ext.dtd\">\n<r><n>pic</n><n>nope</n></r>",
            new ScriptedAssessor(),
            null,
            options
        );

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Message).Contains("'nope'");
    }
}
