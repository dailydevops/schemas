namespace NetEvolve.Schemas.Schematron.Xslt.NamespaceAliases;

using System.Runtime.InteropServices;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:namespace-alias</c> (XSLT 2.0 section 11.1.4): a top-level declaration with the required attributes
/// <c>stylesheet-prefix</c> and <c>result-prefix</c>, each a prefix or <c>#default</c> that is bound in scope of the declaration
/// (XTSE0812). The declarations are merged with the import precedence into the <see cref="XsltNamespaceAliasTable"/>, which the
/// compile of the literal result elements reads.
/// </summary>
internal sealed class XsltNamespaceAliasInstruction : IXsltInstruction
{
    private const string UnboundConstraint = "XTSE0812";
    private const string DefaultToken = "#default";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "namespace-alias");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        if (!TryRead(context.Element, out var declaration, out var failure))
        {
            XsltProblems.Report(context.Problems, failure.Code, failure.Message, context.Element, failure.Constraint);
            return false;
        }

        executable = declaration;
        return true;
    }

    /// <summary>Reads the declaration; the table of the stylesheet reads it the same way and leaves the report to the compile.</summary>
    /// <param name="element">The <c>xsl:namespace-alias</c> element.</param>
    /// <param name="declaration">The declaration when the result is <see langword="true"/>.</param>
    /// <param name="failure">The first problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when both attributes are valid.</returns>
    internal static bool TryRead(XPathNode element, out XsltNamespaceAliasDeclaration declaration, out Failure failure)
    {
        declaration = null!;
        if (
            !TryReadPrefix(element, "stylesheet-prefix", out var stylesheetUri, out _, out failure)
            || !TryReadPrefix(element, "result-prefix", out var resultUri, out var resultPrefix, out failure)
        )
        {
            return false;
        }

        declaration = new XsltNamespaceAliasDeclaration(stylesheetUri, resultPrefix, resultUri);
        return true;
    }

    private static bool TryReadPrefix(
        XPathNode element,
        string attribute,
        out string uri,
        out string prefix,
        out Failure failure
    )
    {
        uri = string.Empty;
        prefix = string.Empty;
        failure = default;
        if (!XsltElementReader.TryGetAttribute(element, attribute, out var value))
        {
            failure = new Failure(
                SchematronDiagnosticCodes.AttributeMissing,
                $"The xsl:namespace-alias element has no {attribute} attribute.",
                null
            );
            return false;
        }

        var isDefault = string.Equals(value, DefaultToken, StringComparison.Ordinal);
        prefix = isDefault ? string.Empty : value;
        if (
            (!isDefault && !(XsltElementReader.TryParseQName(value, out var parsed, out _) && parsed is null))
            || !XsltElementReader.TryResolvePrefix(element, prefix, out uri)
            || uri.Length == 0
        )
        {
            failure = new Failure(
                SchematronDiagnosticCodes.AttributeInvalid,
                isDefault
                    ? $"The value #default of {attribute} needs a default namespace."
                    : $"The prefix '{value}' of {attribute} is not bound to a namespace.",
                UnboundConstraint
            );
            return false;
        }

        return true;
    }

    /// <summary>A problem of the declaration, reported by the compile.</summary>
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct Failure
    {
        internal Failure(DiagnosticCode code, string message, string? constraint)
        {
            Code = code;
            Message = message;
            Constraint = constraint;
        }

        /// <summary>Gets the diagnostic code.</summary>
        internal DiagnosticCode Code { get; }

        /// <summary>Gets the message.</summary>
        internal string Message { get; }

        /// <summary>Gets the XSLT error code, or <see langword="null"/>.</summary>
        internal string? Constraint { get; }
    }
}
