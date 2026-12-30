namespace NetEvolve.Schemas.XQuery.Flow.Typeswitch;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a typeswitch expression: the operand is evaluated once, the first case whose type matches the value is chosen, and
/// otherwise the default clause, or the empty sequence when the braced form of XQuery 4.0 has none. A case clause with a union of types matches when the value matches any of them. The variable of the chosen clause is bound to the whole value for its return expression only, and the binding it shadowed is put back afterwards.
/// </summary>
internal sealed class TypeswitchNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly Branch[] _cases;
    private readonly Branch? _default;

    /// <summary>Initializes a new instance of the <see cref="TypeswitchNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="cases">The case branches in source order.</param>
    /// <param name="default">The default branch, <see langword="null"/> when there is none.</param>
    public TypeswitchNode(ExecutableNode operand, Branch[] cases, Branch? @default)
    {
        _operand = operand;
        _cases = cases;
        _default = @default;
    }

    /// <inheritdoc />
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer)
    {
        foreach (var branch in _cases)
        {
            branch.Result.MarkTailCalls(canDefer);
        }

        _default?.Result.MarkTailCalls(canDefer);
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _operand.Evaluate(context);
        foreach (var branch in _cases)
        {
            if (branch.Matches(value, context))
            {
                return branch.Run(context, value);
            }
        }

        return _default is null ? XdmSequence.Empty : _default.Run(context, value);
    }

    /// <summary>One clause: the types it tests (none for the default clause), the optional variable, and the return expression.</summary>
    /// <param name="types">The matchers of the case types, <see langword="null"/> for the default clause.</param>
    /// <param name="variable">The expanded variable name, or <see langword="null"/>.</param>
    /// <param name="result">The return expression.</param>
    internal sealed class Branch(SequenceTypeMatcher[]? types, XPathQName? variable, ExecutableNode result)
    {
        /// <summary>Gets the matchers of the case types, <see langword="null"/> for the default clause.</summary>
        public SequenceTypeMatcher[]? Types { get; } = types;

        /// <summary>Gets the expanded variable name, or <see langword="null"/>.</summary>
        public XPathQName? Variable { get; } = variable;

        /// <summary>Gets the return expression.</summary>
        public ExecutableNode Result { get; } = result;

        /// <summary>Determines whether the value matches any type of the clause.</summary>
        /// <param name="value">The value of the operand.</param>
        /// <param name="context">The evaluation context.</param>
        /// <returns><see langword="true"/> when one of the types matches.</returns>
        public bool Matches(XdmSequence value, XPathEvaluationContext context)
        {
            foreach (var type in Types!)
            {
                if (type.Matches(value, context.Annotations))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Evaluates the return expression with the variable bound to the value.</summary>
        /// <param name="context">The evaluation context.</param>
        /// <param name="value">The value of the operand.</param>
        /// <returns>The result of the return expression.</returns>
        public XdmSequence Run(XPathEvaluationContext context, XdmSequence value)
        {
            if (Variable is not { } name)
            {
                return Result.Evaluate(context);
            }

            var variables = context.Variables;
            var shadowed = variables.TryGet(name, out var previous);
            variables.Set(name, value);
            try
            {
                return Result.Evaluate(context);
            }
            finally
            {
                if (shadowed)
                {
                    variables.Set(name, previous);
                }
                else
                {
                    variables.Remove(name);
                }
            }
        }
    }
}
