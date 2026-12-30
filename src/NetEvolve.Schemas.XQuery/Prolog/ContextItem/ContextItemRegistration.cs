namespace NetEvolve.Schemas.XQuery.Prolog.ContextItem;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the context item declaration: its module initializer stages the parser of <c>declare context item</c> for XQuery 3.0.</summary>
internal static class ContextItemRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder =>
            builder.Add(new ContextItemDeclarationParser(), since: XQueryVersion.V30)
        );
#pragma warning restore CA2255
}
