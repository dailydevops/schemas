namespace NetEvolve.Schemas.XQuery.Modules;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the module imports: its module initializer stages the parser of <c>import module</c>.</summary>
internal static class ModuleRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder => builder.Add(new ModuleImportParser()));
#pragma warning restore CA2255
}
