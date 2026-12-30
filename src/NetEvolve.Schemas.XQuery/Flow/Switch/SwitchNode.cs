namespace NetEvolve.Schemas.XQuery.Flow.Switch;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a switch expression: the operand is atomized once, the case operands are atomized and compared in source order until one
/// matches, and only the return expression of the matching clause (or of the default clause) is evaluated. Two atomic values match when they are equal
/// as by <c>eq</c> with NaN equal to NaN, and values that cannot be compared are different; two empty operands match. Under XQuery 4.0 the operand may be
/// omitted, which stands for <c>true()</c>, a case operand may hold several items and matches when any of them does (the contextual equality of
/// Functions and Operators 4.0), and the default clause may be absent, which gives the empty sequence.
/// </summary>
internal sealed class SwitchNode : ExecutableNode
{
    private readonly ExecutableNode? _operand;
    private readonly SourceSpan _operandLocation;
    private readonly Clause[] _clauses;
    private readonly ExecutableNode? _default;
    private readonly bool _sequenceOperands;

    /// <summary>Initializes a new instance of the <see cref="SwitchNode"/> class.</summary>
    /// <param name="operand">The operand, <see langword="null"/> when it is omitted and the value is <c>true()</c>.</param>
    /// <param name="operandLocation">The location of the operand, for the error of an operand with more than one item.</param>
    /// <param name="clauses">The case clauses in source order.</param>
    /// <param name="default">The return expression of the default clause, <see langword="null"/> when there is none.</param>
    /// <param name="sequenceOperands"><see langword="true"/> when a case operand may hold several items.</param>
    public SwitchNode(
        ExecutableNode? operand,
        SourceSpan operandLocation,
        Clause[] clauses,
        ExecutableNode? @default,
        bool sequenceOperands = false
    )
    {
        _operand = operand;
        _operandLocation = operandLocation;
        _clauses = clauses;
        _default = @default;
        _sequenceOperands = sequenceOperands;
    }

    /// <inheritdoc />
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer)
    {
        foreach (var clause in _clauses)
        {
            clause.Result.MarkTailCalls(canDefer);
        }

        _default?.MarkTailCalls(canDefer);
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _operand is null
            ? XdmSequence.Create(XdmItem.FromBoolean(true))
            : AtomizeSingle(_operand, _operandLocation, context);
        foreach (var clause in _clauses)
        {
            for (var i = 0; i < clause.Operands.Length; i++)
            {
                var candidate = _sequenceOperands
                    ? Atomize(clause.Operands[i], context)
                    : AtomizeSingle(clause.Operands[i], clause.OperandLocations[i], context);
                if (Matches(value, candidate, context))
                {
                    return clause.Result.Evaluate(context);
                }
            }
        }

        return _default is null ? XdmSequence.Empty : _default.Evaluate(context);
    }

    private static XdmSequence Atomize(ExecutableNode node, XPathEvaluationContext context) =>
        XPathAtomization.Atomize(node.Evaluate(context), context.Annotations, context.Limits);

    // The value of an operand is atomized and must hold at most one item (XPTY0004).
    private static XdmSequence AtomizeSingle(ExecutableNode node, SourceSpan location, XPathEvaluationContext context)
    {
        var atoms = XPathAtomization.Atomize(node.Evaluate(context), context.Annotations, context.Limits);
        return atoms.Count > 1
            ? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length)
            : atoms;
    }

    private static bool Matches(in XdmSequence value, in XdmSequence candidate, XPathEvaluationContext context)
    {
        if (value.Count == 0 || candidate.Count == 0)
        {
            return value.Count == candidate.Count;
        }

        // The value holds one item; a case value of the 4.0 form may hold several, and any of them may match.
        for (var i = 0; i < candidate.Count; i++)
        {
            if (AtomicEquality.AreEqual(value[0], candidate[i], nanEqual: true, context))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One case clause: its operands with their locations, and the return expression.</summary>
    /// <param name="operands">The case operands.</param>
    /// <param name="operandLocations">The location of each operand.</param>
    /// <param name="result">The return expression.</param>
    internal sealed class Clause(ExecutableNode[] operands, SourceSpan[] operandLocations, ExecutableNode result)
    {
        /// <summary>Gets the case operands.</summary>
        public ExecutableNode[] Operands { get; } = operands;

        /// <summary>Gets the location of each case operand.</summary>
        public SourceSpan[] OperandLocations { get; } = operandLocations;

        /// <summary>Gets the return expression.</summary>
        public ExecutableNode Result { get; } = result;
    }
}
