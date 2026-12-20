namespace NetEvolve.Schemas.XPath.Tests.Unit.Schema;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function conversion rules (XPath 2.0, 3.1.5.1) for a parameter that declares a user-defined atomic type of a schema provider: an
/// untyped value is cast to the type, and a lexical form outside the type is an error (DEF-40, #23).
/// </summary>
public class SchemaProviderFunctionConversionTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithNamespace("ex", FakeSchemaProvider.Ns)
        .WithSchemaProvider(new FakeSchemaProvider())
        .Build();

    private static XdmSequence Convert(string type, in XdmItem item)
    {
        _ = XPathParser.TryParse($"() instance of {type}".AsSpan(), out var tree, out _);
        var syntax = ((InstanceOfExpression)tree!).Type!;
        var parameter = XPathParameterType.FromSequenceType(syntax, Statics);
        return FunctionConversion.Convert(XdmSequence.Create(item), parameter, UntypedAnnotationSource.Instance);
    }

    [Test]
    public async Task Convert_UntypedValueInsideTheType_IsCastToTheUserDefinedType()
    {
        var converted = Convert("ex:Percent", XdmItem.FromUntypedAtomic("42"));

        await Assert.That(converted.Count).IsEqualTo(1);
        await Assert.That(converted[0].TryGetUntypedAtomic(out _)).IsFalse();
        await Assert.That(converted[0].TryGetInteger(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(42);
        await Assert.That(XdmTypes.IsDerivedFrom(converted[0].TypeId, XdmTypes.Get("integer"))).IsTrue();
    }

    [Test]
    public async Task Convert_UntypedValueOutsideTheType_IsAnErrorOfTheCast()
    {
        var exception = Assert.Throws<XPathException>(() => Convert("ex:Percent", XdmItem.FromUntypedAtomic("101")));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task Convert_TypedValueOfAnotherType_StaysXPTY0004()
    {
        var exception = Assert.Throws<XPathException>(() => Convert("ex:Percent", XdmItem.FromString("42")));

        await Assert.That(exception.Diagnostic.Code).IsEqualTo("XPTY0004");
    }
}
