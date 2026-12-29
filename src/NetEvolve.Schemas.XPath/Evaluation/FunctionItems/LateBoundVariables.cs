namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The host variables that had no value when an inline function was created: the function reads them from their slots when it is called,
/// because the variable that holds the function is still being computed at creation.
/// </summary>
internal sealed class LateBoundVariables
{
    /// <summary>Initializes a new instance of the <see cref="LateBoundVariables"/> class.</summary>
    /// <param name="variables">The variable table that holds the slots, the one of the evaluation that created the function.</param>
    /// <param name="late">The names and host slots of the variables.</param>
    public LateBoundVariables(XPathVariables variables, List<(XPathQName Name, int Slot)> late)
    {
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(late);

        Variables = variables;
        Names = new XPathQName[late.Count];
        Slots = new int[late.Count];
        for (var i = 0; i < Names.Length; i++)
        {
            Names[i] = late[i].Name;
            Slots[i] = late[i].Slot;
        }
    }

    /// <summary>Gets the variable table that holds the slots.</summary>
    public XPathVariables Variables { get; }

    /// <summary>Gets the names of the variables.</summary>
    public XPathQName[] Names { get; }

    /// <summary>Gets the host slots, parallel to <see cref="Names"/>.</summary>
    public int[] Slots { get; }
}
