namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a try/catch expression: the target is evaluated, and a dynamic error or type error it raises is handled by the
/// first catch clause with a matching name test, with the <c>err:</c> variables bound for that clause only. A finally clause (XQuery 4.0) is
/// evaluated after both, on success and on any failure.
/// </summary>
/// <remarks>
/// Cancellation is no <see cref="XPathException"/>, so it is never caught. An error of the engine, which is every breach of a limit, is not caught
/// either, so a query cannot swallow a limit of the host. The error that computing a global variable raises on its first read inside the target
/// is not caught, because the specification catches the errors of the target only and not those of a binding made outside it.
/// The finally clause also runs on a limit breach, on cancellation, and on an exception of the host, but an error it raises then is dropped, so it cannot replace them.
/// <c>err:stack-trace</c> is always empty, so no internals of the engine reach a query. Under XQuery 4.0 <c>err:module</c>, <c>err:line-number</c>, and <c>err:column-number</c>
/// hold the location of a library module and the position of the start of the function body or of the try target that the error came through.
/// </remarks>
internal sealed class TryCatchNode : ExecutableNode
{
    private static readonly string[] VariableNames =
    [
        "code",
        "description",
        "value",
        "module",
        "line-number",
        "column-number",
        "additional",
        "stack-trace",
        "map",
    ];

    // The keys of fn:error-details-record in its order; each is the local name of a variable.
    private static readonly int[] MapOrder = [0, 1, 2, 3, 4, 5, 7, 6];

    private static readonly LabeledRecordType ErrorDetails = BuiltInRecordTypes.TryGet(
        new XPathQName("http://www.w3.org/2005/xpath-functions", "error-details-record"),
        out var type
    )
        ? type
        : throw new InvalidOperationException("The built-in record type fn:error-details-record is not defined.");

    // Set while a finally clause runs on behalf of a host failure: a further one below it skips its own finally clause,
    // because a recursion in both try and finally would otherwise do exponential work after the recursion limit.
    [ThreadStatic]
    private static bool _unwinding;

    private readonly ExecutableNode? _finally;
    private readonly ExecutableNode _target;
    private readonly Clause[] _catches;
    private readonly XPathQName[] _variables;
    private readonly ErrorPosition? _fallbackPosition;

    /// <summary>Initializes a new instance of the <see cref="TryCatchNode"/> class.</summary>
    /// <param name="target">The target of the try clause.</param>
    /// <param name="catches">The catch clauses in source order.</param>
    /// <param name="finally">The finally clause, or <see langword="null"/>.</param>
    /// <param name="variableCount">The number of <c>err:</c> variables of the language level.</param>
    /// <param name="fallbackPosition">Where an error is reported that no expression below the target located, <see langword="null"/> when the level reports no positions.</param>
    internal TryCatchNode(
        ExecutableNode target,
        Clause[] catches,
        ExecutableNode? @finally,
        int variableCount,
        ErrorPosition? fallbackPosition = null
    )
    {
        _fallbackPosition = fallbackPosition;
        _finally = @finally;
        _target = target;
        _catches = catches;
        _variables = new XPathQName[variableCount];
        for (var i = 0; i < _variables.Length; i++)
        {
            _variables[i] = Variable(VariableNames[i]);
        }
    }

    /// <summary>The number of leading <c>err:</c> variables that XQuery 3.0 and 3.1 know.</summary>
    internal const int VariableCount30 = 7;

    /// <summary>Gets the local names of the <c>err:</c> variables in the order of binding.</summary>
    internal static IReadOnlyList<string> ErrorVariableNames => VariableNames;

    /// <summary>Gets the expanded name of an <c>err:</c> variable.</summary>
    /// <param name="localName">The local name.</param>
    /// <returns>The expanded name.</returns>
    internal static XPathQName Variable(string localName) => new(XPathErrorCode.StandardNamespace, localName);

