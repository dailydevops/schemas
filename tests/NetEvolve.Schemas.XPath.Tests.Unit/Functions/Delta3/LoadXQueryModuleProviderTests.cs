namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:load-xquery-module</c> (Functions and Operators 3.1, 16.3.1) through the provider seam of the evaluation context: the stub checks the arguments and the types of
/// the options, then asks the provider; without one the function is denied with FOQM0006. The synthetic provider stands in for the XQuery package.
/// </summary>
public class LoadXQueryModuleProviderTests
{
    private sealed class RecordingProvider : IXQueryModuleProvider
    {
        public List<(
            string Uri,
            XsdDecimal? Version,
            string[] Hints,
            bool HasContextItem,
            int Variables
        )> Calls { get; } = [];

        public XdmMap Load(XPathEvaluationContext context, in XQueryModuleLoad request)
        {
            Calls.Add(
                (
                    request.ModuleUri,
                    request.MinimumVersion,
                    request.LocationHints,
                    request.ContextItem is not null,
                    request.Variables.Count
                )
            );
            return XdmMap.Empty.Put(XdmItem.FromString("variables"), XdmMap.Empty.ToSequence());
        }
    }

    private static XdmSequence Text(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmItem Key(string name) => XdmItem.FromString(name);

    private static XdmItem QNameKey(string ns, string local) =>
        XdmItem.FromQName(new XdmQName(new XsdQName(ns, local), null));

    [Test]
    [Arguments(XPathVersion.V31, null)]
    [Arguments(XPathVersion.V40, "load-xquery-module-record")]
    public async Task Result_IsLabeledWithItsRecord_FromXPath40(XPathVersion version, string? record)
    {
        _ = Delta3Harness.TryResolve("load-xquery-module", 1, out var function, version);
        using var context = new XPathEvaluationContext { ModuleProvider = new RecordingProvider() };

        var value = function!.Call(context, [Text("urn:synthetic:m")]);

        await Assert.That(XdmMap.TryRead(in value, out var map)).IsTrue();
        await Assert.That(map!.Label?.Name.LocalName).IsEqualTo(record);
    }

    private static (XdmSequence Value, string Code) Call(RecordingProvider? provider, params XdmSequence[] arguments)
    {
        _ = Delta3Harness.TryResolve("load-xquery-module", arguments.Length, out var function, XPathVersion.V31);
        using var context = new XPathEvaluationContext { ModuleProvider = provider };
        try
        {
            return (function!.Call(context, arguments), string.Empty);
        }
        catch (XPathException failure)
        {
            return (default, failure.Diagnostic.Code.ToString());
        }
    }

    [Test]
    public async Task Provider_GetsTheModuleUriAndReturnsItsMap()
    {
        var provider = new RecordingProvider();

        var (value, code) = Call(provider, Text("urn:synthetic:m"));

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(XdmMap.TryRead(in value, out var map)).IsTrue();
        await Assert.That(map!.Count).IsEqualTo(1);
        await Assert.That(provider.Calls.Count).IsEqualTo(1);
        await Assert.That(provider.Calls[0].Uri).IsEqualTo("urn:synthetic:m");
        await Assert.That(provider.Calls[0].Hints.Length).IsEqualTo(0);
    }

    [Test]
    public async Task Provider_GetsTheOptionsConvertedToTheirTypes()
    {
        var provider = new RecordingProvider();
        var options = XdmMap
            .Empty.Put(Key("xquery-version"), XdmSequence.Create(XdmItem.FromInteger(3)))
            .Put(Key("location-hints"), XdmSequence.Create([XdmItem.FromString("a.xq"), XdmItem.FromAnyUri("b.xq")]))
            .Put(Key("context-item"), XdmSequence.Create(XdmItem.FromString("ctx")))
            .Put(Key("variables"), XdmMap.Empty.Put(QNameKey("urn:synthetic:m", "v"), Text("x")).ToSequence())
            .Put(Key("vendor-options"), XdmMap.Empty.ToSequence())
            .Put(Key("ignored"), Text("whatever"));

        var (_, code) = Call(provider, Text("urn:synthetic:m"), options.ToSequence());

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(provider.Calls[0].Version).IsEqualTo(new XsdDecimal(3, 0));
        await Assert.That(provider.Calls[0].Hints).IsEquivalentTo(["a.xq", "b.xq"]);
        await Assert.That(provider.Calls[0].HasContextItem).IsTrue();
        await Assert.That(provider.Calls[0].Variables).IsEqualTo(1);
    }

    [Test]
    public async Task Provider_OptionNamesMatchAsStringsWhateverTheTypeOfTheKey()
    {
        var provider = new RecordingProvider();
        var options = XdmMap.Empty.Put(
            XdmItem.FromUntypedAtomic("xquery-version"),
            XdmSequence.Create(XdmItem.FromInteger(1))
        );

        var (_, code) = Call(provider, Text("urn:synthetic:m"), options.ToSequence());

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(provider.Calls[0].Version).IsEqualTo(new XsdDecimal(1, 0));
    }

    [Test]
    public async Task Provider_IsNotAskedWhenAnOptionHasTheWrongType()
    {
        var provider = new RecordingProvider();
        var options = XdmMap.Empty.Put(Key("xquery-version"), Text("3.1"));

        var (_, code) = Call(provider, Text("urn:synthetic:m"), options.ToSequence());

        await Assert.That(code).IsEqualTo("XPTY0004");
        await Assert.That(provider.Calls.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Provider_IsNotAskedForAnEmptyModuleUri()
    {
        var provider = new RecordingProvider();

        var (_, code) = Call(provider, Text(string.Empty));

        await Assert.That(code).IsEqualTo("FOQM0001");
        await Assert.That(provider.Calls.Count).IsEqualTo(0);
    }

    [Test]
    public async Task WithoutAProvider_TheFunctionIsDenied()
    {
        var (_, code) = Call(null, Text("urn:synthetic:m"), XdmMap.Empty.ToSequence());

        await Assert.That(code).IsEqualTo("FOQM0006");
    }

    [Test]
    public async Task Provider_BelongsToTheContextItWasSetOn()
    {
        var provider = new RecordingProvider();
        _ = Call(provider, Text("urn:synthetic:m"));

        var (_, code) = Call(null, Text("urn:synthetic:m"));

        await Assert.That(code).IsEqualTo("FOQM0006");
    }
}
