namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// What a call of a named template needs to know about one parameter of the template before the template itself is compiled: the
/// expanded name (as the key of the variable scope), the name as written, and the flags that decide which static errors apply.
/// </summary>
internal readonly struct XsltTemplateParameterInfo
{
    internal XsltTemplateParameterInfo(
        string key,
        string name,
        bool required,
        bool tunnel,
        XsltParameterValueKind valueKind = XsltParameterValueKind.Expression
    )
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(name);

        Key = key;
        Name = name;
        Required = required;
        Tunnel = tunnel;
        ValueKind = valueKind;
    }

    /// <summary>Gets the expanded name of the parameter, in the form of the variable names of a scope.</summary>
    internal string Key { get; }

    /// <summary>Gets the name as written, for messages.</summary>
    internal string Name { get; }

    /// <summary>Gets a value indicating whether the parameter is <c>required="yes"</c>.</summary>
    internal bool Required { get; }

    /// <summary>Gets a value indicating whether the parameter is <c>tunnel="yes"</c>.</summary>
    internal bool Tunnel { get; }

    /// <summary>Gets how an extension instruction reads an attribute that supplies the parameter (XSLT 4.0, #2910).</summary>
    internal XsltParameterValueKind ValueKind { get; }
}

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
