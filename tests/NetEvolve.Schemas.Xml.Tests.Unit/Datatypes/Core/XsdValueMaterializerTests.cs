namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Core;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Strings;
using NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Contracts.Fakes;

public class XsdValueMaterializerTests
{
    private static readonly DatatypeRegistry Registry = BuiltInDatatypes.For(XsdVersion.V11);

    [Test]
    [Arguments("boolean", "true", XsdValueKind.Boolean)]
    [Arguments("float", "1.5", XsdValueKind.Single)]
    [Arguments("double", "2.5", XsdValueKind.Double)]
    [Arguments("integer", "42", XsdValueKind.Integer)]
    [Arguments("decimal", "4.20", XsdValueKind.Decimal)]
    [Arguments("dateTime", "2024-01-02T03:04:05Z", XsdValueKind.DateTime)]
    [Arguments("duration", "P1D", XsdValueKind.Duration)]
    [Arguments("hexBinary", "0A", XsdValueKind.Binary)]
    [Arguments("string", "abc", XsdValueKind.String)]
    [Arguments("anyURI", "urn:x", XsdValueKind.String)]
    [Arguments("QName", "p:n", XsdValueKind.Text)]
    public async Task Materialize_BuiltInAtomic_YieldsKind(string type, string lexical, XsdValueKind kind)
    {
        var result = XsdValueMaterializer.Materialize(Registry.Get(type), lexical);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value.Kind).IsEqualTo(kind);
    }

    [Test]
    public async Task Materialize_Integer_HoldsTheValue()
    {
        var result = XsdValueMaterializer.Materialize(Registry.Get("long"), "-17");

        await Assert.That(result.Value.TryGetInteger(out var integer)).IsTrue();
        await Assert.That(integer.Value).IsEqualTo(new BigInteger(-17));
    }

    [Test]
    public async Task Materialize_InvalidLexical_ReturnsTheDescriptorError()
    {
        var result = XsdValueMaterializer.Materialize(Registry.Get("integer"), "4x2");

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidCharacter);
    }

    [Test]
    public async Task Materialize_ListAndUnionDescriptors_YieldLightweightValues()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));
        var union = new UnionDescriptor("u", [Registry.Get("integer"), Registry.Get("string")]);

        var l = XsdValueMaterializer.Materialize(list, "1 2 3");
        var u = XsdValueMaterializer.Materialize(union, "abc");

        await Assert.That(l.Value.TryGetList(out var items)).IsTrue();
        await Assert.That(items.ItemCount).IsEqualTo(3);
        await Assert.That(u.Value.TryGetUnion(out var member)).IsTrue();
        await Assert.That(member.MemberIndex).IsEqualTo(1);
    }

    [Test]
    public async Task Materialize_UnsupportedDescriptor_Throws()
    {
        var custom = new FakeDatatypeDescriptor(XsdVersion.V11);

        await Assert.That(() => XsdValueMaterializer.Materialize(custom, "x")).Throws<NotSupportedException>();
        await Assert.That(() => XsdValueMaterializer.Materialize(null!, "x")).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task MaterializeItem_ReturnsTheItemAtTheIndex_WithRangesRelativeToTheWholeForm()
    {
        var list = new ListDescriptor("strs", Registry.Get("token"));
        const string lexical = "  aa  bbb c ";

        var result = XsdValueMaterializer.MaterializeItem(list, lexical, 1);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value.TryGetString(out var text)).IsTrue();
        await Assert.That(text.Range).IsEqualTo(new TextRange(6, 3));
        await Assert.That(text.Range.Slice(lexical).ToString()).IsEqualTo("bbb");
    }

    [Test]
    public async Task MaterializeItem_IndexPastTheEnd_ReturnsInvalidListItem()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));

        var result = XsdValueMaterializer.MaterializeItem(list, "1 2", 2);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidListItem);
    }

    [Test]
    public async Task MaterializeItem_InvalidItem_ReportsOffsetInTheWholeForm()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));

        var result = XsdValueMaterializer.MaterializeItem(list, "1 2x", 1);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidCharacter);
        await Assert.That(result.ErrorOffset).IsGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task MaterializeItem_NegativeIndex_Throws()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));

        await Assert
            .That(() => XsdValueMaterializer.MaterializeItem(list, "1", -1))
            .Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => XsdValueMaterializer.MaterializeItem(null!, "1", 0)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task MaterializeItems_FillsTheCallerBuffer_IntoACallerBuffer()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));
        var buffer = new XsdValue[4];

        var result = XsdValueMaterializer.MaterializeItems(list, "10 20 30", buffer);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value).IsEqualTo(3);
        await Assert.That(buffer[2].TryGetInteger(out var third)).IsTrue();
        await Assert.That(third.Value).IsEqualTo(new BigInteger(30));
    }

    [Test]
    public async Task MaterializeItems_BufferTooSmall_ReturnsOverflow()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));
        var buffer = new XsdValue[2];

        var result = XsdValueMaterializer.MaterializeItems(list, "1 2 3", buffer);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.Overflow);
    }

    [Test]
    public async Task MaterializeItems_InvalidItem_ReturnsItsError()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));
        var buffer = new XsdValue[3];

        var result = XsdValueMaterializer.MaterializeItems(list, "1 q 3", buffer);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidCharacter);
    }

    [Test]
    public async Task MaterializeItems_EmptyList_ReturnsZero()
    {
        var list = new ListDescriptor("ints", Registry.Get("integer"));

        var result = XsdValueMaterializer.MaterializeItems(list, "  ", new XsdValue[1]);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value).IsEqualTo(0);
    }

    [Test]
    public async Task MaterializeMember_FirstAcceptingMemberWins()
    {
        var union = new UnionDescriptor("u", [Registry.Get("integer"), Registry.Get("double"), Registry.Get("string")]);

        var asInteger = XsdValueMaterializer.MaterializeMember(union, "7", out var integerIndex);
        var asDouble = XsdValueMaterializer.MaterializeMember(union, "7.5", out var doubleIndex);
        var asString = XsdValueMaterializer.MaterializeMember(union, "seven", out var stringIndex);

        await Assert.That(integerIndex).IsEqualTo(0);
        await Assert.That(asInteger.Value.Kind).IsEqualTo(XsdValueKind.Integer);
        await Assert.That(doubleIndex).IsEqualTo(1);
        await Assert.That(asDouble.Value.Kind).IsEqualTo(XsdValueKind.Double);
        await Assert.That(stringIndex).IsEqualTo(2);
        await Assert.That(asString.Value.Kind).IsEqualTo(XsdValueKind.String);
    }

    [Test]
    public async Task MaterializeMember_NoMemberAccepts_ReturnsNoUnionMember()
    {
        var union = new UnionDescriptor("u", [Registry.Get("integer"), Registry.Get("boolean")]);

        var result = XsdValueMaterializer.MaterializeMember(union, "x", out var index);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.NoUnionMember);
        await Assert.That(index).IsEqualTo(-1);
        await Assert
            .That(() => XsdValueMaterializer.MaterializeMember(null!, "x", out _))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task MaterializeMember_NestedListMember_YieldsAList()
    {
        var inner = new ListDescriptor("ints", Registry.Get("integer"));
        var union = new UnionDescriptor("u", [Registry.Get("boolean"), inner]);

        var result = XsdValueMaterializer.MaterializeMember(union, "1 2", out var index);

        await Assert.That(index).IsEqualTo(1);
        await Assert.That(result.Value.TryGetList(out var list)).IsTrue();
        await Assert.That(list.ItemCount).IsEqualTo(2);
    }

    [Test]
    public async Task Materialize_RepeatedCalls_DoNotAllocateForTheCommonKinds()
    {
        var integer = Registry.Get("long");
        var str = Registry.Get("string");
        var flag = Registry.Get("boolean");
        var number = Registry.Get("double");
        _ = XsdValueMaterializer.Materialize(integer, "1");
        _ = XsdValueMaterializer.Materialize(str, "a");
        _ = XsdValueMaterializer.Materialize(flag, "true");
        _ = XsdValueMaterializer.Materialize(number, "1.5");

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            _ = XsdValueMaterializer.Materialize(integer, "12345");
            _ = XsdValueMaterializer.Materialize(str, "abc");
            _ = XsdValueMaterializer.Materialize(flag, "true");
            _ = XsdValueMaterializer.Materialize(number, "1.5");
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        await Assert.That(allocated).IsEqualTo(0L);
    }
}
