namespace NetEvolve.Schemas.XPath.Tests.Unit.Context;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class StaticContextSeamTests
{
    private static readonly XPathQName Variable = new(string.Empty, "v");

    [Test]
    public async Task DefaultFunctionNamespace_Default_IsTheFunctionNamespace()
    {
        await Assert
            .That(XPathStaticContext.Default.DefaultFunctionNamespace)
            .IsEqualTo("http://www.w3.org/2005/xpath-functions");
    }

    [Test]
    public async Task WithDefaultFunctionNamespace_SurvivesToBuilder()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithDefaultFunctionNamespace("urn:f").Build();

        await Assert.That(context.DefaultFunctionNamespace).IsEqualTo("urn:f");
        await Assert.That(context.ToBuilder().Build().DefaultFunctionNamespace).IsEqualTo("urn:f");
    }

    [Test]
    public async Task Compile_UnprefixedCallUnderAnotherDefaultFunctionNamespace_ResolvesThereAndNotInFn()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V30)
            .WithDefaultFunctionNamespace("urn:f")
            .Build();

        var result = HostSeamFixture.Compile(HostSeamFixture.Parse("count((1, 2))"), context);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task Compile_PrefixedFnCallUnderAnotherDefaultFunctionNamespace_StillResolves()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V30)
            .WithDefaultFunctionNamespace("urn:f")
            .Build();

        var result = HostSeamFixture.Compile(HostSeamFixture.Parse("fn:count((1, 2))"), context);

        await Assert.That(HostSeamFixture.Run(result)).IsEqualTo("2");
    }

    [Test]
    public async Task WithVariable_HostSlotAndDeclaredType_KeepsBoth()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithVariable(Variable, 3, "xs:integer*").Build();

        await Assert.That(context.TryGetHostSlot(Variable, out var slot)).IsTrue();
        await Assert.That(slot).IsEqualTo(3);
        await Assert.That(context.TryGetVariableType(Variable, out var declared)).IsTrue();
        await Assert.That(declared).IsEqualTo("xs:integer*");
        await Assert.That(context.ToBuilder().Build().TryGetHostSlot(Variable, out _)).IsTrue();
    }

    [Test]
    public async Task WithVariable_HostSlotAndDeclaredType_TypesTheReferenceUnderStaticTyping()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVariable(Variable, 0, "xs:string")
            .WithStaticTyping()
            .Build();

        var result = HostSeamFixture.Compile(HostSeamFixture.Parse("$v + 1"), context);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task WithVariable_DeclaredTypeOverload_ReplacesAHostSlotOfTheSameName()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVariable(Variable, 2, "xs:string")
            .WithVariable(Variable, "xs:integer")
            .Build();

        await Assert.That(context.TryGetHostSlot(Variable, out _)).IsFalse();
    }
}
