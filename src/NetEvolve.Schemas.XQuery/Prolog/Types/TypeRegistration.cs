namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Prolog.Types.Records;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The feature file of the type declarations: its module initializer stages the parsers of <c>declare type</c> and <c>declare record</c> for XQuery 4.0.</summary>
internal static class TypeRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrologDeclarationParsers.Stage(static builder =>
        {
            builder.Add(new TypeDeclarationParser(), since: XQueryVersion.V40);
            builder.Add(new RecordDeclarationParser(), since: XQueryVersion.V40);
        });
#pragma warning restore CA2255
}
