namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.ContextItem;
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
    private XPathFocus _initialFocus;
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
            if (globals.Variables[i].Declaration is { IsExternal: true } and not ContextItemDeclaration)
            {
                _externalBound[i] = context.Variables.TryGet(globals.Variables[i].Name, out _externals[i]);
            }
        }
    }

    /// <summary>
    /// Makes the run the resolver of the context and, when a module declares the context item, gives the evaluation that item as its focus; dispose the
    /// returned scope when the evaluation ends.
    /// </summary>
    /// <returns>The scope.</returns>
    /// <param name="suppliedItemMismatch">
    /// The error code for a context item that the host supplied and that does not match a declared type, <see langword="null"/> for XPTY0004. An item that a
    /// declaration computes keeps XPTY0004 either way.
    /// </param>
    /// <exception cref="XPathException">
    /// The initial context item cannot be computed (XPDY0002), is not one item or does not match a declared type (XPTY0004, or <paramref name="suppliedItemMismatch"/> for an item of the host).
    /// </exception>
    public Scope Enter(XPathErrorCode? suppliedItemMismatch = null)
    {
        var hostFocus = _context.Focus;
        _context.Variables.SlotResolver = this;
        var scope = new Scope(this, hostFocus);
        try
        {
            EnterContextItem(suppliedItemMismatch);
        }
        catch
        {
            scope.Dispose();
            throw;
        }

        return scope;
    }

    // The initial context value (XQuery 3.0, section 4.15; XQuery 4.0, "Context Value Declaration"): the value of the declaration that has one or the item of
    // the host for an external declaration. An "item" declaration requires one item. XQuery 4.0 coerces the value to the type of the main module; then every
    // declared type of every module has to accept it, without a conversion. The expressions run without a focus, so they cannot read the item
    // that they define; a variable that they read is computed on the way, and a variable that needs the focus is an error.
    private void EnterContextItem(XPathErrorCode? suppliedItemMismatch)
    {
        var first = -1;
        var valued = -1;
        var itemRequired = false;
        CoercionPlan? coercion = null;
        for (var i = 0; i < _globals.Variables.Count; i++)
        {
            if (_globals.Variables[i].Declaration is not ContextItemDeclaration declaration)
            {
                continue;
            }

            first = first < 0 ? i : first;
            valued = declaration.Initializer is not null ? i : valued;
            itemRequired |= !declaration.IsValue;
            coercion ??= _globals.Variables[i].Coercion;
        }

        if (first < 0)
        {
            return;
        }

        var hostItem = _initialFocus.Item;
        var fromHost = false;
        XdmSequence value;
        if (valued >= 0 && (!_globals.Variables[valued].Declaration.IsExternal || hostItem is null))
        {
            value = Evaluate(valued, default);
            var declaration = (ContextItemDeclaration)_globals.Variables[valued].Declaration;
            if (!declaration.IsValue && value.Count != 1)
            {
                throw XPathErrors.Exception(
                    XPathErrorCodes.XPTY0004,
                    declaration.Location.Offset,
                    declaration.Location.Length
                );
            }
        }
        else if (hostItem is { } supplied)
        {
            value = XdmSequence.Create(supplied);
            fromHost = true;
        }
        else if (itemRequired)
        {
            // An external declaration without a default value, or a library module that constrains the type, and no item from the host.
            var location = _globals.Variables[first].Declaration.Location;
            throw XPathErrors.Exception(XPathErrorCodes.XPDY0002, location.Offset, location.Length);
        }
        else
        {
            // "declare context value" without any value leaves the context value absent; only an expression that reads it fails.
            return;
        }

        var mismatch = fromHost && suppliedItemMismatch is { } code ? code : XPathErrorCodes.XPTY0004;
        if (coercion is not null)
        {
            value = coercion.Coerce(value, _context.Annotations, _context.Limits, _context);
            if (value.Count > _context.Limits.MaxSequenceSize)
            {
                var location = _globals.Variables[first].Declaration.Location;
                throw XPathLimitErrors.SequenceSize(
                    _context.Limits.MaxSequenceSize,
                    new SourceSpan(location.Offset, location.Length)
                );
            }
        }

        foreach (var variable in _globals.Variables)
        {
            if (
                variable.Declaration is ContextItemDeclaration
                && variable.Type is { } type
                && !type.Matches(value, _context.Annotations)
            )
            {
                throw mismatch == XPathErrorCodes.XPTY0004
                    ? XPathErrors.Exception(
                        mismatch,
                        variable.Declaration.Location.Offset,
                        variable.Declaration.Location.Length
                    )
                    : new XPathException(
                        new XPathDiagnostic(
                            mismatch,
                            XPathErrorKind.Function,
                            "The context item does not match the type declared by the module.",
                            variable.Declaration.Location.Offset,
                            variable.Declaration.Location.Length
                        )
                    );
            }
        }

        _ = _context.EnterFixedFocus(value);
        _initialFocus = _context.Focus;
    }

    // Evaluates the initializer of a variable under a focus of its own; the initial focus of the variables that it reads is that focus too.
    private XdmSequence Evaluate(int index, XPathFocus focus)
    {
        var initializer = _globals.Variables[index].Initializer!;
        var previousInitial = _initialFocus;
        var current = _context.Focus;
        _initialFocus = focus;
        _context.RestoreFocus(in focus);
        try
        {
            using var formats = DecimalFormatScope.Enter(_context, _globals.Variables[index].Formats);
            return initializer.Evaluate(_context);
        }
        finally
        {
            _context.RestoreFocus(in current);
            _initialFocus = previousInitial;
        }
    }

    /// <inheritdoc/>
    public bool IsPending(int slot)
    {
        var index = slot - GlobalVariables.SlotBase - _slotStart;
        return index < 0 || index >= _values.Length
            ? _outer is not null && _outer.IsPending(slot)
            : _globals.IsSelfReferencing && _states[index] == VariableState.Running;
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
                // Under XQuery 1.0 static analysis rules a cycle out, so this is a defect of a later feature that reaches a variable through a function.
                throw Cycle(index);
            default:
                value = Compute(index);
                return true;
        }
    }

    private XPathException Cycle(int index)
    {
        var declaration = _globals.Variables[index].Declaration;
        var message = $"The variable '{declaration.Name.LocalName}' depends on itself.";
        return _globals.IsForwardReferencing
            ? VariableErrors.Create(
                VariableErrors.DynamicCycle,
                message,
                declaration.Location.Offset,
                declaration.Location.Length
            )
            : XQueryErrors.CreateException(
                "XQST0054",
                message,
                declaration.Location.Offset,
                declaration.Location.Length
            );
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
            if (_externalBound[index])
            {
                // The host value wins; the default value is not computed.
                value = _externals[index];
            }
            else if (variable.Initializer is not null)
            {
                // The initializer sees the initial focus of the query, not the focus of the expression that reads the variable.
                value = Evaluate(index, _initialFocus);
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPDY0002, location.Offset, location.Length);
            }

            if (variable.Coercion is { } plan && variable.Declaration is not ContextItemDeclaration)
            {
                value = plan.Coerce(value, _context.Annotations, _context.Limits, _context);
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
        private readonly XPathFocus _hostFocus;

        internal Scope(GlobalVariableRun run, XPathFocus hostFocus)
        {
            _run = run;
            _hostFocus = hostFocus;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _run._context.Variables.SlotResolver = _run._outer;
            _run._context.RestoreFocus(in _hostFocus);
        }
    }
}
