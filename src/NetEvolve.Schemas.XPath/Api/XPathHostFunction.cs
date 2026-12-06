namespace NetEvolve.Schemas.XPath.Api;

using System.Collections.Generic;

/// <summary>A function supplied by the host. Implementations must be stateless or thread-safe.</summary>
public abstract class XPathHostFunction
{
    /// <summary>Initializes a new instance of the <see cref="XPathHostFunction"/> class.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments; <see cref="int.MaxValue"/> for a variadic function.</param>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="minArity"/> is negative or <paramref name="maxArity"/> is below it.</exception>
    protected XPathHostFunction(XPathQName name, int minArity, int maxArity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minArity, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxArity, minArity);

        Name = name;
        MinArity = minArity;
        MaxArity = maxArity;
    }

    /// <summary>Gets the expanded name.</summary>
    public XPathQName Name { get; }

    /// <summary>Gets the minimum number of arguments.</summary>
    public int MinArity { get; }

    /// <summary>Gets the maximum number of arguments.</summary>
    public int MaxArity { get; }

    /// <summary>Gets the language versions in which the function is available; every version by default.</summary>
    public virtual XPathVersionMask Versions => XPathVersionMask.All;

    /// <summary>Gets the host slots the function needs; none by default.</summary>
    public virtual XPathHostRequirements HostRequirements => XPathHostRequirements.None;

    /// <summary>Gets the declared parameters, one per argument; empty by default.</summary>
    /// <value>
    /// Empty declares no types: every parameter is <c>item()*</c> and the function receives its arguments as evaluated. Otherwise the list
    /// holds one parameter per argument, or one per argument up to the last parameter, which then applies to every further argument of a
    /// variadic function; the count lies within <see cref="MinArity"/> and <see cref="MaxArity"/>. The engine converts each argument by the
    /// function conversion rules (XPath 2.0, 3.1.5) before <see cref="Invoke"/> runs.
    /// </value>
    /// <remarks>The list is read once per compiled call; an override must return the same list every time.</remarks>
    public virtual IReadOnlyList<XPathHostParameter> DeclaredParameters => [];

    /// <summary>Gets the declared static result type; <see langword="null"/> (no declaration) by default.</summary>
    /// <value>
    /// <see langword="null"/> keeps the pessimistic <c>item()*</c>. A declared type is the result type that the static signature of the
    /// function reports (the signature of a named function reference, for example <c>fn:typed#1</c>), which static typing from work package 5
    /// of the static typing design (#2334) onward relies on. It is a promise: the engine does not check the value that <see cref="Invoke"/>
    /// returns against it, so a function that returns another type makes later typing wrong.
    /// </value>
    /// <remarks>The value is read once per registration; an override must return the same value every time.</remarks>
    public virtual XPathHostResultType? DeclaredResultType => null;

    /// <summary>Invokes the function.</summary>
    /// <param name="invocation">The call: the arguments in, the result and a diagnostic out.</param>
    /// <returns>The status.</returns>
    public abstract XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation);
}
