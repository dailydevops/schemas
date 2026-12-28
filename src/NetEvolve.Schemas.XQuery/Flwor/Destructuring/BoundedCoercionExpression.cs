namespace NetEvolve.Schemas.XQuery.Flwor.Destructuring;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The value of a binding with a declared type under XQuery 4.0: the operand converted by the coercion rules of the XPath package (the plan of
/// <c>coerce as</c>), and the result held to the sequence size limit of the evaluation, which the conversion itself does not check (an array that
/// is atomized into more items than the limit allows).
/// </summary>
internal sealed class BoundedCoercionExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="BoundedCoercionExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="operand">The value to convert.</param>
    /// <param name="type">The declared type.</param>
    public BoundedCoercionExpression(SourceSpan location, Expression operand, SequenceType type)
        : base(location)
    {
        Operand = operand;
        Type = type;
    }

    /// <summary>Gets the value to convert.</summary>
    public Expression Operand { get; }

    /// <summary>Gets the declared type.</summary>
    public SequenceType Type { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Operand, Type];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);

    /// <summary>Registers the lowering of <see cref="BoundedCoercionExpression"/>.</summary>
    /// <param name="registry">The registry.</param>
    public static void Register(LoweringRegistry registry) =>
        registry.Register<BoundedCoercionExpression>(
            static (node, context) =>
                new BoundedCoercionNode(
                    context.Lower(node.Operand),
                    CoercionPlan.Create(node.Type, context.StaticContext),
                    node.Location
                )
        );

    private sealed class BoundedCoercionNode : ExecutableNode
    {
        private readonly ExecutableNode _operand;
        private readonly CoercionPlan _plan;
        private readonly SourceSpan _location;

        public BoundedCoercionNode(ExecutableNode operand, CoercionPlan plan, SourceSpan location)
        {
            _operand = operand;
            _plan = plan;
            _location = location;
        }

        public override XdmSequence Evaluate(XPathEvaluationContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var value = _plan.Coerce(_operand.Evaluate(context), context.Annotations, context.Limits, context);
            return value.Count > context.Limits.MaxSequenceSize
                ? throw XPathLimitErrors.SequenceSize(context.Limits.MaxSequenceSize, _location)
                : value;
        }
    }
}
