namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>How the attribute of an extension instruction that invokes a named template is read, by the declared type of the parameter.</summary>
internal enum XsltParameterValueKind : byte
{
    /// <summary>An XPath expression converted with the coercion rules: no type, a non-atomic type, or an occurrence indicator.</summary>
    Expression = 0,

    /// <summary><c>xs:boolean</c> without an occurrence indicator: an attribute value template of yes, true, 1, no, false, or 0.</summary>
    Boolean = 1,

    /// <summary>Another atomic type without an occurrence indicator: an attribute value template cast from <c>xs:untypedAtomic</c>.</summary>
    Atomic = 2,
}
