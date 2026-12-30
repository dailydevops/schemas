namespace NetEvolve.Schemas.Schematron.Xslt.Library.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>snapshot()</c> and <c>copy-of()</c> (XSLT 3.0, 22.1 and 22.2): atomic values pass unchanged and every node is deep copied into a
/// new tree, so the copy has a new identity. <c>copy-of</c> keeps no ancestor (the copy of a node other than a document is the child of
/// a new document node, as for <c>xsl:copy-of</c>); <c>snapshot</c> also copies the ancestors with their attributes and namespaces, but
/// none of their other children, and returns the copy of the argument node. Trees are built only by the tree builder of the Xml package.
/// </summary>
/// <remarks>
/// The zero-argument forms copy the context item of the evaluation focus (<c>copy-of()</c> is <c>copy-of(.)</c>); they never read the
/// current item slot of <c>current()</c>, and an absent focus is XPDY0002. Limitations: <c>copy-of</c> of an
/// attribute or namespace node is XTDE0420, as in <c>xsl:copy-of</c> (#814); a namespace node passed to <c>snapshot</c> is copied
/// together with its parent element but not located again, so the result is the copy of that parent.
/// </remarks>
internal sealed class SnapshotFunction : XPathFunction
{
    private readonly bool _ancestors;

    internal SnapshotFunction(string name, bool ancestors)
        : base(
            XsltFunctionScope.Name(name),
            0,
            1,
            [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore)]
        ) => _ancestors = ancestors;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        XdmSequence input;
        if (invocation.Arguments.Length == 0)
        {
            // The zero-argument form is the form with the context item; the focus is read, not the current item slot.
            if (invocation.Context.ContextItem is not { } contextItem)
            {
                invocation.Diagnostic = new XPathDiagnostic(
                    new XPathErrorCode("XPDY0002"),
                    XPathErrorKind.Dynamic,
                    "The context item has no value: the focus is absent.",
                    -1,
                    0
                );
                return XPathEvaluationStatus.Error;
            }

            input = XdmSequence.Create(in contextItem);
        }
        else
        {
            input = invocation.Arguments[0];
        }

        var items = new XdmItem[input.Count];
        for (var i = 0; i < items.Length; i++)
        {
            var item = input[i];
            if (item.TryGetNode(out var node))
            {
                if (!_ancestors && node.Node.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
                {
                    invocation.Diagnostic = new XPathDiagnostic(
                        new XPathErrorCode("XTDE0420"),
                        XPathErrorKind.Dynamic,
                        "An attribute or namespace node cannot be copied without a parent element yet (limitation, #814).",
                        -1,
                        0
                    );
                    return XPathEvaluationStatus.Error;
                }

                item = XdmItem.FromNode(new XPathNode(Copy(node.Node, _ancestors)));
            }

            items[i] = item;
        }

        invocation.Result = XdmSequence.Create(items);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>
    /// Copies a node into a new tree, with the ancestors and their attributes and namespaces when <paramref name="ancestors"/> is set;
    /// no accumulator value is copied. The capturing accumulator rules of XSLT 4.0 use it with the ancestors.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="ancestors">Whether the copy keeps the ancestors of the node.</param>
    /// <returns>The copy of the node.</returns>
    internal static XmlNode Copy(XmlNode node, bool ancestors)
    {
        var names = node.Tree!.Names;
        var attribute = node.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace;
        var chain = new List<XmlNode>();
        if (ancestors)
        {
            for (var parent = node.Parent; !parent.IsEmpty; parent = parent.Parent)
            {
                if (parent.Kind == XmlNodeKind.Element)
                {
                    chain.Insert(0, parent);
                }
            }
        }

        using var builder = new XmlTreeBuilder(names, null, false);
        builder.StartDocument(default);
        foreach (var ancestor in chain)
        {
            builder.StartElement(ancestor.Name, default);
            for (var ns = ancestor.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
            {
                // The URI is a name of this table already; the table is the one of the source tree.
                _ = names.TryGet(ns.StringValue.AsSpan(), out var uri);
                builder.NamespaceDeclaration(ns.Name.Local, uri);
            }

            for (var at = ancestor.FirstAttribute; !at.IsEmpty; at = at.NextAttribute)
            {
                builder.Attribute(at.Name, at.StringValue.AsSpan());
            }

            builder.EndAttributes();
        }

        if (!attribute)
        {
            ConstructionOutput.Pump(node, builder);
        }

        for (var i = chain.Count - 1; i >= 0; i--)
        {
            builder.EndElement(chain[i].Name);
        }

        builder.EndDocument();

        var copy = builder.Complete().Document;
        if (node.Kind == XmlNodeKind.Document)
        {
            return copy;
        }

        var found = copy;
        for (var i = 0; i < chain.Count; i++)
        {
            found = found.FirstChild;
        }

        if (!attribute)
        {
            return found.FirstChild;
        }

        // The deepest ancestor is the parent of the attribute; a namespace node is not located again.
        for (var at = found.FirstAttribute; !at.IsEmpty; at = at.NextAttribute)
        {
            if (at.Name.Equals(node.Name))
            {
                return at;
            }
        }

        return found;
    }
}
