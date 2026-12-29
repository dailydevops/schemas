namespace NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// A marker for a host language front end whose grammar has annotations (XQuery 3.0, section 4.15): the parser then reads
/// <c>%Name(literals)</c> in front of an inline function and a function test, from XPath 3.0 on, and keeps them on the node. Without the marker a
/// <c>%</c> is a syntax error, XPST0003, as before. The parser does not check an annotation; the host does, because the checks need its static context.
/// </summary>
internal interface IAcceptsAnnotations;
