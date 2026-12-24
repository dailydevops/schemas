namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the prolog setters and the option declaration: its module initializer stages their parsers.</summary>
internal static class SetterRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder =>
        {
            builder.Add(new SetterDeclarationParser());
            builder.Add(new OptionDeclarationParser());
        });
#pragma warning restore CA2255
}
