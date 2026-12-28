namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the decimal format declaration: its module initializer stages the parser for XQuery 3.0 and later.</summary>
internal static class DecimalFormatRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder =>
            builder.Add(new DecimalFormatDeclarationParser(), since: XQueryVersion.V30)
        );
#pragma warning restore CA2255
}
