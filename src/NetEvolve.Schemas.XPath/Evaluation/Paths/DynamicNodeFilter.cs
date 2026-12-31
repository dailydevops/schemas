namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An XPath 4.0 dynamic node test <c>{ E }</c>. <c>E</c> is evaluated once per run of the step with an absent focus and atomized; a node of the
/// principal node kind of the axis passes when its node name or its local name is equal to one of the items under <c>fn:atomic-equal</c>.
/// </summary>
internal sealed class DynamicNodeFilter : StepNodeFilter
{
    private readonly ExecutableNode? _content;
    private readonly XdmNodeKind _principal;

    /// <summary>Initializes a new instance of the <see cref="DynamicNodeFilter"/> class.</summary>
    /// <param name="content">The expression, <see langword="null"/> for <c>{}</c>.</param>
    /// <param name="axis">The axis of the step, which decides the principal node kind.</param>
    public DynamicNodeFilter(ExecutableNode? content, Axis axis)
    {
        _content = content;
        _principal = axis switch
        {
            Axis.Attribute => XdmNodeKind.Attribute,
            Axis.Namespace => XdmNodeKind.Namespace,
            _ => XdmNodeKind.Element,
        };
    }

    /// <inheritdoc />
    public override StepFilterRun Begin(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_content is null)
        {
            return new Run(_principal, XdmSequence.Empty);
        }

        // Absent focus: a reference to the context item, the position, or the size raises XPDY0002.
        var previous = context.Focus;
        context.RestoreFocus(default);
        try
        {
            var value = _content.Evaluate(context);
            return new Run(_principal, XPathAtomization.Atomize(value, context.Annotations));
        }
        finally
        {
            context.RestoreFocus(previous);
        }
    }

    // fn:atomic-equal of a name item and a node name: an xs:QName equals the node name (namespace and local part), and an xs:string,
    // xs:untypedAtomic, or xs:anyURI equals the local name by codepoints; the other types are never equal to either, so they select nothing.
    private sealed class Run : StepFilterRun
    {
        private readonly XdmNodeKind _principal;
        private readonly List<string> _locals = [];
        private readonly List<XsdQName> _qualified = [];
        private readonly XdmSequence _keys;

        public Run(XdmNodeKind principal, XdmSequence names)
        {
            _principal = principal;
            _keys = names;
            for (var i = 0; i < names.Count; i++)
            {
                var item = names[i];
                if (item.TryGetQName(out var qname) && qname is not null)
                {
                    _qualified.Add(qname.Name);
                }
                else if (
                    (
                        item.TryGetString(out var text)
                        || item.TryGetUntypedAtomic(out text)
                        || item.TryGetAnyUri(out text)
                    ) && text is not null
                )
                {
                    _locals.Add(text);
                }
            }
        }

        public override bool Matches(XPathEvaluationContext context, in XdmItem candidate)
        {
            // A JNode passes when its key is equal to one of the items under fn:atomic-equal (XPath 4.0, "Selectors for JNodes").
            if (candidate.TryGetJNode(out var jnode))
            {
                if (jnode.Key is not { } key)
                {
                    return false;
                }

                context.Charge(_keys.Count);
                for (var i = 0; i < _keys.Count; i++)
                {
                    if (MapKeys.SameKey(in key, _keys[i]))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (
                (_locals.Count == 0 && _qualified.Count == 0)
                || !candidate.TryGetNode(out var node)
                || node.Kind != _principal
            )
            {
                return false;
            }

            var table = node.Tree!.Names;
            var name = node.Name();
            var local = _principal == XdmNodeKind.Namespace ? node.NamespacePrefix() : table.GetString(name.Local);
            if (_principal == XdmNodeKind.Namespace && local.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < _locals.Count; i++)
            {
                if (string.Equals(_locals[i], local, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            if (_qualified.Count == 0)
            {
                return false;
            }

            var uri = table.GetString(name.NamespaceUri);
            for (var i = 0; i < _qualified.Count; i++)
            {
                var wanted = _qualified[i];
                if (
                    string.Equals(wanted.LocalName, local, StringComparison.Ordinal)
                    && string.Equals(wanted.NamespaceName ?? string.Empty, uri, StringComparison.Ordinal)
                )
                {
                    return true;
                }
            }

            return false;
        }
    }
}
