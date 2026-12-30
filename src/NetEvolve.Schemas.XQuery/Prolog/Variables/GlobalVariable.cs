namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

/// <summary>A global variable of a module after its declaration was compiled: the expanded name, the host slot that references to it read, and how its value comes about.</summary>
internal sealed class GlobalVariable
{
    /// <summary>Initializes a new instance of the <see cref="GlobalVariable"/> class.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="index">The position among the global variables of the module, which is the declaration order.</param>
    public GlobalVariable(VariableDeclaration declaration, XPathQName name, int index)
    {
        Declaration = declaration;
        Name = name;
        Index = index;
    }

    /// <summary>Gets the declaration.</summary>
    public VariableDeclaration Declaration { get; }

    /// <summary>Gets a value indicating whether the variable is <c>%private</c>: a module that imports its module does not see it (XQuery 3.0, section 4.14).</summary>
    public bool IsPrivate { get; internal set; }

    /// <summary>Gets the expanded name.</summary>
    public XPathQName Name { get; }

    /// <summary>Gets the position among the global variables of the module, which is the declaration order.</summary>
    public int Index { get; }

    /// <summary>
    /// Gets the number of global variables that the modules in front of this one in the program hold: the host slot of a variable is unique across the
    /// modules of a program, so a library module and the module that imports it never share a slot. It is zero for a single module.
    /// </summary>
    public int SlotOffset { get; internal set; }

    /// <summary>Gets the host slot that a reference to the variable reads.</summary>
    public int Slot => GlobalVariables.SlotBase + SlotOffset + Index;

    /// <summary>Gets the host variable slots and the functions that the initializing expression reads.</summary>
    public HashSet<object> References { get; } = [];

    /// <summary>Gets the matcher of the declared type, <see langword="null"/> when the declaration has none.</summary>
    public SequenceTypeMatcher? Type { get; internal set; }

    /// <summary>Gets the coercion to the declared type of the context value declaration of an XQuery 4.0 main module, <see langword="null"/> for every other variable.</summary>
    public CoercionPlan? Coercion { get; internal set; }

    /// <summary>Gets the compiled initializing expression, <see langword="null"/> for an external variable.</summary>
    public XPathExpression? Initializer { get; internal set; }

    /// <summary>Gets the decimal formats of the module that declares the variable, <see langword="null"/> when it declares none; the initializer runs with them.</summary>
    public DecimalFormatTable? Formats { get; internal set; }
}
