namespace NetEvolve.Schemas.Schematron.Xslt.ImportSchema;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:import-schema</c> (XSLT 3.0, "Importing Schema Components"), registered only for a build whose host supplied an importer
/// (#23). Slice 1 reads the <see langword="schema-location"/> form; an import without one, and an inline <c>xs:schema</c> child, are the
/// unsupported construct error.
/// </summary>
internal sealed class XsltImportSchemaInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "import-schema");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        if (!XsltElementReader.TryGetAttribute(context.Element, XsltSchemaImports.LocationAttribute, out _))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The xsl:import-schema declaration needs a schema-location attribute: an inline schema and a namespace-only import are not supported yet (#23).",
                context.Element
            );
            return false;
        }

        executable = new XsltImportSchemaDeclaration();
        return true;
    }
}
