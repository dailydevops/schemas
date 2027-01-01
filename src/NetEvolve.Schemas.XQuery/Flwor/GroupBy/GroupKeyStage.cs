namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The stage of a <see cref="GroupKeyClause"/>: the variable is bound to the atomized value of the expression, which has at most one item (XPTY0004) and matches the declared type
/// (XPTY0004). An untyped value is not converted, so it matches <c>xs:untypedAtomic</c> and not <c>xs:string</c>.
/// </summary>
internal sealed class GroupKeyStage : FlworStage
{
    private readonly XPathQName _name;
    private readonly SequenceTypeMatcher? _type;
    private readonly CoercionPlan? _coercion;
    private readonly ExecutableNode _source;
    private readonly FlworStage _next;

    /// <summary>Initializes a new instance of the <see cref="GroupKeyStage"/> class.</summary>
    /// <param name="name">The expanded name of the grouping variable.</param>
    /// <param name="type">The type the key must match, or <see langword="null"/>.</param>
    /// <param name="source">The key expression.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="location">The location of the spec.</param>
    /// <param name="coercion">The coercion rules of the declared type under XQuery 4.0, which replace the match of <paramref name="type"/>; <see langword="null"/> for the lower levels.</param>
    public GroupKeyStage(
        XPathQName name,
        SequenceTypeMatcher? type,
        ExecutableNode source,
        FlworStage next,
        SourceSpan location,
        CoercionPlan? coercion = null
    )
        : base(location)
    {
        _name = name;
        _type = type;
        _coercion = coercion;
        _source = source;
        _next = next;
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        var key = XPathAtomization.Atomize(_source.Evaluate(context), context.Annotations);
        if (key.Count > 1 || (_coercion is null && _type is not null && !_type.Matches(key, context.Annotations)))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (_coercion is not null)
        {
            key = _coercion.Coerce(key, context.Annotations, context.Limits, context);
        }

        var variables = context.Variables;
        var shadowed = variables.TryGet(_name, out var previous);
        variables.Set(_name, key);
        try
        {
            _next.Run(context, run);
        }
        finally
        {
            Restore(variables, _name, shadowed, previous);
        }
    }
}
