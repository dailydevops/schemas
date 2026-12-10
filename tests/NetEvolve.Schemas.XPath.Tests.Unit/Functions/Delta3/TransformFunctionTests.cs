namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:transform</c> (Functions and Operators 3.1, 16.6): the function hands the option map to the provider of the host slot.</summary>
public class TransformFunctionTests
{
    private static XdmSequence Options() =>
        XdmMap
            .Empty.Put(XdmItem.FromString("stylesheet-location"), XdmSequence.Create(XdmItem.FromString("a.xsl")))
            .ToSequence();

    private static XdmSequence Call(IXPathTransformProvider? provider, XdmSequence argument)
    {
        if (!Delta3Harness.TryResolve("transform", 1, out var function, XPathVersion.V31))
        {
            throw new System.InvalidOperationException("fn:transform#1 is not registered.");
        }

        using var context = new XPathEvaluationContext();
        context.Host.Transform = provider;
        return function!.Call(context, [argument]);
    }

    private static string Code(IXPathTransformProvider? provider, XdmSequence argument)
    {
        try
        {
            _ = Call(provider, argument);
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    public async Task Transform_IsRegisteredInXPath30And31()
    {
        await Assert.That(Delta3Harness.TryResolve("transform", 1, out _, XPathVersion.V30)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("transform", 1, out _, XPathVersion.V31)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("transform", 1, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("transform", 2, out _, XPathVersion.V31)).IsFalse();
    }

    [Test]
    public async Task Transform_WithoutAProvider_IsFoxt0001() =>
        await Assert.That(Code(null, Options())).IsEqualTo("FOXT0001");

    [Test]
    public async Task Transform_ArgumentIsNoMap_IsXpty0004() =>
        await Assert.That(Code(new FakeProvider(), XdmSequence.Create(XdmItem.FromString("x")))).IsEqualTo("XPTY0004");

    [Test]
    public async Task Transform_HandsTheOptionsAndTheContextToTheProvider_AndReturnsItsMap()
    {
        var provider = new FakeProvider();
        var options = Options();

        var result = Call(provider, options);

        await Assert.That(provider.Calls).IsEqualTo(1);
        await Assert.That(provider.Options.Count).IsEqualTo(1);
        await Assert.That(XdmMap.TryRead(in result, out var map)).IsTrue();
        await Assert.That(map!.TryGet(XdmItem.FromString("output"), out var output)).IsTrue();
        await Assert.That(output.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Transform_RelativeStylesheetLocation_IsResolvedAgainstTheStaticBaseUri()
    {
        var provider = new FakeProvider();
        using var context = new XPathEvaluationContext();
        context.Host.Transform = provider;

        _ = new TransformFunction(new System.Uri("http://example.com/dir/")).Call(context, [Options()]);

        var received = provider.Options;
        await Assert.That(XdmMap.TryRead(in received, out var map)).IsTrue();
        await Assert.That(map!.TryGet(XdmItem.FromString("stylesheet-location"), out var location)).IsTrue();
        await Assert.That(location[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("http://example.com/dir/a.xsl");
    }

    [Test]
    public async Task Transform_RelativeStylesheetBaseUri_IsResolvedAgainstTheStaticBaseUri()
    {
        var provider = new FakeProvider();
        using var context = new XPathEvaluationContext();
        context.Host.Transform = provider;
        var options = XdmMap
            .Empty.Put(XdmItem.FromString("stylesheet-text"), XdmSequence.Create(XdmItem.FromString("<x/>")))
            .Put(XdmItem.FromString("stylesheet-base-uri"), XdmSequence.Create(XdmItem.FromString("t/include.xsl")))
            .ToSequence();

        _ = new TransformFunction(new System.Uri("http://example.com/dir/")).Call(context, [options]);

        var received = provider.Options;
        await Assert.That(XdmMap.TryRead(in received, out var map)).IsTrue();
        await Assert.That(map!.TryGet(XdmItem.FromString("stylesheet-base-uri"), out var baseUri)).IsTrue();
        await Assert.That(baseUri[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("http://example.com/dir/t/include.xsl");
    }

    [Test]
    public async Task Transform_ProviderReturnsNoMap_IsFoxt0003() =>
        await Assert.That(Code(new FakeProvider { ReturnsMap = false }, Options())).IsEqualTo("FOXT0003");

    private static XdmItem Named(XPathFunction function, int arity) =>
        XdmItem.FromFunction(new NamedFunction(function, NamedFunction.SignatureOf(function, arity), default));

    private static XdmSequence WithPostProcess(XdmItem value) =>
        XdmMap
            .Empty.Put(XdmItem.FromString("stylesheet-location"), XdmSequence.Create(XdmItem.FromString("a.xsl")))
            .Put(XdmItem.FromString("post-process"), XdmSequence.Create(value))
            .ToSequence();

    [Test]
    public async Task Transform_PostProcess_ReplacesEachResultValueWithTheFunctionResult()
    {
        _ = Delta3Harness.TryResolve("concat", 2, out var concat, XPathVersion.V31);

        var result = Call(new FakeProvider(), WithPostProcess(Named(concat!, 2)));

        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(XdmItem.FromString("output"), out var output);
        _ = output[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("outputx");
    }

    [Test]
    public async Task Transform_PostProcess_IsNoTwoArgumentFunction_IsFoxt0002()
    {
        _ = Delta3Harness.TryResolve("string-length", 1, out var length, XPathVersion.V31);

        await Assert.That(Code(new FakeProvider(), WithPostProcess(Named(length!, 1)))).IsEqualTo("FOXT0002");
        await Assert.That(Code(new FakeProvider(), WithPostProcess(XdmItem.FromString("f")))).IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task HostSlots_Clear_EmptiesTheTransformSlot()
    {
        using var context = new XPathEvaluationContext();
        context.Host.Transform = new FakeProvider();

        context.Host.Clear();

        await Assert.That(context.Host.Transform).IsNull();
    }

    private sealed class FakeProvider : IXPathTransformProvider
    {
        internal int Calls { get; private set; }

        internal XdmSequence Options { get; private set; }

        internal bool ReturnsMap { get; init; } = true;

        public XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context)
        {
            Calls++;
            Options = options;
            return ReturnsMap
                ? XdmMap
                    .Empty.Put(XdmItem.FromString("output"), XdmSequence.Create(XdmItem.FromString("x")))
                    .ToSequence()
                : XdmSequence.Create(XdmItem.FromString("no map"));
        }
    }
}
