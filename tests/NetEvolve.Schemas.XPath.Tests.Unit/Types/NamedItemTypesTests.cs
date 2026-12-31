namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The expansion of the names of named item types (XPath 4.0, in-scope named item types), against a table that a host would supply.</summary>
public class NamedItemTypesTests
{
    private const string Uri = "urn:test";

    private static ItemType Parse(string text)
    {
        _ = XPathParser.TryParse($"() instance of {text}", XPathVersion.V40, out var tree, out _);
        return ((InstanceOfExpression)tree!).Type.ItemType!;
    }

    private static XPathStaticContext Context(Table table) =>
        XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("t", Uri)
            .WithVersion(XPathVersion.V40)
            .WithNamedItemTypes(table)
            .Build();

    private sealed class Table(Dictionary<XPathQName, string> definitions) : IXPathNamedItemTypes
    {
        public bool TryGet(XPathQName name, out ItemType itemType, out XPathStaticContext declaration)
        {
            if (definitions.TryGetValue(name, out var text))
            {
                itemType = Parse(text);
                declaration = Context(this);
                return true;
            }

            itemType = null!;
            declaration = null!;
            return false;
        }
    }

    [Test]
    [Arguments("t:color")]
    [Arguments("Q{urn:test}color")]
    [Arguments("(t:color)")]
    public async Task Expand_NameOfADeclaredType_IsItsDefinition(string text)
    {
        var table = new Table(new() { [new(Uri, "color")] = "enum('red')" });
        var context = Context(table);

        var expanded = NamedItemTypes.Expand(Parse(text), context, out _);

        await Assert.That(expanded).IsTypeOf<EnumerationType>();
    }

    [Test]
    public async Task Expand_NameThatIsDefinedByAnotherName_FollowsTheChain()
    {
        var table = new Table(new() { [new(Uri, "a")] = "t:b", [new(Uri, "b")] = "xs:string" });

        var expanded = NamedItemTypes.Expand(Parse("t:a"), Context(table), out _);

        await Assert.That(expanded).IsTypeOf<AtomicType>();
        await Assert.That(((AtomicType)expanded!).Name.LocalName).IsEqualTo("string");
    }

    [Test]
    public async Task Expand_UnprefixedName_IsLookedUpInTheDefaultTypeNamespace()
    {
        var table = new Table(new() { [new(string.Empty, "color")] = "enum('red')" });

        var expanded = NamedItemTypes.Expand(Parse("color"), Context(table), out _);

        await Assert.That(expanded).IsTypeOf<EnumerationType>();
    }

    [Test]
    public async Task Expand_UnknownName_ReturnsTheItemTypeAsItIs()
    {
        var table = new Table([]);
        var item = Parse("t:nothing");

        await Assert.That(NamedItemTypes.Expand(item, Context(table), out _)).IsSameReferenceAs(item);
    }

    [Test]
    public async Task Expand_UnboundPrefix_ReturnsTheItemTypeAsItIs()
    {
        var table = new Table(new() { [new(Uri, "color")] = "enum('red')" });
        var item = Parse("nope:color");

        await Assert.That(NamedItemTypes.Expand(item, Context(table), out _)).IsSameReferenceAs(item);
    }

    [Test]
    public async Task Expand_ContextWithoutATable_ReturnsTheItemTypeAsItIs()
    {
        var item = Parse("t:color");
        var context = XPathStaticContext.Default.ToBuilder().WithNamespace("t", Uri).Build();

        await Assert.That(NamedItemTypes.Expand(item, context, out _)).IsSameReferenceAs(item);
    }

    [Test]
    public async Task Expand_NullItemType_ReturnsNull() =>
        await Assert.That(NamedItemTypes.Expand(null, XPathStaticContext.Default, out _)).IsNull();

    [Test]
    public async Task Expand_RecursiveTable_StopsAtTheBound()
    {
        var table = new Table(new() { [new(Uri, "a")] = "t:a" });

        var expanded = NamedItemTypes.Expand(Parse("t:a"), Context(table), out _);

        await Assert.That(expanded).IsTypeOf<AtomicType>();
    }

    [Test]
    [Arguments("t:color", "red")]
    [Arguments("(t:shade | xs:integer)", "red")]
    public async Task Coerce_UntypedValueToANamedChoiceOrEnumeration_ConvertsToTheString(string text, string value)
    {
        var table = new Table(new() { [new(Uri, "color")] = "enum('red', 'green')", [new(Uri, "shade")] = "t:color" });
        var context = Context(table);
        var item = Parse(text);
        var plan = CoercionPlan.Create(new SequenceType(item.Location, item, Occurrence.ExactlyOne), context);

        var result = plan.Coerce(
            XdmSequence.Create(XdmItem.FromUntypedAtomic(value)),
            UntypedAnnotationSource.Instance,
            limits: null
        );

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result[0].TypeId == XdmTypeId.XsString).IsTrue();
    }

    [Test]
    public async Task Coerce_UntypedValueOutsideANamedEnumeration_FailsWithXPTY0004()
    {
        var table = new Table(new() { [new(Uri, "color")] = "enum('red', 'green')" });
        var context = Context(table);
        var item = Parse("t:color");
        var plan = CoercionPlan.Create(new SequenceType(item.Location, item, Occurrence.ExactlyOne), context);

        var failure = Assert.Throws<XPathException>(() =>
            plan.Coerce(
                XdmSequence.Create(XdmItem.FromUntypedAtomic("blue")),
                UntypedAnnotationSource.Instance,
                limits: null
            )
        );

        await Assert.That(failure.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPTY0004);
    }
}
