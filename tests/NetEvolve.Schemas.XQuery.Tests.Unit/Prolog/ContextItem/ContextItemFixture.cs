namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.ContextItem;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Compiles and runs a query at the XQuery 3.0 level with an optional host context item and optional host variables.</summary>
internal static class ContextItemFixture
{
    public static (string Value, string Code) Run30(
        string query,
        XdmItem? hostItem = null,
        NetEvolve.Schemas.XQuery.Modules.IXQueryModuleResolver? resolver = null,
        params (string Name, XdmSequence Value)[] externals
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V30);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            Bind(context, hostItem, externals);
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    public static void Bind(
        XPathEvaluationContext context,
        XdmItem? hostItem,
        (string Name, XdmSequence Value)[] externals
    )
    {
        if (hostItem is { } item)
        {
            context.SetContextItem(item);
        }

        foreach (var (name, value) in externals)
        {
            context.Variables.Set(new XPathQName(string.Empty, name), value);
        }
    }

    public static XdmSequence Integer(long value) => XdmSequence.Create(XdmItem.FromInteger(value));
}
