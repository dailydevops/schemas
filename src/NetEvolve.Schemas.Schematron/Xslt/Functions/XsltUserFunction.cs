namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The signature-only host function of one stylesheet function name and arity (design #150 EP-13): it makes a call compile, and holds no
/// body. At invoke time it reads the calls of the run from the host state slot, resolves the function that won the import precedence,
/// and runs it through <see cref="XsltFunctionCaller"/>, which converts the arguments and the result by the declared types. Immutable
/// and thread-safe.
/// </summary>
/// <remarks>
/// The function declares no parameter types, so the argument reaches the caller as evaluated and the conversion of the stylesheet
/// function applies once. A failed call hands the problem of the callee to the run (<see cref="IXsltFunctionRun.FailWith"/>), so the
/// outermost evaluation reports it.
/// </remarks>
internal sealed class XsltUserFunction : XPathFunction
{
    private readonly string _owner;
    private XsltResolvedFunction? _resolved;

    /// <summary>Creates the signature of a function.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="owner">The owner that declared the function, which a call finds it by (DEF-13); empty for the principal module.</param>
    /// <param name="isRecordConstructor">Whether the function is the constructor of a record type, which a call may give keyword arguments.</param>
    internal XsltUserFunction(XPathQName name, int arity, string owner = "", bool isRecordConstructor = false)
        : base(name, arity, arity, [])
    {
        _owner = owner;
        IsRecordConstructor = isRecordConstructor;
    }

    /// <inheritdoc />
    internal override bool IsRecordConstructor { get; }

    // The runs of one validator share one table, so the last resolution serves them; a run of another table replaces it (a benign race).
    private bool TryResolve(XsltFunctionHost host, out XsltFunctionComponent function)
    {
        var resolved = Volatile.Read(ref _resolved);
        if (resolved is not null && ReferenceEquals(resolved.Table, host.Table))
        {
            function = resolved.Component;
            return true;
        }

        if (!host.Table.TryGet(Name, MinArity, out function, _owner))
        {
            return false;
        }

        Volatile.Write(ref _resolved, new XsltResolvedFunction(host.Table, function));
        return true;
    }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Context.Host.HostState is not XsltFunctionHost host || !TryResolve(host, out var function))
        {
            // The public code type, not the internal table of the XPath package, which the seam rule keeps out of reach.
            invocation.Diagnostic = new XPathDiagnostic(
                new XPathErrorCode("XPST0017"),
                XPathErrorKind.Dynamic,
                $"The stylesheet function '{Name.LocalName}' with {MinArity} arguments is not available in this run.",
                -1,
                0
            );
            return XPathEvaluationStatus.Error;
        }

        // An omitted optional parameter takes its default value with the focus of this call (XSLT 4.0 draft, "Parameters").
        QueryFocus? focus = invocation.Arguments.Length < function.Arity ? FocusOf(invocation.Context) : null;
        if (host.Caller.TryCall(function, invocation.Arguments, out var result, focus) == QueryStatus.Ok)
        {
            invocation.Result = result;
            return XPathEvaluationStatus.Ok;
        }

        var problem = host.Caller.GetProblem();
        host.Run.FailWith(in problem);
        invocation.Diagnostic = new XPathDiagnostic(
            new XPathErrorCode("FOER0000"),
            XPathErrorKind.Dynamic,
            problem.Message,
            -1,
            0
        );
        return XPathEvaluationStatus.Error;
    }

    internal static QueryFocus FocusOf(XPathEvaluationContext context) =>
        context.HasContextValue && context.ContextItem is { } item
            ? QueryFocus.ForItem(in item, context.Position, context.Size)
            : XsltFunctionFocus.None;
}
