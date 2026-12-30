namespace NetEvolve.Schemas.XQuery.Prolog.Types.Records;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An initializing expression of a field or the integrity constraint of a labeled record type. It is compiled with the module that declares it, once the variables and
/// functions of the module are known, and evaluated with the evaluation context of the coercion, cast, or constructor call that makes the record, so that the work
/// budget, the limits, and the cancellation token of that evaluation apply. An initial value has no focus; the constraint has the candidate record as its context item.
/// </summary>
internal sealed class RecordExpression
{
    private XPathExpression? _compiled;

    /// <summary>Initializes a new instance of the <see cref="RecordExpression"/> class.</summary>
    /// <param name="syntax">The expression as parsed.</param>
    public RecordExpression(Expression syntax) => Syntax = syntax;

    /// <summary>Gets the expression as parsed.</summary>
    public Expression Syntax { get; }

    /// <summary>Compiles the expression.</summary>
    /// <param name="source">The text of the module.</param>
    /// <param name="context">The static context of the module with its variables and functions.</param>
    /// <param name="registry">The lowerings.</param>
    /// <exception cref="XPathException">The expression does not compile.</exception>
    public void Compile(string source, XPathStaticContext context, LoweringRegistry registry)
    {
        var compiled = HostCompilation.TryCompile(Syntax, source, context, registry);
        _compiled = compiled.Success ? compiled.Expression : throw new XPathException(compiled.Diagnostic);
    }

    /// <summary>Evaluates the initial value of a field, with no focus.</summary>
    /// <param name="context">The evaluation context of the coercion or cast.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The evaluation raises a dynamic error.</exception>
    public XdmSequence Evaluate(XPathEvaluationContext? context)
    {
        var (expression, current) = Prepare(context);
        var previous = current.Focus;
        current.RestoreFocus(default);
        try
        {
            return expression.Evaluate(current);
        }
        finally
        {
            current.RestoreFocus(previous);
        }
    }

    /// <summary>Evaluates the constraint with a record as the context item.</summary>
    /// <param name="candidate">The candidate record.</param>
    /// <param name="context">The evaluation context of the coercion or cast.</param>
    /// <returns>The effective boolean value.</returns>
    /// <exception cref="XPathException">The evaluation raises a dynamic error.</exception>
    public bool Holds(XdmMap candidate, XPathEvaluationContext? context)
    {
        var (expression, current) = Prepare(context);
        var item = XdmItem.FromFunction(candidate);
        var previous = current.EnterFocus(in item, 1, 1);
        try
        {
            return XPathAtomization.EffectiveBooleanValue(expression.Evaluate(current));
        }
        finally
        {
            current.RestoreFocus(previous);
        }
    }

    private (XPathExpression Expression, XPathEvaluationContext Context) Prepare(XPathEvaluationContext? context) =>
        _compiled is { } expression && context is not null
            ? (expression, context)
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0017, Syntax.Location.Offset, Syntax.Location.Length);
}
