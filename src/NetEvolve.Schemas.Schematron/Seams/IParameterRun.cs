namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// What a run offers to bind a caller value of a typed global <c>xsl:param</c> (XSLT 2.0 section 9.5, #795): the value is an untyped
/// atomic value and is converted to the <see langword="as"/> type of the parameter. The run of the XPath binding implements this interface too.
/// </summary>
internal interface IParameterRun : IQueryRun
{
    /// <summary>Converts <paramref name="value"/> to <paramref name="type"/> and binds it; a value that does not convert is XTTE0590.</summary>
    /// <param name="slot">The slot of the parameter.</param>
    /// <param name="value">The caller value.</param>
    /// <param name="type">The canonical type: <c>xs:string</c>, <c>xs:boolean</c>, <c>xs:double</c>, or <c>xs:integer</c>.</param>
    /// <param name="location">The location of the parameter, for the problem.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the value does not convert; the problem is <see cref="IQueryRun.GetProblem"/>.</returns>
    QueryStatus TryBindParameter(int slot, string value, string type, in DocumentLocation location);

    /// <summary>
    /// Converts an already built value by the function conversion rules of the sequence type that <paramref name="typeSource"/> carries
    /// and binds it (#392): the <see langword="as"/> types beyond the four atomic ones.
    /// </summary>
    /// <param name="slot">The slot of the variable.</param>
    /// <param name="value">The value; an untyped atomic value for a caller value, the child nodes for element content.</param>
    /// <param name="typeSource">An expression compiled in the scope of the declaration with the declared type.</param>
    /// <param name="constraint">The error code to report when the value does not convert.</param>
    /// <param name="location">The location of the declaration, for the problem.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the value does not convert; the problem is <see cref="IQueryRun.GetProblem"/>.</returns>
    QueryStatus TryBindConverted(
        int slot,
        in XdmSequence value,
        QueryExpression typeSource,
        string constraint,
        in DocumentLocation location
    );
}
