namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:map-to-element($map as map(*)?, $options as map(*)? := {}) as element()?</c> (Functions and Operators 4.0): the inverse of
/// <c>fn:element-to-map</c>.
/// </summary>
/// <remarks>
/// <para>
/// A key of the form <c>prefix:local</c> is resolved in the namespaces of the static context; the registry binds a copy that holds them
/// when it resolves the call, and the one in the default catalog knows the prefix <c>xml</c> only.
/// </para>
/// <para>
/// The layout <c>xml</c> parses its string like <c>fn:parse-xml</c> with the default options: no external resource is read, whatever the
/// host allows. A string that cannot be parsed is FOJS0009.
/// </para>
/// </remarks>
internal sealed class MapToElementFunction : Delta4Function
{
    private readonly INamespaceContext _namespaces;

    /// <summary>Initializes a new instance of the <see cref="MapToElementFunction"/> class without a static context.</summary>
    public MapToElementFunction()
        : this(NoNamespaceContext.Instance) { }

    /// <summary>Initializes a new instance of the <see cref="MapToElementFunction"/> class.</summary>
    /// <param name="namespaces">The namespaces that resolve a prefix of a key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="namespaces"/> is <see langword="null"/>.</exception>
    public MapToElementFunction(INamespaceContext namespaces)
        : base(
            "map-to-element",
            1,
            2,
            [
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
            ]
        )
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        _namespaces = namespaces;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">An argument or option is invalid (XPTY0004), or the map does not fit its layout (FOJS0009).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = ElementMapOptions.Read(invocation.Arguments.Length > 1 ? invocation.Arguments[1] : default);
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        if (!XdmMap.TryRead(in argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var context = invocation.Context;
        using var sink = new NodeConstructionSink(
            new SpanInterningNameTable(100_000),
            NodeConstructionOptions.Default,
            context,
            context.Limits.MaxSequenceSize
        );
        try
        {
            new MapElementBuilder(options, _namespaces, context, sink).Build(map!);
            invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(sink.Complete())));
        }
        catch (NodeConstructionException failure)
        {
            throw failure.Code switch
            {
                NodeConstructionException.WorkBudgetExceeded => XPathLimitErrors.WorkBudget(
                    context.WorkBudget?.Limit ?? 0
                ),
                NodeConstructionException.NodeCountExceeded => XPathLimitErrors.SequenceSize(
                    context.Limits.MaxSequenceSize,
                    default
                ),
                _ => MapElementBuilder.Failure(),
            };
        }

        return XPathEvaluationStatus.Ok;
    }
}
