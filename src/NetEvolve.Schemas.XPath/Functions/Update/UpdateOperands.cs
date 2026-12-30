namespace NetEvolve.Schemas.XPath.Functions.Update;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The operands of the actions for one selected node.</summary>
internal sealed class UpdateOperands
{
    internal bool Delete { get; set; }

    internal List<XdmItem> InsertBefore { get; set; } = [];

    internal List<XdmItem>? Replace { get; set; }

    internal XdmSequence? ReplaceValue { get; set; }

    internal XdmSequence? Rename { get; set; }

    internal List<XdmItem> InsertAfter { get; set; } = [];
}
