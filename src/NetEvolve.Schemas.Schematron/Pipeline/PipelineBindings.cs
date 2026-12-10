namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Common;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dates;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dynamic;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Math;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Regexp;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Sets;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Strings;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The bindings of a build: the bindings of the registry, with the functions that XSLT 2.0 adds to XPath 2.0 (<c>current</c>,
/// <c>system-property</c>, <c>function-available</c>, and the functions the XPath package opens to an XSLT host, such as
/// <c>format-number</c> and <c>generate-id</c>) for the names of the XSLT family.
/// </summary>
/// <remarks>
/// The layering rule keeps the XSLT library out of reach of a binding, so the composition hands the functions in. The stylesheet functions of a schema are added per schema by <see cref="XsltDeclarations.WithSignatures"/>. The key slot is assigned per run, so <c>key</c> works in rules (#776). The regex groups of <c>xsl:analyze-string</c> reach <c>regex-group</c> through the run (#1087).
/// </remarks>
internal static class PipelineBindings
{
    /// <summary>Gets the registry of a build.</summary>
    internal static QueryBindingRegistry Registry { get; } = QueryBindingRegistry.Create(Extend);

    /// <summary>Gets the xslt3 binding of fn:transform, which reads every expression as XPath 3.1; the registered xslt3 binding keeps the XPath 2.0 contract of a schema.</summary>
    internal static IQueryBinding Transform { get; } =
        new XPathQueryBinding("xslt3", allowsXsltInstructions: true, extension: Extend, version: XPathVersion.V31);

    private static XPathStaticContext Extend(
        IQueryBinding binding,
        XPathStaticContext statics,
        out XPathHostRequirements activeHost
    )
    {
        if (!binding.AllowsXsltInstructions)
        {
            activeHost = XPathEngine.AllSlots;
            return statics;
        }

        var functions = new XsltFunctionScope(binding, statics);
        activeHost = functions.ActiveHost;
        // The binding exslt adds the function libraries of the EXSLT modules, each under its own namespace (#68).
        return string.Equals(binding.Name, "exslt", StringComparison.Ordinal)
            ? functions
                .StaticContext.ToBuilder()
                .WithLibrary(ExsltCommon.Create())
                .WithLibrary(ExsltDates.Create())
                .WithLibrary(ExsltDynamic.Create())
                .WithLibrary(ExsltMath.Create())
                .WithLibrary(ExsltRegexp.Create())
                .WithLibrary(ExsltSets.Create())
                .WithLibrary(ExsltStrings.Create())
                .Build()
            : functions.StaticContext;
    }
}
