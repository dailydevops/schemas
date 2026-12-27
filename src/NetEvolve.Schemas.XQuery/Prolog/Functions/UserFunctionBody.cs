namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The compiled body of a user-defined function. The body is bound after the function was declared, because a call that is compiled earlier (a
/// forward reference, a recursive call, a variable initializer) holds the function before its body exists; the holder is shared by every copy of the function.
/// </summary>
internal sealed class UserFunctionBody
{
    /// <summary>Gets or sets the compiled body, <see langword="null"/> until the module is compiled.</summary>
    public XPathExpression? Expression { get; set; }
}
