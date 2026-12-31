namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The values that the variables of the host had when one evaluation started. The static context of a host declares its variables by name and the
/// evaluation context binds them by name, so a body that read them by name would see the variable of whoever calls the function, such as a range variable of the
/// same name. The bodies of the functions read them from host slots instead, and this resolver answers the slots with the values read at the start, so a
/// function sees what the host bound and nothing that its callers bind later. The compiled module holds no state, so it stays safe for concurrent evaluation.
/// </summary>
internal sealed class HostVariableSnapshot : IHostSlotResolver
{
    /// <summary>The first host slot of a variable of the host; it lies beyond the slots of the global variables, which start at <see cref="Variables.GlobalVariables.SlotBase"/>.</summary>
    internal const int SlotBase = 0x5000_0000;

    private readonly XPathEvaluationContext _context;
    private readonly IHostSlotResolver? _outer;
    private readonly XdmSequence[] _values;
    private readonly bool[] _bound;

    /// <summary>Initializes a new instance of the <see cref="HostVariableSnapshot"/> class.</summary>
    /// <param name="names">The expanded names of the variables, by slot.</param>
    /// <param name="context">The evaluation context whose variables are read now.</param>
    public HostVariableSnapshot(XPathQName[] names, XPathEvaluationContext context)
    {
        _context = context;
        _outer = context.Variables.SlotResolver;
        _values = new XdmSequence[names.Length];
        _bound = new bool[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            _bound[i] = context.Variables.TryGet(names[i], out _values[i]);
        }
    }

    /// <summary>Makes the snapshot the resolver of the context; dispose the returned scope when the evaluation ends.</summary>
    /// <returns>The scope.</returns>
    public Scope Enter()
    {
        _context.Variables.SlotResolver = this;
        return new Scope(this);
    }

    /// <inheritdoc/>
    public bool IsPending(int slot) =>
        (uint)(slot - SlotBase) >= (uint)_values.Length && _outer is not null && _outer.IsPending(slot);

    /// <inheritdoc/>
    public bool TryResolve(int slot, out XdmSequence value)
    {
        var index = slot - SlotBase;
        if (index >= 0 && index < _values.Length)
        {
            value = _values[index];
            return _bound[index];
        }

        if (_outer is not null)
        {
            return _outer.TryResolve(slot, out value);
        }

        value = default;
        return false;
    }

    /// <summary>The span of an evaluation in which the snapshot resolves the variables; it gives the previous resolver back.</summary>
    internal readonly struct Scope : IDisposable
    {
        private readonly HostVariableSnapshot? _snapshot;

        internal Scope(HostVariableSnapshot snapshot) => _snapshot = snapshot;

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_snapshot is { } snapshot)
            {
                snapshot._context.Variables.SlotResolver = snapshot._outer;
            }
        }
    }
}
