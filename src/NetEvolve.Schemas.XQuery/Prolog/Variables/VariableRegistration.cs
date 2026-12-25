namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the variable declarations: its module initializer stages the parser of <c>declare variable</c>.</summary>
internal static class VariableRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder => builder.Add(new VariableDeclarationParser()));
#pragma warning restore CA2255
}
