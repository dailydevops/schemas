namespace NetEvolve.Schemas.XQuery.Prolog.Annotations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The static checks of annotations (XQuery 3.0, sections 4.15 and 4.16): the name is expanded with the namespaces of the module, an annotation in a
/// reserved namespace is XQST0045, and the visibility annotations of a declaration are checked against its kind. An annotation of another namespace is ignored.
/// </summary>
internal static class AnnotationRules
{
    private const string XQueryNamespace = "http://www.w3.org/2012/xquery";
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";
    private const string SchemaInstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string MathNamespace = "http://www.w3.org/2005/xpath-functions/math";
    private const string MapNamespace = "http://www.w3.org/2005/xpath-functions/map";
    private const string ArrayNamespace = "http://www.w3.org/2005/xpath-functions/array";

    /// <summary>Checks the annotations of one declaration, inline function, or function test.</summary>
    /// <param name="annotations">The annotations in source order.</param>
    /// <param name="context">The static context with the namespaces of the module.</param>
    /// <param name="site">Where the annotations stand.</param>
    /// <returns><see langword="true"/> when the annotations hold <c>%private</c>.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a namespace is reserved (XQST0045), or the visibility is not valid (XQST0106, XQST0116, XQST0125).</exception>
    public static bool Check(IReadOnlyList<Annotation> annotations, XPathStaticContext context, AnnotationSite site)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(context);

        var isPrivate = false;
        var visibility = 0;
        foreach (var annotation in annotations)
        {
            var name = annotation.Name;
            var namespaceName = ExpandNamespace(name, context);
            var isVisibility =
                string.Equals(namespaceName, XQueryNamespace, StringComparison.Ordinal)
                && name.LocalName is "public" or "private";
            if (!isVisibility && IsReserved(namespaceName, context.Version >= XPathVersion.V31))
            {
                throw AnnotationErrorCodes.Create(
                    AnnotationErrorCodes.ReservedNamespace,
                    $"The annotation '{name.LocalName}' is in the reserved namespace '{namespaceName}'.",
                    annotation.Location.Offset,
                    annotation.Location.Length
                );
            }

            if (!isVisibility)
            {
                continue;
            }

            visibility++;
            isPrivate = name.LocalName == "private";
            var code = site switch
            {
                AnnotationSite.InlineFunction => AnnotationErrorCodes.InlineVisibility,
                AnnotationSite.Function when visibility > 1 => AnnotationErrorCodes.FunctionVisibility,
                AnnotationSite.Variable when visibility > 1 => AnnotationErrorCodes.VariableVisibility,
                AnnotationSite.TypeDeclaration when visibility > 1 => AnnotationErrorCodes.FunctionVisibility,
                _ => null,
            };
            if (code is not null)
            {
                throw AnnotationErrorCodes.Create(
                    code,
                    site == AnnotationSite.InlineFunction
                        ? "An inline function cannot be annotated with %public or %private."
                        : "A declaration holds at most one of %public and %private.",
                    annotation.Location.Offset,
                    annotation.Location.Length
                );
            }
        }

        return isPrivate
            && site is AnnotationSite.Function or AnnotationSite.Variable or AnnotationSite.TypeDeclaration;
    }

    // An unprefixed annotation name is in the namespace of the annotations of the language, not in the default function namespace (section 4.15).
    private static string ExpandNamespace(QualifiedName name, XPathStaticContext context)
    {
        if (name.NamespaceUri is not null)
        {
            return name.NamespaceUri;
        }

        if (name.Prefix is null)
        {
            return XQueryNamespace;
        }

        return context.TryResolveNamespace(name.Prefix, out var namespaceName) && namespaceName is not null
            ? namespaceName
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }

    // XQuery 3.1 adds the namespaces of the map and array functions to the reserved ones.
    private static bool IsReserved(string namespaceName, bool includesMapsAndArrays) =>
        namespaceName
            is XmlNamespace
                or SchemaNamespace
                or SchemaInstanceNamespace
                or FunctionNamespace
                or MathNamespace
                or XQueryNamespace
        || (includesMapsAndArrays && namespaceName is MapNamespace or ArrayNamespace);
}
