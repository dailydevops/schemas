namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The stylesheet functions of a compiled schema by expanded name and arity (XSLT 2.0 section 10.3: functions are not polymorphic, so
/// the arity is part of the key). Immutable and thread-safe; it is created by <see cref="XsltFunctionTableBuilder"/>.
/// </summary>
internal sealed class XsltFunctionTable
{
    private readonly Dictionary<(string Owner, XPathQName Name), XsltFunctionComponent[]> _byName;

    internal XsltFunctionTable(
        Dictionary<(string Owner, XPathQName Name), XsltFunctionComponent[]> byName,
        int count,
        int slotEnd = 0
    )
    {
        ArgumentNullException.ThrowIfNull(byName);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 0);

        _byName = byName;
        Count = count;
        SlotEnd = slotEnd;
        foreach (var overloads in byName.Values)
        {
            foreach (var function in overloads)
            {
                SlotEnd = Math.Max(SlotEnd, function.SlotBase + function.SlotCount);
            }
        }
    }

    /// <summary>Gets the number of functions.</summary>
    internal int Count { get; }

    /// <summary>Gets the first slot above every slot of every function, which a global with a sequence constructor may use (#1160).</summary>
    internal int SlotEnd { get; }

    /// <summary>Finds the function a call with an arity resolves to.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="function">The function when the result is <see langword="true"/>.</param>
    /// <param name="owner">The owner that declared the function: empty for the principal module, the package otherwise (DEF-13).</param>
    /// <returns><see langword="true"/> when a function of that owner has that name and an arity range that holds the arity.</returns>
    internal bool TryGet(in XPathQName name, int arity, out XsltFunctionComponent function, string owner = "")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(arity, 0);

        if (_byName.TryGetValue((owner, name), out var overloads))
        {
            for (var i = 0; i < overloads.Length; i++)
            {
                if (arity >= overloads[i].MinArity && arity <= overloads[i].Arity)
                {
                    function = overloads[i];
                    return true;
                }
            }
        }

        function = null!;
        return false;
    }
}
