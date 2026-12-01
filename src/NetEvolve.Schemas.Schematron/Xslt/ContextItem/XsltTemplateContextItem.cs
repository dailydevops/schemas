namespace NetEvolve.Schemas.Schematron.Xslt.ContextItem;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The compiled <c>xsl:context-item</c> of a named template (XSLT 3.0 section 10.3.1): the use and the type that the context item of
/// a call must match. It is checked when the template is called.
/// </summary>
internal sealed class XsltTemplateContextItem
{
    private readonly XsltSequenceType? _type;
    private readonly DocumentLocation _location;

    internal XsltTemplateContextItem(XsltContextItemUse use, XsltSequenceType? type, DocumentLocation location)
    {
        Use = use;
        _type = type;
        _location = location;
    }

    /// <summary>Gets the use.</summary>
    internal XsltContextItemUse Use { get; }

    /// <summary>Checks the focus of a call.</summary>
    /// <param name="focus">The focus of the caller.</param>
    /// <param name="template">The template name for messages.</param>
    /// <param name="problem">The type error (XTTE3090) when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the call may proceed.</returns>
    internal bool TryCheck(in QueryFocus focus, string template, out SchematronProblem problem)
    {
        problem = default;
        if (Use == XsltContextItemUse.Absent)
        {
            return true;
        }

        string? text = null;
        if (focus.Item.Kind == XdmItemKind.None)
        {
            if (Use == XsltContextItemUse.Required)
            {
                text = $"The template '{template}' requires a context item, but the context item of the call is absent";
            }
        }
        else if (_type is not null)
        {
            var value = XdmSequence.Create(focus.Item);
            if (!_type.Matches(in value))
            {
                text =
                    $"The context item of the call does not match the type '{_type.Text}' of xsl:context-item in the template '{template}'";
            }
        }

        if (text is null)
        {
            return true;
        }

        problem = new SchematronProblem(
            SchematronDiagnosticCodes.EvaluationFailed,
            $"{text} (XTTE3090).",
            _location,
            "XTTE3090"
        );
        return false;
    }
}
