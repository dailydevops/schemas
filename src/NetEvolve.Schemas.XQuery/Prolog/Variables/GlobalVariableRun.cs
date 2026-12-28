namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

/// <summary>
/// The state of one evaluation of a module with global variables. A variable is computed when it is first read and kept for the rest of the
/// evaluation, so its initializing expression runs once however often it is used, and a variable that nothing reads is not computed at all. The
/// run is the slot resolver of the variables of the context for the span of the evaluation; the compiled module holds no state, so it stays safe for
/// concurrent evaluation.
/// </summary>
internal sealed class GlobalVariableRun : IHostSlotResolver
{
    private readonly GlobalVariables _globals;
    private readonly XPathEvaluationContext _context;
    private readonly IHostSlotResolver? _outer;
    private readonly XPathFocus _initialFocus;
    private readonly int _slotStart;
    private readonly XdmSequence[] _values;
    private readonly VariableState[] _states;
    private readonly XdmSequence[] _externals;
    private readonly bool[] _externalBound;
    private int _active;

    /// <summary>Initializes a new instance of the <see cref="GlobalVariableRun"/> class.</summary>
    /// <param name="globals">The global variables of the module.</param>
    /// <param name="context">
    /// The evaluation context. The external values are read from its variables now, by expanded name, so that a range variable of the query that
    /// has the name of an external variable does not shadow it for the initializers; the focus is kept as the focus of the initializers.
    /// </param>
    /// <param name="slotStart">
    /// The number of the first slot of the variables, counted from <see cref="GlobalVariables.SlotBase"/>: zero for the program of the evaluation, and
    /// above the slots of every other program for a module that <c>fn:load-xquery-module</c> loaded, so that two programs never answer one slot.
    /// </param>
    public GlobalVariableRun(GlobalVariables globals, XPathEvaluationContext context, int slotStart = 0)
    {
        _globals = globals;
        _slotStart = slotStart;
        _context = context;
        _outer = context.Variables.SlotResolver;
        _initialFocus = context.Focus;
        var count = globals.Variables.Count;
        _values = new XdmSequence[count];
        _states = new VariableState[count];
        _externals = new XdmSequence[count];
        _externalBound = new bool[count];
        for (var i = 0; i < count; i++)
        {
            if (globals.Variables[i].Declaration.IsExternal)
            {
                _externalBound[i] = context.Variables.TryGet(globals.Variables[i].Name, out _externals[i]);
            }
        }
    }

    /// <summary>Makes the run the resolver of the context; dispose the returned scope when the evaluation ends.</summary>
    /// <returns>The scope.</returns>
    public Scope Enter()
    {
        _context.Variables.SlotResolver = this;
        return new Scope(this);
    }

    /// <inheritdoc/>
    public bool TryResolve(int slot, out XdmSequence value)
    {
        var index = slot - GlobalVariables.SlotBase - _slotStart;
        if (index < 0 || index >= _values.Length)
        {
            if (_outer is not null)
            {
                return _outer.TryResolve(slot, out value);
            }

            value = default;
            return false;
        }

        switch (_states[index])
        {
            case VariableState.Done:
                value = _values[index];
                return true;
            case VariableState.Running:
                // Static analysis rules a cycle out, so this is a defect of a later feature that reaches a variable through a function.
                throw XQueryErrors.CreateException(
                    "XQST0054",
                    $"The variable '{_globals.Variables[index].Declaration.Name.LocalName}' depends on itself.",
                    _globals.Variables[index].Declaration.Location.Offset,
                    _globals.Variables[index].Declaration.Location.Length
                );
            default:
                value = Compute(index);
                return true;
        }
    }

    private XdmSequence Compute(int index)
    {
        var variable = _globals.Variables[index];
        var location = variable.Declaration.Location;

        // The initializers of a chain of variables run inside each other, so the nesting is bounded like any other recursion.
        _context.Limits.ThrowIfTooDeep(_active + 1, new SourceSpan(location.Offset, location.Length));
        _states[index] = VariableState.Running;
        _active++;
        var completed = false;
        try
        {
            XdmSequence value;
            if (variable.Initializer is { } initializer)
            {
                // The initializer sees the initial focus of the query, not the focus of the expression that reads the variable.
                var current = _context.Focus;
                _context.RestoreFocus(in _initialFocus);
                try
                {
                    using var formats = DecimalFormatScope.Enter(_context, variable.Formats);
                    value = initializer.Evaluate(_context);
                }
                finally
                {
                    _context.RestoreFocus(in current);
                }
            }
            else if (_externalBound[index])
            {
                value = _externals[index];
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPDY0002, location.Offset, location.Length);
            }

            if (variable.Type is { } type && !type.Matches(value, _context.Annotations))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, location.Offset, location.Length);
            }

            _values[index] = value;
            _states[index] = VariableState.Done;
            completed = true;
            return value;
        }
        finally
        {
            // A failed computation is reset in a finally block, not in a catch-and-rethrow: a rethrow in every level of a deep chain nests the
            // exception dispatch of each level on the stack and spends the stack while the exception unwinds.
            if (!completed)
            {
                _states[index] = VariableState.None;
            }

            _active--;
        }
    }

    private enum VariableState : byte
    {
        None,
        Running,
        Done,
    }

    /// <summary>The span of an evaluation in which the run resolves the variables; it gives the previous resolver back.</summary>
    internal readonly struct Scope : IDisposable
    {
        private readonly GlobalVariableRun _run;

        internal Scope(GlobalVariableRun run) => _run = run;

        /// <inheritdoc/>
        public void Dispose() => _run._context.Variables.SlotResolver = _run._outer;
    }
}
