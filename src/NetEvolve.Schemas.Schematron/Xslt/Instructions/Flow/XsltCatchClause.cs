namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Globalization;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// One <c>xsl:catch</c>: the name tests of its <c>errors</c> attribute, the slots of the <c>err:</c> variables, and the value, which is a
/// <see langword="select"/> or a sequence constructor. The variables are bound to the slots from <see cref="FirstSlot"/> on, in the order
/// of <see cref="Variables"/>.
/// </summary>
internal sealed class XsltCatchClause
{
    /// <summary>The namespace of the error codes of XPath and XSLT and of the <c>err:</c> variables.</summary>
    internal const string ErrorNamespace = "http://www.w3.org/2005/xqt-errors";

    /// <summary>The local names of the error variables, in slot order.</summary>
    internal static readonly string[] Variables =
    [
        "code",
        "description",
        "value",
        "module",
        "line-number",
        "column-number",
        "additional",
    ];

    /// <summary>The local names of the variables that only <c>xslt4</c> binds (XSLT 4.0), in slot order after <see cref="Variables"/>.</summary>
    internal static readonly string[] Xslt4Variables = ["stack-trace", "map"];

    private readonly (string? Namespace, string? Local)[]? _tests;
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly IQueryBinding _binding;
    private readonly QueryStaticScope _scope;
    private readonly bool _xslt4;

    internal XsltCatchClause(
        (string? Namespace, string? Local)[]? tests,
        QueryExpression? select,
        XsltBodyExecutable? body,
        int firstSlot,
        IQueryBinding binding,
        QueryStaticScope scope,
        bool xslt4 = false
    )
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(scope);

        _tests = tests;
        _select = select;
        _body = body;
        FirstSlot = firstSlot;
        _binding = binding;
        _scope = scope;
        _xslt4 = xslt4;
    }

    /// <summary>Gets the slot of <c>err:code</c>; the other variables follow.</summary>
    internal int FirstSlot { get; }

    /// <summary>Adds the slots that the value reads to a set.</summary>
    /// <param name="slots">The set.</param>
    internal void AddSlots(SlotSet slots)
    {
        ArgumentNullException.ThrowIfNull(slots);

        _ = slots.Add(_select).Add(_body);
    }

    /// <summary>Determines whether a problem is a dynamic error that <c>xsl:try</c> may catch.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns><see langword="true"/> for an evaluation error that is not a limit violation or a denied resource.</returns>
    internal static bool IsCatchable(in SchematronProblem problem) =>
        !problem.IsUncatchable
        && (
            problem.Code == SchematronDiagnosticCodes.EvaluationFailed
            || problem.Code == SchematronDiagnosticCodes.VariableUndefined
        );

    /// <summary>Determines whether the <c>errors</c> attribute matches the error of a problem.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns><see langword="true"/> when the clause has no <c>errors</c> attribute or one of its tests matches.</returns>
    internal bool Matches(in SchematronProblem problem)
    {
        if (_tests is null)
        {
            return true;
        }

        var uri = problem.ErrorNamespace ?? ErrorNamespace;
        var local = problem.Constraint ?? string.Empty;
        foreach (var (testUri, testLocal) in _tests)
        {
            if (
                (testUri is null || string.Equals(testUri, uri, StringComparison.Ordinal))
                && (testLocal is null || string.Equals(testLocal, local, StringComparison.Ordinal))
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Binds the error variables and runs the value into the sink.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="problem">The caught error.</param>
    /// <param name="sink">The destination.</param>
    /// <returns>The status of the run.</returns>
    internal QueryStatus Run(XsltFrame frame, in SchematronProblem problem, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        var location = problem.Location;
        var code = string.IsNullOrEmpty(problem.Constraint)
            ? "()"
            : $"QName({Literal(problem.ErrorNamespace ?? ErrorNamespace)}, {Literal(problem.Constraint)})";
        var line = location.Line > 0 ? location.Line.ToString(CultureInfo.InvariantCulture) : "()";
        var column = location.Column > 0 ? location.Column.ToString(CultureInfo.InvariantCulture) : "()";
        var module = string.IsNullOrEmpty(location.Source) ? "()" : Literal(location.Source);

        var trace = _xslt4 ? Trace(frame) : "()";

        // ponytail: the values are compiled per caught error because they differ every time; cache them if a hot path ever throws.
        if (
            !TryBind(frame, 0, code)
            || !TryBind(frame, 1, Literal(problem.Message))
            || !TryBind(frame, 2, "()")
            || !TryBind(frame, 3, module)
            || !TryBind(frame, 4, line)
            || !TryBind(frame, 5, column)
            || !TryBind(frame, 6, "()")
            || (_xslt4 && !TryBind(frame, 7, trace))
            || (
                _xslt4
                && !TryBind(
                    frame,
                    8,
                    $"map{{'code': {code}, 'description': {Literal(problem.Message)}, 'value': (), 'module': {module}, "
                        + $"'line-number': {line}, 'column-number': {column}, 'additional': (), 'stack-trace': {trace}}}"
                )
            )
        )
        {
            return QueryStatus.Problem;
        }

        return _select is null ? _body!.TryExecute(frame, sink) : frame.Run.TryEvaluate(_select, frame.Focus, sink);
    }

    // The frames of the stack at the failing point, innermost first: a map of module and line number each.
    private static string Trace(XsltFrame frame)
    {
        if (frame.Run is not IXsltFunctionRun { FunctionCalls: XsltFunctionHost host })
        {
            return "()";
        }

        var frames = host.Caller.CallDepth.TakeTrace();
        if (frames.Length == 0)
        {
            return "()";
        }

        var parts = new string[frames.Length];
        for (var i = 0; i < frames.Length; i++)
        {
            var module = string.IsNullOrEmpty(frames[i].Source) ? "()" : Literal(frames[i].Source);
            var line = frames[i].Line > 0 ? frames[i].Line.ToString(CultureInfo.InvariantCulture) : "()";
            parts[i] = $"map{{'module': {module}, 'line-number': {line}}}";
        }

        return "(" + string.Join(", ", parts) + ")";
    }

    private bool TryBind(XsltFrame frame, int variable, string text)
    {
        if (!_binding.TryCompile(text, QueryExpressionKind.Value, _scope, out var value, out var found))
        {
            _ = frame.Fail(in found);
            return false;
        }

        return frame.Run.TryBindVariable(FirstSlot + variable, value, frame.Focus) == QueryStatus.Ok;
    }

    private static string Literal(string? text) => $"'{string.Join("''", (text ?? string.Empty).Split((char)39))}'";
}
