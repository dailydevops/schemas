namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System;
using NetEvolve.Schemas.Xml.Model.Loading;

public class PsviTreeSubtreeTests
{
    private const string Wrapped = "<w><root a=\"3\" c=\"z\"><u>7</u><d/></root></w>";

    private static XsdAnnotatedResult RunSubtree(XsdPsviLevel level)
    {
        var validator = SchemaValidator
            .ForXsd()
            .AddSchema(PsviFixture.Schema.AsMemory(), "file:///s.xsd")
            .WithPsviLevel(level)
            .Build();
        var tree = XmlDocumentLoader.Load(Wrapped.AsSpan(), null, new Uri("file:///i.xml"));
        var root = tree.Document.FirstChild.FirstChild;
        return validator.ValidateTree(tree, root);
    }

    [Test]
    public async Task Full_Subtree_HasDeclarationsDefaultsAndTheSubtreeRootAsContext()
    {
        var result = RunSubtree(XsdPsviLevel.Full);

        var root = PsviFixture.Node(result, "root");
        await Assert.That(PsviFixture.Element(result, "root").Declaration).IsNotNull();
        await Assert.That(PsviFixture.Element(result, "u").MemberType).IsNotNull();
        await Assert.That(PsviFixture.Element(result, "d").SchemaDefault).IsEqualTo("dv");
        await Assert.That(PsviFixture.Attribute(result, "root", "b").SchemaDefault).IsEqualTo("x");
        await Assert.That(PsviFixture.Element(result, "u").ValidationContext == root).IsTrue();
        await Assert.That(PsviFixture.Element(result, "u").SchemaErrorCodes).IsEmpty();
    }

    [Test]
    public async Task Basic_Subtree_HasNoPsviProperties()
    {
        var result = RunSubtree(XsdPsviLevel.Basic);

        var u = PsviFixture.Element(result, "u");
        await Assert.That(u.Declaration).IsNull();
        await Assert.That(u.MemberType).IsNull();
        await Assert.That(u.ValidationContext.IsEmpty).IsTrue();
        await Assert.That(u.SchemaInformation).IsEmpty();
    }
}
