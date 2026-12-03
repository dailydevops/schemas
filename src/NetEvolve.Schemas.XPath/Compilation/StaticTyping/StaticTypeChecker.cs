namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The optional static typing feature of the static analysis phase (XPath 2.0, 2.2.3.1, DEF-41, #53), smallest slice: a node whose operands
/// are single atomic literals has a known static type, so an arithmetic operator for which the operator table has no entry for that pair
/// of types is the type error XPTY0004 when the expression is compiled, where the dynamic evaluation would raise the same error (and
/// would not raise it at all in a branch that is never evaluated).
/// </summary>
/// <remarks>
/// <para>Off by default and switched on only by a caller inside the assembly group (<c>ExpressionCompiler.TryCompile</c>); no public member
/// exposes it. The check is exact, not pessimistic: it consults the operator table that the evaluation consults, so it never rejects an
/// expression whose evaluation would not fail with XPTY0004 for these operands.</para>
/// <para>Limitations: only <c>ConstantNode</c> operands are typed, so a nested arithmetic such as <c>(1 + 2) + 'a'</c> needs the constant
/// folding to have folded the inner one; every other operand (paths, variables, function calls, conditionals) has no inferred type yet and keeps
/// the dynamic check; an <c>xs:untypedAtomic</c> operand is skipped (it is cast to <c>xs:double</c> at run time); the XPath 1.0 compatibility
/// mode is not checked; the operator table is read at compile time, so an entry that a host adds later is not seen.</para>
/// </remarks>
internal static class StaticTypeChecker
{
    /// <summary>Checks a lowered node.</summary>
    /// <param name="node">The lowered node, whose operands were checked already.</param>
    /// <param name="location">The location of the node in the expression.</param>
    /// <exception cref="XPathException">The node is an arithmetic operation over literals whose types have no operator (XPTY0004), located at <paramref name="location"/>.</exception>
    public static void Check(ExecutableNode node, SourceSpan location)
    {
        ArgumentNullException.ThrowIfNull(node);

        switch (node)
        {
            case ArithmeticNode { Left: ConstantNode left, Right: ConstantNode right } binary
                when TryTypes(left, right, out var leftType, out var rightType)
                    && !binary.Table.TryGetContextual(binary.Operator, leftType, rightType, out _):
            case UnaryArithmeticNode { Operand: ConstantNode operand } unary
                when TryType(operand, out var operandType) && !unary.Table.TryGet(unary.Operator, operandType, out _):
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
        }
    }

    private static bool TryTypes(ConstantNode left, ConstantNode right, out XdmTypeId leftType, out XdmTypeId rightType)
    {
        rightType = default;
        return TryType(left, out leftType) && TryType(right, out rightType);
    }

    // A literal has a static type when it is one atomic item, and the operator does not cast it (xs:untypedAtomic is cast to xs:double).
    private static bool TryType(ConstantNode constant, out XdmTypeId type)
    {
        var value = constant.Value;
        if (value.Count != 1 || value[0].IsNode || value[0].TypeId == XdmTypeId.UntypedAtomic)
        {
            type = default;
            return false;
        }

        type = value[0].TypeId;
        return true;
    }
}
