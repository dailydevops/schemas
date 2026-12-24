namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the namespace declarations: its module initializer stages the parser of <c>declare namespace</c> and of the default namespace declarations.</summary>
internal static class NamespaceRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder =>
            builder.Add(new NamespaceDeclarationParser())
        );
#pragma warning restore CA2255
}
