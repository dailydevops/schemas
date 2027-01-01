namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Resolves the annotations of a function declaration, an inline function expression, or a function test (XQuery 4.0): the name is expanded with the
/// static namespaces and each literal becomes an atomic value. An unprefixed name is in the namespace of the annotations of the language.
/// </summary>
internal static class FunctionAnnotationResolver
{
    /// <summary>Resolves annotations.</summary>
    /// <param name="annotations">The annotations in source order.</param>
    /// <param name="context">The static context with the namespaces of the module.</param>
    /// <returns>The annotations, <see cref="FunctionAnnotation.None"/> before XPath 4.0 and for an empty list.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081) or a number does not fit its type (FOAR0002).</exception>
    public static IReadOnlyList<FunctionAnnotation> Resolve(
        IReadOnlyList<Annotation> annotations,
        XPathStaticContext context
    )
    {
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(context);

        if (annotations.Count == 0 || context.Version < XPathVersion.V40)
        {
            return FunctionAnnotation.None;
        }

        var resolved = new FunctionAnnotation[annotations.Count];
        for (var i = 0; i < resolved.Length; i++)
        {
            var annotation = annotations[i];
            var values = new XdmItem[annotation.Arguments.Count];
            for (var j = 0; j < values.Length; j++)
            {
                values[j] = ValueOf(annotation.Arguments[j], context);
            }

            resolved[i] = new FunctionAnnotation(ExpandName(annotation.Name, context), values);
        }

        return resolved;
    }

    private static XPathQName ExpandName(QualifiedName name, XPathStaticContext context)
    {
        if (name.NamespaceUri is not null)
        {
            return new XPathQName(name.NamespaceUri, name.LocalName);
        }

        if (name.Prefix is null)
        {
            return new XPathQName(FunctionAnnotation.LanguageNamespace, name.LocalName);
        }

        return context.TryResolveNamespace(name.Prefix, out var namespaceName) && namespaceName is not null
            ? new XPathQName(namespaceName, name.LocalName)
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }

    private static XdmItem ValueOf(Expression argument, XPathStaticContext context)
    {
        switch (argument)
        {
            case StringLiteral text:
                return XdmItem.FromString(text.Value);
            case IntegerLiteral integer:
                return FlowLowerings.ParseInteger(integer);
            case DecimalLiteral number:
                return FlowLowerings.ParseDecimal(number);
            case DoubleLiteral number:
                return FlowLowerings.ParseDouble(number);
            case FunctionCall call:
                return XdmItem.FromBoolean(call.Name.LocalName == "true");
            case QNameLiteral literal:
                var name = literal.Name;
                var namespaceName = name.NamespaceUri;
                if (
                    namespaceName is null
                    && name.Prefix is not null
                    && !context.TryResolveNamespace(name.Prefix, out namespaceName)
                )
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
                }

                return XdmItem.FromQName(
                    new XdmQName(
                        new XsdQName(string.IsNullOrEmpty(namespaceName) ? null : namespaceName, name.LocalName),
                        name.Prefix
                    )
                );
            default:
                throw XPathErrors.Exception(
                    XPathErrorCodes.XPST0003,
                    argument.Location.Offset,
                    argument.Location.Length
                );
        }
    }
}
