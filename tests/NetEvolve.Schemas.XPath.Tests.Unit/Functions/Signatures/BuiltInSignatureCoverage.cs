namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Signatures;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;

/// <summary>Finds the built-in functions whose signature still reports the pessimistic default <c>item()*</c>.</summary>
internal static class BuiltInSignatureCoverage
{
    private static readonly Dictionary<string, string> Prefixes = new(StringComparer.Ordinal)
    {
        ["http://www.w3.org/2005/xpath-functions"] = "fn",
        ["http://www.w3.org/2005/xpath-functions/map"] = "map",
        ["http://www.w3.org/2005/xpath-functions/array"] = "array",
        ["http://www.w3.org/2005/xpath-functions/math"] = "math",
        ["http://www.w3.org/2001/XMLSchema"] = "xs",
    };

    /// <summary>
    /// Lists the built-in functions that declare no result type for any of their arities, as <c>family|prefix:local#min-max</c>, sorted
    /// by ordinal comparison. The family is the folder of the function; a function that two registrations share (one per language
    /// version) is listed once.
    /// </summary>
    internal static string[] OnTheDefault() =>
        FunctionCatalog
            .Default.Registry.BuiltInFunctions.Where(function => IsOnTheDefault(function))
            .Select(function =>
            {
                var family = function.GetType().Namespace!.Split('.')[^1];
                var prefix = Prefixes.TryGetValue(function.Name.NamespaceName, out var known)
                    ? known
                    : function.Name.NamespaceName;
                var max =
                    function.MaxArity == int.MaxValue ? "n" : function.MaxArity.ToString(CultureInfo.InvariantCulture);
                return $"{family}|{prefix}:{function.Name.LocalName}#{function.MinArity}-{max}";
            })
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static bool IsOnTheDefault(XPathFunction function)
    {
        var last = function.MaxArity == int.MaxValue ? function.MinArity + 2 : function.MaxArity;
        for (var arity = function.MinArity; arity <= last; arity++)
        {
            if (!ReferenceEquals(NamedFunction.SignatureOf(function, arity).Result, SequenceTypeInfo.AnyItems))
            {
                return false;
            }
        }

        return true;
    }
}
