namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the function declarations: its module initializer stages the parser of <c>declare function</c>.</summary>
internal static class FunctionRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder => builder.Add(new FunctionDeclarationParser()));
#pragma warning restore CA2255
}
