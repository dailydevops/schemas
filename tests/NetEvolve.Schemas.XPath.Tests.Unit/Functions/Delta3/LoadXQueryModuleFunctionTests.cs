namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:load-xquery-module</c> (Functions and Operators 3.1, 14.8.2): the package has no XQuery processor, so the function validates its arguments and raises FOQM0006.</summary>
public class LoadXQueryModuleFunctionTests
{
    private static string Code(params XdmSequence[] arguments)
    {
        if (!Delta3Harness.TryResolve("load-xquery-module", arguments.Length, out var function, XPathVersion.V31))
        {
            return "unregistered";
        }

        try
        {
            using var context = new XPathEvaluationContext();
            _ = function!.Call(context, arguments);
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    private static XdmSequence Uri(string value) => XdmSequence.Create(XdmItem.FromString(value));

    [Test]
    public async Task LoadXQueryModule_IsRegisteredInXPath31Only_WithOneAndTwoArguments()
    {
        await Assert.That(Delta3Harness.TryResolve("load-xquery-module", 1, out _, XPathVersion.V31)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("load-xquery-module", 2, out _, XPathVersion.V31)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("load-xquery-module", 1, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("load-xquery-module", 3, out _, XPathVersion.V31)).IsFalse();
    }

    [Test]
    public async Task LoadXQueryModule_EmptyModuleUri_IsFoqm0001() =>
        await Assert.That(Code(Uri(""))).IsEqualTo("FOQM0001");

    [Test]
    public async Task LoadXQueryModule_EmptyModuleUriWithOptions_IsFoqm0001() =>
        await Assert.That(Code(Uri(""), XdmMap.Empty.ToSequence())).IsEqualTo("FOQM0001");

    [Test]
    public async Task LoadXQueryModule_WithoutAnXQueryProcessor_IsFoqm0006() =>
        await Assert.That(Code(Uri("http://example.com/module"))).IsEqualTo("FOQM0006");

    [Test]
    public async Task LoadXQueryModule_WithOptions_WithoutAnXQueryProcessor_IsFoqm0006() =>
        await Assert.That(Code(Uri("http://example.com/module"), XdmMap.Empty.ToSequence())).IsEqualTo("FOQM0006");

    [Test]
    public async Task LoadXQueryModule_OptionsIsNoMap_IsXpty0004() =>
        await Assert.That(Code(Uri("http://example.com/module"), Uri("x"))).IsEqualTo("XPTY0004");
}
