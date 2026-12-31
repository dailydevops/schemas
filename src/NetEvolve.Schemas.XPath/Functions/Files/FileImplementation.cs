namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The body of a function of the module: the policy of the host, the converted arguments in, the result out.</summary>
/// <param name="context">The evaluation context, which holds the limits.</param>
/// <param name="policy">The policy of the host; never <see langword="null"/>.</param>
/// <param name="arguments">The arguments after the function conversion, one sequence each; a parameter with a default that the call left out is not in the list.</param>
/// <returns>The result.</returns>
internal delegate XdmSequence FileImplementation(
    XPathEvaluationContext context,
    XPathFileAccess policy,
    ReadOnlySpan<XdmSequence> arguments
);
