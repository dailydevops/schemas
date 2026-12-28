namespace NetEvolve.Schemas.Schematron.Xslt;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>Applies the schema role of an element to a compile context.</summary>
internal static class XsltSchemaRoleContext
{
    /// <summary>
    /// Gets the context with the schema role of a child that its parent compiles itself (XSLT 4.0 section 3.12.1, #3079): such a child
    /// does not pass through the registry, so its <c>[xsl:]schema-role</c> is applied here. Under another binding than <c>xslt4</c>
    /// the context is returned as it is.
    /// </summary>
    /// <param name="context">The context of the parent.</param>
    /// <param name="element">The child element.</param>
    /// <returns>The context of the expressions of the child.</returns>
    internal static XsltCompileContext InRoleOf(this XsltCompileContext context, XPathNode element)
    {
        if (
            !string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal)
            || XsltStandardScope.SchemaRoleOf(element) is not { } role
            || string.Equals(role, context.Scope.SchemaRole, StringComparison.Ordinal)
        )
        {
            return context;
        }

        return context.WithScope(context.Scope.WithSchemaRole(role));
    }
}
