namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

/// <summary>
/// The compiled body of a user-defined function. The body is bound after the function was declared, because a call that is compiled earlier (a
/// forward reference, a recursive call, a variable initializer) holds the function before its body exists; the holder is shared by every copy of the function.
/// </summary>
internal sealed class UserFunctionBody
{
    /// <summary>Gets or sets the compiled body, <see langword="null"/> until the module is compiled.</summary>
    public XPathExpression? Expression { get; set; }

    /// <summary>Gets or sets the decimal formats of the module that declares the function, <see langword="null"/> when it declares none; the body runs with them.</summary>
    public DecimalFormatTable? Formats { get; set; }

    /// <summary>
    /// Gets or sets the module of the function and the offset of its body in it, which an error that leaves the body unlocated is reported at (XQuery 4.0);
    /// <see langword="null"/> at the levels that report no positions.
    /// </summary>
    public ErrorPositionSource? Positions { get; set; }

    /// <summary>Gets or sets the offset of the body expression in its module.</summary>
    public int BodyOffset { get; set; }

    /// <summary>Gets the host variable slots and the functions that the body reads.</summary>
    public HashSet<object> References { get; } = [];

    /// <summary>
    /// Gets or sets the compiled default value of each parameter, one entry per declared parameter (<see langword="null"/> for a required one), or
    /// <see langword="null"/> when the function has no default value.
    /// </summary>
    public XPathExpression?[]? Defaults { get; set; }
}
