namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;

/// <summary>The seam between the runner and an XPath engine; <c>Qt3Engine</c> binds the library to it.</summary>
internal interface IQt3Engine
{
    /// <summary>Evaluates the query of a case; an engine failure is returned as an error result, never thrown.</summary>
    /// <param name="testCase">The case.</param>
    /// <returns>The sequence, the error, or <see cref="EngineResult.NotBound"/>.</returns>
    EngineResult Evaluate(Qt3Case testCase);

    /// <summary>
    /// Gets a value indicating whether <c>assert-xml</c> ignores the white space that is only layout, in the expected XML and in the result: a text node of
    /// white space next to an element, outside <c>xml:space="preserve"</c>. The default compares the white space exactly; the XQuery 4.0 run opts in (#3577).
    /// </summary>
    bool IgnoresLayoutWhiteSpace => false;
}
