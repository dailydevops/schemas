namespace NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// Implemented by a host language front end whose grammar may have no namespace axis (the axis is optional in XQuery): the parser then reads
/// <c>namespace::</c> as a syntax error, XPST0003, like any other name that is not an axis, and reports XQST0134 for a
/// <c>namespace-node()</c> step without an axis.
/// </summary>
internal interface IRejectsNamespaceAxis
{
    /// <summary>Gets a value indicating whether the host language level has no namespace axis.</summary>
    bool RejectsNamespaceAxis { get; }
}
