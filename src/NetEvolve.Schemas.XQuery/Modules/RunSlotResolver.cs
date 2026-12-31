namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Prolog.Variables;

/// <summary>
/// The slot resolver while a function of a loaded module runs: the variables of the module first, then whatever resolved slots before the call, so a function
/// item that the caller handed to the module still reads the variables of its own program.
/// </summary>
internal sealed class RunSlotResolver : IHostSlotResolver
{
    private readonly GlobalVariableRun _run;
    private readonly IHostSlotResolver? _outer;

    /// <summary>Initializes a new instance of the <see cref="RunSlotResolver"/> class.</summary>
    /// <param name="run">The variables of the loaded module.</param>
    /// <param name="outer">The resolver that was in force at the call, <see langword="null"/> for none.</param>
    public RunSlotResolver(GlobalVariableRun run, IHostSlotResolver? outer)
    {
        _run = run;
        _outer = outer;
    }

    /// <inheritdoc/>
    public bool IsPending(int slot) => _run.IsPending(slot) || (_outer is not null && _outer.IsPending(slot));

    /// <inheritdoc/>
    public bool TryResolve(int slot, out XdmSequence value)
    {
        if (_run.TryResolve(slot, out value))
        {
            return true;
        }

        if (_outer is not null)
        {
            return _outer.TryResolve(slot, out value);
        }

        value = default;
        return false;
    }
}
