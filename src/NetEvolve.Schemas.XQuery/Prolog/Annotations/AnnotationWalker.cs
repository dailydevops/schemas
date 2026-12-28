namespace NetEvolve.Schemas.XQuery.Prolog.Annotations;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Finds the annotations of inline functions and function tests in a tree and checks each one (XQuery 3.0, section 3.1.7 and 2.5.5.7); the check is static, so an operand that is empty does not hide an error.</summary>
internal static class AnnotationWalker
{
    /// <summary>Checks every inline function and function test below a node, the node included.</summary>
    /// <param name="node">The root, <see langword="null"/> for none.</param>
    /// <param name="context">The static context with the namespaces of the module.</param>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">An annotation is not valid (XPST0081, XQST0045, XQST0125).</exception>
    public static void Check(SyntaxNode? node, XPathStaticContext context)
    {
        if (node is null)
        {
            return;
        }

        switch (node)
        {
            case InlineFunctionExpression { Annotations.Count: > 0 } inline:
                _ = AnnotationRules.Check(inline.Annotations, context, AnnotationSite.InlineFunction);
                break;
            case AnyFunctionTest { Annotations.Count: > 0 } any:
                _ = AnnotationRules.Check(any.Annotations, context, AnnotationSite.FunctionTest);
                break;
            case TypedFunctionTest { Annotations.Count: > 0 } typed:
                _ = AnnotationRules.Check(typed.Annotations, context, AnnotationSite.FunctionTest);
                break;
            default:
                break;
        }

        foreach (var child in node.Children)
        {
            Check(child, context);
        }
    }
}
