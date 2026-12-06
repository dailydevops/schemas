namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Collections.Generic;

/// <summary>What a registration file receives: it adds the functions of its group, and nothing else.</summary>
internal sealed class FunctionCatalogBuilder
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private readonly List<XPathFunction> _functions = [];

    // The index of the first function of the group that is registering, so that a declaration never reaches the function of another group.
    private int _groupStart;

    internal FunctionCatalogBuilder() { }

    internal void BeginGroup() => _groupStart = _functions.Count;

    /// <summary>Adds a function of the group.</summary>
    /// <param name="function">The function.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
    public void Add(XPathFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);

        _functions.Add(function);
    }

    /// <summary>Declares the result type of the functions that the running group has added so far, for the arities they share with the range.</summary>
    /// <param name="localName">The local name of the function in the function namespace.</param>
    /// <param name="result">The result type in the notation of the Functions and Operators, for example <c>xs:string?</c>.</param>
    /// <param name="minArity">The smallest number of arguments the declaration covers.</param>
    /// <param name="maxArity">The largest number of arguments the declaration covers; <see cref="int.MaxValue"/> covers every further arity.</param>
    /// <exception cref="System.ArgumentException"><paramref name="localName"/> or <paramref name="result"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="System.InvalidOperationException"><paramref name="result"/> is not a sequence type, or no function of the group has this name and an arity within the range.</exception>
    /// <remarks>A function that declares no result stays at the pessimistic default <c>item()*</c>.</remarks>
    public void Declare(string localName, string result, int minArity = 0, int maxArity = int.MaxValue)
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);

        var type = DeclaredResultTypes.Bind(result);
        var matched = false;
        for (var i = _groupStart; i < _functions.Count; i++)
        {
            var function = _functions[i];
            var from = Math.Max(minArity, function.MinArity);
            var to = Math.Min(maxArity, function.MaxArity);
            if (
                from <= to
                && string.Equals(function.Name.LocalName, localName, StringComparison.Ordinal)
                && string.Equals(function.Name.NamespaceName, FunctionNamespace, StringComparison.Ordinal)
            )
            {
                function.DeclareResult(from, to, type);
                matched = true;
            }
        }

        if (!matched)
        {
            throw new InvalidOperationException($"The group has no function fn:{localName} for the arity range.");
        }
    }

    internal FunctionRegistry Build() => FunctionRegistry.Create(_functions);
}
