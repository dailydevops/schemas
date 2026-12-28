namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System.Diagnostics.CodeAnalysis;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The calls of the stylesheet functions of one run (design #150 EP-13): the table that resolves a name and arity at invoke time, and
/// the caller that runs the body. The run puts it into the host state slot of the evaluation context, where a signature-only host
/// function (<see cref="XsltUserFunction"/>) finds it, because a compiled expression is shared by concurrent runs and holds none of it.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The context holds no resource; disposing it only refuses later use."
)]
internal sealed class XsltFunctionHost
{
    /// <summary>Initializes a new instance of the <see cref="XsltFunctionHost"/> class.</summary>
    /// <param name="table">The functions that won the import precedence.</param>
    /// <param name="caller">The caller of the run.</param>
    /// <param name="run">The run that receives the problem of a failed call.</param>
    internal XsltFunctionHost(XsltFunctionTable table, XsltFunctionCaller caller, IXsltFunctionRun run)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(run);

        Table = table;
        Caller = caller;
        Run = run;
    }

    private XPathEvaluationContext? _coercion;

    /// <summary>
    /// Gets the context that a conversion to a declared type outside an XPath evaluation passes to the coercion rules: it holds these calls,
    /// which the initial values and constraints of a labeled record type need.
    /// </summary>
    internal XPathEvaluationContext CoercionContext
    {
        get
        {
            if (_coercion is null)
            {
                _coercion = new XPathEvaluationContext();
                _coercion.Host.HostState = this;
            }

            return _coercion;
        }
    }

    /// <summary>Gets or sets the accumulator values of the run, or <see langword="null"/> when the schema declares no accumulator.</summary>
    internal XsltAccumulatorProvider? Accumulators { get; set; }

    /// <summary>Gets or sets the caller of the named templates of the run, or <see langword="null"/> when the schema declares none (#15).</summary>
    internal XsltTemplateCaller? Templates { get; set; }

    /// <summary>Gets or sets what the EXSLT Dynamic functions need (#68), or <see langword="null"/> outside a build that has it.</summary>
    internal DynamicFunctionHost? Dynamic { get; set; }

    /// <summary>Gets the functions by expanded name and arity.</summary>
    internal XsltFunctionTable Table { get; }

    /// <summary>Gets the caller.</summary>
    internal XsltFunctionCaller Caller { get; }

    /// <summary>Gets the run that receives the problem of a failed call.</summary>
    internal IXsltFunctionRun Run { get; }
}
