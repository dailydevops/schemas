namespace NetEvolve.Schemas.XPath.Functions.SchemaValidation;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function item that <c>fn:xsd-validator</c> returns: it validates one document or element node against the assembled schema and returns the
/// map with the fields <c>is-valid</c>, <c>typed-node</c>, and <c>error-details</c> of <c>fn:validation-result-record</c>; the empty sequence gives the empty
/// sequence. It holds the assembled schema and two flags only, so it is safe to share.
/// </summary>
internal sealed class XsdValidationFunction : XdmFunction
{
    private static readonly FunctionSignature Shape = new(
        [DeclaredResultTypes.Bind("(document-node(*) | element() | attribute())?")],
        DeclaredResultTypes.Bind("map(*)?")
    );

    private readonly IXPathAssembledSchema _schema;
    private readonly bool _typedNode;
    private readonly bool _errorDetails;

    internal XsdValidationFunction(IXPathAssembledSchema schema, bool typedNode, bool errorDetails)
        : base(null, Shape)
    {
        _schema = schema;
        _typedNode = typedNode;
        _errorDetails = errorDetails;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The argument is no document or element or attribute node (XPTY0004), or an attribute node (FODC0009).</exception>
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        var argument = arguments[0];
        if (argument.IsEmpty)
        {
            return XdmSequence.Empty;
        }

        if (argument.Count != 1 || !argument[0].TryGetNode(out var node))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        switch (node.Kind)
        {
            case XdmNodeKind.Document:
            case XdmNodeKind.Element:
                break;
            case XdmNodeKind.Attribute:
                // The validator assesses documents and elements; attribute nodes are tracked separately.
                throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
            default:
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        context.CancellationToken.ThrowIfCancellationRequested();
        var outcome = _schema.Validate(node.Node, context.CancellationToken);

        var typed = XdmSequence.Empty;
        if (_typedNode && outcome.IsValid && outcome.Typed is { } validated)
        {
            ValidatedTreeAnnotationSource.Register(validated);
            typed = XdmSequence.Create(XdmItem.FromNode(new XPathNode(outcome.TypedRoot)));
        }

        var details = XdmSequence.Empty;
        if (_errorDetails && !outcome.IsValid)
        {
            var maps = new XdmItem[outcome.Issues.Count];
            for (var i = 0; i < maps.Length; i++)
            {
                maps[i] = XdmItem.FromFunction(Detail(outcome.Issues[i]));
            }

            details = XdmSequence.Create(maps);
        }

        return XdmMap
            .Empty.Put(Key("is-valid"), XdmSequence.Create(XdmItem.FromBoolean(outcome.IsValid)))
            .Put(Key("typed-node"), typed)
            .Put(Key("error-details"), details)
            .ToSequence();
    }

    private static XdmMap Detail(XPathXsdIssue issue)
    {
        var map = XdmMap.Empty.Put(Key("message"), Text(issue.Message));
        if (issue.Rule is { } rule)
        {
            map = map.Put(Key("rule"), Text(rule));
        }

        var location = XdmMap.Empty;
        if (issue.SystemId is { } systemId)
        {
            location = location.Put(Key("system-id"), XdmSequence.Create(XdmItem.FromAnyUri(systemId)));
        }

        if (issue.Line > 0)
        {
            location = location
                .Put(Key("line-number"), XdmSequence.Create(XdmItem.FromInteger(issue.Line)))
                .Put(Key("column-number"), XdmSequence.Create(XdmItem.FromInteger(issue.Column)));
        }

        return location.Entries().Length == 0 ? map : map.Put(Key("location"), location.ToSequence());
    }

    private static XdmItem Key(string name) => XdmItem.FromString(name);

    private static XdmSequence Text(string value) => XdmSequence.Create(XdmItem.FromString(value));
}