    /// <inheritdoc />
    /// <remarks>
    /// Only the catch clauses are marked: a deferred call of the target would run outside the try. With a finally clause nothing is marked,
    /// because a deferred call would run after it.
    /// </remarks>
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer)
    {
        if (_finally is not null)
        {
            return;
        }

        foreach (var clause in _catches)
        {
            clause.Result.MarkTailCalls(canDefer);
        }
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_finally is null)
        {
            return EvaluateCatches(context);
        }

        var focus = context.Focus;
        var result = XdmSequence.Empty;
        ExceptionDispatchInfo? pending = null;
        var hostFailure = false;
        try
        {
            result = EvaluateCatches(context);
        }
        catch (Exception exception)
        {
            pending = ExceptionDispatchInfo.Capture(exception);
            hostFailure = IsHostFailure(exception);
        }

        // The finally clause runs outside the catch block: inside it, the stack of the failure would not be unwound yet.
        if (hostFailure)
        {
            RunFinallyAfterHostFailure(context, in focus);
        }
        else
        {
            // An error of the finally clause replaces the pending one.
            RunFinally(context, in focus);
        }

        pending?.Throw();
        return result;
    }

    private void RunFinally(XPathEvaluationContext context, in XPathFocus focus)
    {
        context.RestoreFocus(in focus);
        if (!_finally!.Evaluate(context).IsEmpty)
        {
            throw new XPathException("XQTY0153", "The finally clause must yield the empty sequence.", null);
        }
    }

    // Everything that is no error of the query: cancellation, a breach of a limit, or an exception of the host.
    private static bool IsHostFailure(Exception exception) => !(exception is XPathException error && IsCaught(error));

    private void RunFinallyAfterHostFailure(XPathEvaluationContext context, in XPathFocus focus)
    {
        if (_unwinding)
        {
            return;
        }

        _unwinding = true;
        try
        {
            RunFinally(context, in focus);
        }
        catch (XPathException)
        {
            // Dropped: the caller rethrows the failure of the host.
        }
        finally
        {
            _unwinding = false;
        }
    }

    private XdmSequence EvaluateCatches(XPathEvaluationContext context)
    {
        var variables = context.Variables;
        var resolver = variables.SlotResolver;
        var guard = resolver is null ? null : new BindingGuard(resolver);
        var focus = context.Focus;
        XPathException failure;
        Clause? clause;
        if (guard is not null)
        {
            variables.SlotResolver = guard;
        }

        try
        {
            return _target.Evaluate(context);
        }
        catch (XPathException exception) when (IsCaught(exception) && !(guard?.Contains(exception) ?? false))
        {
            clause = Find(exception);
            if (clause is null)
            {
                throw;
            }

            failure = exception;
        }
        finally
        {
            if (guard is not null)
            {
                variables.SlotResolver = resolver;
            }
        }

        context.RestoreFocus(in focus);
        return Handle(context, clause, failure);
    }

    // A code that the engine itself raises for a limit has the namespace of the engine and its kind; the range size is the one limit with a code of the standard namespace.
    internal static bool IsCaught(XPathException exception)
    {
        var diagnostic = exception.Diagnostic;
        var code = diagnostic.QName;
        return code.LocalName.Length != 0
            && !(diagnostic.Kind == XPathErrorKind.Engine && code.Namespace == XPathLimitErrors.EngineNamespace)
            && code != XPathLimitErrors.RangeSizeExceeded;
    }

    private Clause? Find(XPathException exception)
    {
        var code = exception.Diagnostic.QName;
        foreach (var clause in _catches)
        {
            if (clause.Matches(code))
            {
                return clause;
            }
        }

        return null;
    }

    // The prefix of the name that fn:error was given, else `err` for a code of the standard error namespace, which every error of the engine has.
    private static string? PrefixOf(XPathException failure, XPathErrorCode code) =>
        failure.CodePrefix is { Length: > 0 } prefix ? prefix
        : string.Equals(code.Namespace, XPathErrorCode.StandardNamespace, StringComparison.Ordinal) ? "err"
        : null;

    private XdmSequence Handle(XPathEvaluationContext context, Clause clause, XPathException failure)
    {
        var code = failure.Diagnostic.QName;
        var message = failure.Diagnostic.Message;
        var values = new XdmSequence[VariableNames.Length];
        values[0] = XdmSequence.Create(
            XdmItem.FromQName(
                new XdmQName(
                    new XsdQName(code.Namespace.Length == 0 ? null : code.Namespace, code.LocalName),
                    PrefixOf(failure, code)
                )
            )
        );

        // fn:error substitutes the text of the code when it has no description, so that is no description.
        values[1] = string.Equals(message, code.ToString(), StringComparison.Ordinal)
            ? XdmSequence.Empty
            : XdmSequence.Create(XdmItem.FromString(message));
        values[2] = failure.ErrorObject ?? XdmSequence.Empty;

        // XQuery 3.x binds the position variables empty. XQuery 4.0 reports the position of the innermost function body that the error left, or else of the
        // target of this try expression, in the module that holds it: the granularity is that of a body or a target, not of the expression that failed.
        // $err:module stays empty for the main module, which has no location of its own.
        var variables = context.Variables;
        var count = _variables.Length;
        if (count > VariableCount30)
        {
            var located = failure.Position ?? _fallbackPosition;
            if (located is { } position)
            {
                if (position.Module is { Length: > 0 } module)
                {
                    values[3] = XdmSequence.Create(XdmItem.FromString(module));
                }

                values[4] = XdmSequence.Create(XdmItem.FromInteger(position.Line));
                values[5] = XdmSequence.Create(XdmItem.FromInteger(position.Column));
            }

            // $err:map is the last variable and holds all the others.
            var map = XdmMap.Empty;
            foreach (var index in MapOrder)
            {
                map = map.Put(XdmItem.FromString(VariableNames[index]), values[index]);
            }

            values[count - 1] = XdmSequence.Create(XdmItem.FromFunction(map.WithLabel(ErrorDetails)));
        }

        var shadowed = new bool[count];
        var previous = new XdmSequence[count];
        for (var i = 0; i < count; i++)
        {
            shadowed[i] = variables.TryGet(_variables[i], out previous[i]);
            variables.Set(_variables[i], values[i]);
        }

        try
        {
            return clause.Result.Evaluate(context);
        }
        finally
        {
            for (var i = 0; i < count; i++)
            {
                if (shadowed[i])
                {
                    variables.Set(_variables[i], previous[i]);
                }
                else
                {
                    variables.Remove(_variables[i]);
                }
            }
        }
    }

    /// <summary>One catch clause: the name tests with their prefixes expanded and the expression.</summary>
    /// <param name="tests">The name tests.</param>
    /// <param name="result">The expression of the clause.</param>
    internal sealed class Clause(CatchNameTest.ResolvedCatchTest[] tests, ExecutableNode result)
    {
        /// <summary>Gets the expression of the clause.</summary>
        public ExecutableNode Result { get; } = result;

        /// <summary>Determines whether one of the name tests matches an error code.</summary>
        /// <param name="code">The error code.</param>
        /// <returns><see langword="true"/> when the clause handles the error.</returns>
        public bool Matches(XPathErrorCode code)
        {
            foreach (var test in tests)
            {
                if (test.Matches(code))
                {
                    return true;
                }
            }

            return false;
        }
    }

    // Reads of the host slots that compute a value on first use, such as a global variable, pass through here: an error they raise comes from the binding, which is outside the target.
    private sealed class BindingGuard(IHostSlotResolver inner) : IHostSlotResolver
    {
        private List<XPathException>? _raised;

        public bool TryResolve(int slot, out XdmSequence value)
        {
            try
            {
                return inner.TryResolve(slot, out value);
            }
            catch (XPathException exception)
            {
                (_raised ??= []).Add(exception);
                throw;
            }
        }

        public bool IsPending(int slot) => inner.IsPending(slot);

        public bool Contains(XPathException exception) => _raised is not null && _raised.Contains(exception);
    }
}
