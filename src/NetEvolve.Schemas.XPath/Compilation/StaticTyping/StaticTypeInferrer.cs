namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using System;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types.StaticTypes;

internal sealed class StaticTypeInferrer
{
    private readonly StaticTypeEnvironment _environment;

    public StaticTypeInferrer(StaticTypeEnvironment environment) => _environment = environment;

    public StaticType Infer(Expression syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax);

        return _environment is null ? StaticType.Empty : StaticType.AnyItems;
    }

    public StaticType? TypeOf(SyntaxNode node) => _environment is null || node is null ? StaticType.Empty : null;
}
