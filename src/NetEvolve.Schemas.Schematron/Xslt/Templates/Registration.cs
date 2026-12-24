namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;

/// <summary>
/// The registration file of the named template instructions: its module initializer stages <see cref="Register"/> into the shared
/// catalog (design #150 EP-10, option A), so no shared list names the folder. The folder registers <c>xsl:template</c> (a declaration),
/// <c>xsl:call-template</c>, <c>xsl:apply-templates</c>, and <c>xsl:apply-imports</c>, and <c>xsl:next-match</c> (instructions), <c>xsl:mode</c> (a declaration), and <c>xsl:with-param</c> (a structural child of <c>xsl:call-template</c>).
/// </summary>
/// <remarks>
/// The <c>xsl:param</c> of a template is read by the template itself, so the entry of <c>xsl:param</c> keeps its positions.
/// </remarks>
internal static class Registration
{
    // Decision (#150, maintainer approval of 2026-11-17, point 2): the Schematron package registers its instruction folders through a
    // module initializer as the XPath package does (#123, AP8), so CA2255 is suppressed once per registration file (EP-10, option A).
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => XsltRegistryCatalog.Shared.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the instructions of the folder.</summary>
    /// <param name="builder">The registry builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A name is already registered.</exception>
    internal static void Register(XsltRegistryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new XsltTemplateInstruction());
        builder.Add(new XsltCallTemplateInstruction());
        builder.Add(new XsltApplyTemplatesInstruction());
        builder.Add(new XsltApplyImportsInstruction());
        builder.Add(new XsltApplyImportsInstruction(nextMatch: true));
        builder.Add(new XsltModeInstruction());
        builder.Add(new XsltWithParamInstruction());
        builder.AddSynthetic(XsltSyntheticElement.NamedTemplateCall, new XsltNamedTemplateCallInstruction());
    }
}
