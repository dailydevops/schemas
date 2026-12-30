namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a try/catch expression: the target is evaluated, and a dynamic error or type error it raises is handled by the
/// first catch clause with a matching name test, with the <c>err:</c> variables bound for that clause only.
/// </summary>
/// <remarks>
/// Cancellation is no <see cref="XPathException"/>, so it is never caught. An error of the engine, which is every breach of a limit, is not caught
/// either, so a query cannot swallow a limit of the host. The error that computing a global variable raises on its first read inside the target
/// is not caught, because the specification catches the errors of the target only and not those of a binding made outside it.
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
    ];

    private readonly ExecutableNode _target;
    private readonly Clause[] _catches;
    private readonly XPathQName[] _variables;

    /// <summary>Initializes a new instance of the <see cref="TryCatchNode"/> class.</summary>
    /// <param name="target">The target of the try clause.</param>
    /// <param name="catches">The catch clauses in source order.</param>
    public TryCatchNode(ExecutableNode target, Clause[] catches)
    {
        _target = target;
        _catches = catches;
        _variables = new XPathQName[VariableNames.Length];
        for (var i = 0; i < _variables.Length; i++)
        {
            _variables[i] = Variable(VariableNames[i]);
        }
    }

    /// <summary>Gets the local names of the <c>err:</c> variables in the order of binding.</summary>
    internal static IReadOnlyList<string> ErrorVariableNames => VariableNames;

    /// <summary>Gets the expanded name of an <c>err:</c> variable.</summary>
    /// <param name="localName">The local name.</param>
    /// <returns>The expanded name.</returns>
    internal static XPathQName Variable(string localName) => new(XPathErrorCode.StandardNamespace, localName);

    /// <inheritdoc />
    /// <remarks>Only the catch clauses are marked: a deferred call of the target would run outside the try.</remarks>
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer)
    {
        foreach (var clause in _catches)
        {
            clause.Result.MarkTailCalls(canDefer);
        }
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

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

    private XdmSequence Handle(XPathEvaluationContext context, Clause clause, XPathException failure)
    {
        var code = failure.Diagnostic.QName;
        var message = failure.Diagnostic.Message;
        var values = new XdmSequence[VariableNames.Length];
        values[0] = XdmSequence.Create(
            XdmItem.FromQName(
                new XdmQName(new XsdQName(code.Namespace.Length == 0 ? null : code.Namespace, code.LocalName), null)
            )
        );

        // fn:error substitutes the text of the code when it has no description, so that is no description.
        values[1] = string.Equals(message, code.ToString(), StringComparison.Ordinal)
            ? XdmSequence.Empty
            : XdmSequence.Create(XdmItem.FromString(message));
        values[2] = failure.ErrorObject ?? XdmSequence.Empty;

        // The run-time errors carry no position, and a position would belong to the module that raised the error, so these are empty.
        var variables = context.Variables;
        var shadowed = new bool[values.Length];
        var previous = new XdmSequence[values.Length];
        for (var i = 0; i < values.Length; i++)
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
            for (var i = 0; i < values.Length; i++)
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

        public bool Contains(XPathException exception) => _raised is not null && _raised.Contains(exception);
    }
}
