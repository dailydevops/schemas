namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Tree;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xsd.Validation.Tree;

public class TreeEntityTests
{
    private const string EntitySchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="r">
            <xs:complexType>
              <xs:attribute name="ent" type="xs:ENTITY"/>
              <xs:attribute name="ents" type="xs:ENTITIES"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private static XmlDocumentTree Tree(string? ent, string? ents, bool withDeclarations)
    {
        using var builder = new XmlTreeBuilder(documentUri: new Uri(TreeFixture.InstanceId));
        if (withDeclarations)
        {
            builder.AddUnparsedEntity(new XmlUnparsedEntity("pic", "pic.gif", null, "gif"));
            builder.AddNotation(new XmlNotation("gif", "image/gif", null));
            builder.AddParsedEntityName("text");
        }

        builder.StartDocument(default);
        builder.StartElement(builder.Names.Intern(string.Empty, "r", string.Empty), default);
        if (ent is not null)
        {
            builder.Attribute(builder.Names.Intern(string.Empty, "ent", string.Empty), ent);
        }

        if (ents is not null)
        {
            builder.Attribute(builder.Names.Intern(string.Empty, "ents", string.Empty), ents);
        }

        builder.EndAttributes();
        builder.EndElement(builder.Names.Intern(string.Empty, "r", string.Empty));
        builder.EndDocument();
        return builder.Complete();
    }

    private static XsdAnnotatedResult Run(XmlDocumentTree tree, CancellationToken cancellationToken) =>
        TreeFixture.Streaming(EntitySchema).ValidateTree(tree, cancellationToken);

    [Test]
    public async Task ValidateTree_UnparsedEntityNames_AreValid(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Run(Tree("pic", "pic pic", true), cancellationToken);

        await Assert.That(result.Result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateTree_UndeclaredName_IsReported(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Run(Tree("nope", null, true), cancellationToken);

        await Assert.That(result.Result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Result.Issues[0].Message).Contains("no unparsed entity has this name");
    }

    [Test]
    public async Task ValidateTree_ParsedEntityName_IsReportedAsParsed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Run(Tree(null, "pic text", true), cancellationToken);

        await Assert.That(result.Result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Result.Issues[0].Message).Contains("names a parsed entity");
    }

    [Test]
    public async Task ValidateTree_WithoutDeclarations_ReportsTheMissingDeclaration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Run(Tree("pic", null, false), cancellationToken);

        await Assert.That(result.Result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Result.Issues[0].Message).Contains("no document type declaration");
    }
}
