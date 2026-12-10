namespace NetEvolve.Schemas.Xsd.Tests.Unit.SimpleTypes.Definitions;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Tests.Unit.Fakes;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Ids;

public class SimpleTypeDefinitionListenerFlagsTests
{
    [Test]
    [Arguments("string", false, false)]
    [Arguments("integer", false, false)]
    [Arguments("ID", true, false)]
    [Arguments("IDREF", true, false)]
    [Arguments("IDREFS", true, false)]
    [Arguments("NOTATION", true, false)]
    [Arguments("ENTITY", false, true)]
    [Arguments("ENTITIES", false, true)]
    public async Task BuiltIn_FlagsFollowTheOwnName(string name, bool id, bool entity)
    {
        var type = SchemaFixture.Simple(name);

        await Assert.That(type.MayCarryId).IsEqualTo(id);
        await Assert.That(type.MayCarryEntity).IsEqualTo(entity);
    }

    [Test]
    public async Task Name_OfAnotherNamespace_CarriesNothing()
    {
        var type = SimpleTypeDefinition.FromDatatype(
            new XPathQName("urn:other", "ID"),
            SchemaFixture.Where,
            new FakeDatatype("ID", DatatypeVariety.Atomic, [])
        );

        await Assert.That(type.MayCarryId).IsFalse();
        await Assert.That(type.MayCarryEntity).IsFalse();
    }

    [Test]
    public async Task Restriction_OfAnIdOrEntityType_InheritsTheFlag_AndOfAStringDoesNot()
    {
        var schema = new SchemaFixture();

        var ofId = IdFixture.Restriction(IdFixture.Restriction(SchemaFixture.Simple("ID"), schema), schema);
        var ofEntity = IdFixture.Restriction(SchemaFixture.Simple("ENTITY"), schema);
        var ofString = IdFixture.Restriction(SchemaFixture.Simple("string"), schema);

        await Assert.That(ofId.MayCarryId).IsTrue();
        await Assert.That(ofId.MayCarryEntity).IsFalse();
        await Assert.That(ofEntity.MayCarryEntity).IsTrue();
        await Assert.That(ofEntity.MayCarryId).IsFalse();
        await Assert.That(ofString.MayCarryId).IsFalse();
        await Assert.That(ofString.MayCarryEntity).IsFalse();
    }

    [Test]
    public async Task List_OfAnIdOrEntityItem_CarriesTheFlag_AndARestrictionOfTheListKeepsIt()
    {
        var schema = new SchemaFixture();

        var ofId = IdFixture.ListOf(SchemaFixture.Simple("IDREF"), schema);
        var ofEntity = IdFixture.ListOf(SchemaFixture.Simple("ENTITY"), schema);
        var ofString = IdFixture.ListOf(SchemaFixture.Simple("string"), schema);
        var restricted = IdFixture.Restriction(ofId, schema);

        await Assert.That(ofId.MayCarryId).IsTrue();
        await Assert.That(ofId.MayCarryEntity).IsFalse();
        await Assert.That(ofEntity.MayCarryEntity).IsTrue();
        await Assert.That(ofEntity.MayCarryId).IsFalse();
        await Assert.That(ofString.MayCarryId).IsFalse();
        await Assert.That(ofString.MayCarryEntity).IsFalse();
        await Assert.That(restricted.MayCarryId).IsTrue();
    }

    [Test]
    public async Task Union_WithAnIdOrEntityMember_CarriesTheFlag_AndOneWithoutDoesNot()
    {
        var schema = new SchemaFixture();
        var text = SchemaFixture.Simple("string");

        var withId = IdFixture.UnionOf(schema, text, IdFixture.ListOf(SchemaFixture.Simple("IDREF"), schema));
        var withEntity = IdFixture.UnionOf(schema, text, SchemaFixture.Simple("ENTITY"));
        var without = IdFixture.UnionOf(schema, text, SchemaFixture.Simple("integer"));

        await Assert.That(withId.MayCarryId).IsTrue();
        await Assert.That(withId.MayCarryEntity).IsFalse();
        await Assert.That(withEntity.MayCarryEntity).IsTrue();
        await Assert.That(withEntity.MayCarryId).IsFalse();
        await Assert.That(without.MayCarryId).IsFalse();
        await Assert.That(without.MayCarryEntity).IsFalse();
    }
}
