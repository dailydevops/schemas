namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The content of the built-in rule of <c>on-no-match="shallow-copy"</c> (XSLT 3.0 section 6.6.1): inside the copy of the context
/// element, it applies the templates of the current mode to the attributes and children of the element.
/// </summary>
internal sealed class XsltBuiltInContentExecutable : XsltExecutable
{
    private readonly XsltTemplateCaller _caller;
    private readonly XsltTemplateArgument[] _arguments;
    private readonly DocumentLocation _location;

    internal XsltBuiltInContentExecutable(
        XsltTemplateCaller caller,
        XsltTemplateArgument[] arguments,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(arguments);

        _caller = caller;
        _arguments = arguments;
        _location = location;
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return frame.Focus.Item.TryGetNode(out var node)
            ? _caller.TryApplyToContent(frame, sink, in node, _arguments, _location, attributes: true)
            : QueryStatus.Ok;
    }
}
