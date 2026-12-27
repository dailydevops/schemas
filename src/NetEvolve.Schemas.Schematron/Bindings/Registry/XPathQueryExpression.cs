namespace NetEvolve.Schemas.Schematron.Bindings.Registry;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>
/// An expression compiled by <see cref="XPathQueryBinding"/>: the compiled XPath expression, the slots it reads with the name each
/// slot has in the scope it was compiled in, and the declared type of the variable it is the value of. Immutable; shared by every run.
/// </summary>
internal sealed class XPathQueryExpression : QueryExpression
{
    private readonly int[] _slots;
    private readonly int[] _deferred;

    internal XPathQueryExpression(
        XPathExpression expression,
        DocumentLocation location,
        int[] slots,
        XPathQName[] names,
        string? declaredType,
        SequenceTypeCheck? typeCheck = null,
        int[]? deferredSlots = null
    )
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(names);

        Expression = expression;
        Location = location;
        _slots = slots;
        _deferred = deferredSlots ?? [];
        Names = names;
        DeclaredType = declaredType;
        TypeCheck = typeCheck;
    }

    internal XPathQueryExpression(
        XQueryProgram program,
        DocumentLocation location,
        int[] slots,
        XPathQName[] names,
        string? declaredType,
        SequenceTypeCheck? typeCheck = null
    )
        : this(program, null, location, slots, names, declaredType, typeCheck) { }

    private XPathQueryExpression(
        XQueryProgram? program,
        XPathExpression? expression,
        DocumentLocation location,
        int[] slots,
        XPathQName[] names,
        string? declaredType,
        SequenceTypeCheck? typeCheck = null,
        int[]? deferredSlots = null
    )
    {
        Program = program;
        Expression = expression;
        Location = location;
        _slots = slots;
        _deferred = deferredSlots ?? [];
        Names = names;
        DeclaredType = declaredType;
        TypeCheck = typeCheck;
    }

    /// <summary>Gets the compiled XPath expression, or <see langword="null"/> for an expression of the <c>xquery</c> binding.</summary>
    internal XPathExpression? Expression { get; }

    /// <summary>Gets the compiled XQuery main module body, or <see langword="null"/> for an XPath expression.</summary>
    internal XQueryProgram? Program { get; }

    /// <summary>Evaluates the expression; never throws for dynamic errors.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The result.</returns>
    internal XPathResult TryEvaluate(XPathEvaluationContext context) =>
        Program is { } program ? program.TryEvaluate(context) : Expression!.TryEvaluate(context);

    /// <summary>Evaluates the expression to its effective boolean value; never throws for dynamic errors.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="value">The value, <see langword="false"/> on failure.</param>
    /// <param name="diagnostic">The diagnostic, <see langword="default"/> on success.</param>
    /// <returns>The status.</returns>
    internal XPathEvaluationStatus TryEvaluateBoolean(
        XPathEvaluationContext context,
        out bool value,
        out XPathDiagnostic diagnostic
    )
    {
        if (Program is not { } program)
        {
            return Expression!.TryEvaluateBoolean(context, out value, out diagnostic);
        }

        var result = program.TryEvaluate(context);
        value = false;
        diagnostic = result.Diagnostic;
        if (result.Status != XPathEvaluationStatus.Ok)
        {
            return result.Status;
        }

        try
        {
            value = XPathAtomization.EffectiveBooleanValue(result.Value);
            return XPathEvaluationStatus.Ok;
        }
        catch (XPathException failure)
        {
            diagnostic = failure.Diagnostic;
            return XPathEvaluationStatus.Error;
        }
    }

    /// <summary>Gets the location of problems that the run reports for this expression.</summary>
    internal DocumentLocation Location { get; }

    /// <summary>Gets the names of the slots, parallel to <see cref="ReferencedSlots"/>.</summary>
    internal XPathQName[] Names { get; }

    internal string? DeclaredType { get; }

    /// <summary>Gets the bound type when <see cref="DeclaredType"/> is a sequence type beyond the four atomic ones (#392).</summary>
    internal SequenceTypeCheck? TypeCheck { get; }

    internal override ReadOnlySpan<int> ReferencedSlots => _slots;

    internal override bool ReadsSlotOnlyInFunctionBody(int slot) => Array.IndexOf(_deferred, slot) >= 0;

    internal override QueryExpression At(DocumentLocation location) =>
        new XPathQueryExpression(Program, Expression, location, _slots, Names, DeclaredType, TypeCheck, _deferred);
}
