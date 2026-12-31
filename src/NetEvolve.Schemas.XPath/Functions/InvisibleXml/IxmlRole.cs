namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>What a symbol of a production contributes to the output.</summary>
internal enum IxmlRole : byte
{
    /// <summary>A nonterminal that becomes an element.</summary>
    Element,

    /// <summary>A nonterminal whose content moves into the parent.</summary>
    Hidden,

    /// <summary>A nonterminal that becomes an attribute.</summary>
    Attribute,

    /// <summary>An insertion: text that is not in the input.</summary>
    Insertion,

    /// <summary>A terminal whose character is part of the output.</summary>
    Show,

    /// <summary>A terminal whose character is dropped.</summary>
    Hide,
}
