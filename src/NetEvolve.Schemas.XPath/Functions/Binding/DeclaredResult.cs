namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System.Runtime.InteropServices;
using NetEvolve.Schemas.XPath.Types;

/// <summary>The result type that a registration declares for a range of arities of one function.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct DeclaredResult
{
    /// <summary>Initializes a new instance of the <see cref="DeclaredResult"/> struct.</summary>
    /// <param name="minArity">The smallest number of arguments the declaration covers.</param>
    /// <param name="maxArity">The largest number of arguments the declaration covers.</param>
    /// <param name="type">The result type.</param>
    public DeclaredResult(int minArity, int maxArity, SequenceTypeInfo type)
    {
        MinArity = minArity;
        MaxArity = maxArity;
        Type = type;
    }

    /// <summary>Gets the smallest number of arguments the declaration covers.</summary>
    public int MinArity { get; }

    /// <summary>Gets the largest number of arguments the declaration covers.</summary>
    public int MaxArity { get; }

    /// <summary>Gets the result type.</summary>
    public SequenceTypeInfo Type { get; }
}
