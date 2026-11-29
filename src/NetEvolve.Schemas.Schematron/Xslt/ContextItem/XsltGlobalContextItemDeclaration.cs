namespace NetEvolve.Schemas.Schematron.Xslt.ContextItem;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The compiled form of an <c>xsl:global-context-item</c> declaration: the type that the validated document must match, or
/// <see langword="null"/> when nothing is checked (use="absent" or no <see langword="as"/> type). It does nothing when
/// executed; the module compiler keeps it in the tables and the run calls <see cref="TryMatch"/>.
/// </summary>
internal sealed class XsltGlobalContextItemDeclaration : XsltExecutable
{
    private readonly XsltSequenceType? _type;
    private readonly DocumentLocation _location;

    internal XsltGlobalContextItemDeclaration(XsltSequenceType? type, DocumentLocation location)
    {
        _type = type;
        _location = location;
    }

    /// <summary>Checks the validated document against the declared type.</summary>
    /// <param name="document">The document node of the validated instance.</param>
    /// <param name="problem">The type error (XTTE3090) when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the document matches or nothing is declared.</returns>
    internal bool TryMatch(in XPathNode document, out SchematronProblem problem)
    {
        problem = default;
        if (_type is null)
        {
            return true;
        }

        var value = XdmSequence.Create(XdmItem.FromNode(in document));
        if (_type.Matches(in value))
        {
            return true;
        }

        problem = new SchematronProblem(
            SchematronDiagnosticCodes.EvaluationFailed,
            $"The validated document does not match the type '{_type.Text}' of xsl:global-context-item (XTTE3090).",
            _location,
            "XTTE3090"
        );
        return false;
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
