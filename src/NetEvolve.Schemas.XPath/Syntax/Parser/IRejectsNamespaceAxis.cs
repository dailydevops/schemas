namespace NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// A marker for a host language front end whose grammar has no namespace axis (XQuery 1.0 does not require it): the parser then reads
/// <c>namespace::</c> as a syntax error, XPST0003, like any other name that is not an axis, and reports XQST0134 for a
/// <c>namespace-node()</c> step without an axis.
/// </summary>
internal interface IRejectsNamespaceAxis;
