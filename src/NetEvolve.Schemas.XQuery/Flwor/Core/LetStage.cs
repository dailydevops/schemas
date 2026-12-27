namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <see langword="let"/> stage (XQuery 1.0, section 3.8.1): the variable is bound to the whole value of the expression, which must match the declared
/// sequence type (XPTY0004); the type is matched, not converted, so <c>let $d as xs:double := 1</c> is a type error.
/// </summary>
internal sealed class LetStage : FlworStage
{
    private readonly XPathQName _name;
    private readonly SequenceTypeMatcher? _type;
    private readonly ExecutableNode _source;
    private readonly FlworStage _next;
    private readonly SourceSpan _binding;

    /// <summary>Initializes a new instance of the <see cref="LetStage"/> class.</summary>
    /// <param name="name">The expanded name of the variable.</param>
    /// <param name="type">The type the value must match, or <see langword="null"/>.</param>
    /// <param name="source">The expression that gives the value.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="binding">The location of the binding, reported with XPTY0004.</param>
    public LetStage(
        XPathQName name,
        SequenceTypeMatcher? type,
        ExecutableNode source,
        FlworStage next,
        SourceSpan binding
    )
        : base(binding)
    {
        _name = name;
        _type = type;
        _source = source;
        _next = next;
        _binding = binding;
    }

    /// <inheritdoc />
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer) => _next.MarkTailCalls(canDefer);

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        var value = _source.Evaluate(context);
        if (_type is not null && !_type.Matches(value, context.Annotations))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _binding.Offset, _binding.Length);
        }

        var variables = context.Variables;
        var shadowed = variables.TryGet(_name, out var previous);
        variables.Set(_name, value);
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
