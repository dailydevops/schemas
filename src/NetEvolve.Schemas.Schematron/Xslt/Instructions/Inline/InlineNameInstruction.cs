namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Inline;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The Schematron <c>name</c> in a sequence constructor: without <c>path</c> the lexical name of the context node, as in a message; with
/// <c>path</c> the value of the expression, as <c>value-of</c> yields it.
/// </summary>
internal sealed class InlineNameInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = Registration.Qualified("name");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "path", out var path))
        {
            executable = new InlineNameExecutable();
            return true;
        }

        if (!FlowCompile.TryCompileExpression(context, path, QueryExpressionKind.Value, out var select))
        {
            executable = null!;
            return false;
        }

        executable = new XsltValueOfExecutable(
            select,
            null,
            " ",
            null,
            XsltElementResolver.LocationOf(element, null),
            context.Scope.VariableNames.Count
        );
        return true;
    }
}
