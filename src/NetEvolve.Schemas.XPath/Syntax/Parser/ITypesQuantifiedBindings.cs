namespace NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// A marker for a host language front end whose quantified expressions declare variable types in every version (XQuery 1.0, production
/// <c>QuantifiedExpr</c>): the parser then reads <c>as SequenceType</c> there before XPath 4.0 too.
/// </summary>
internal interface ITypesQuantifiedBindings;
