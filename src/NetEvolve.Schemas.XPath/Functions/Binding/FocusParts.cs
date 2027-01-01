namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;

/// <summary>The parts of the focus that a function reads: the context item, the position, and the size.</summary>
[Flags]
internal enum FocusParts
{
    /// <summary>No part.</summary>
    None = 0,

    /// <summary>The context item.</summary>
    Item = 1,

    /// <summary>The context position.</summary>
    Position = 2,

    /// <summary>The context size.</summary>
    Size = 4,

    /// <summary>Every part.</summary>
    All = Item | Position | Size,
}
