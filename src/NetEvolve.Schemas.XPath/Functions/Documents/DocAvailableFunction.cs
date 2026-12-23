namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:doc-available($uri as xs:string?) as xs:boolean</c> (Functions and Operators 1.0, 15.5.5): whether <c>fn:doc</c> with the same
/// argument returns a document node, which it does for a resource that loads and is pooled for the later <c>fn:doc</c>. The empty
/// sequence gives <see langword="false"/>, and so does every condition for which <c>fn:doc</c> raises FODC0002 or FODC0005.
/// </summary>
/// <remarks>
/// A reference that is no URI reference or has a fragment identifier gives <see langword="false"/> and raises no error: the QT3 case
/// K2-SeqDocAvailableFunc-1a expects it, and the cases of the specification erratum FO.E26 accept it.
/// </remarks>
internal sealed class DocAvailableFunction : DocumentFunction
{
    /// <summary>Initializes a new instance of the <see cref="DocAvailableFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    /// <param name="options">The reader options, <see langword="null"/> for the secure defaults.</param>
    public DocAvailableFunction(StaticBase staticBaseUri = default, XmlReaderOptions? options = null)
        : base("doc-available", 1, 1, [OptionalString], staticBaseUri, options) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        var status = argument.IsEmpty ? DocumentStatus.Unavailable : TryLoad(invocation.Context, Text(argument), out _);
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(status == DocumentStatus.Loaded));
        return XPathEvaluationStatus.Ok;
    }
}
