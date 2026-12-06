#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the validate-then-query result (design #52, phase 4)

namespace NetEvolve.Schemas.Xsd;

using System;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The outcome of <see cref="XsdXPathExtensions.ValidateAndQuery"/>: the validation result and, for a valid instance, the value of the expression.</summary>
/// <remarks>The nodes of <see cref="Value"/> belong to the annotated tree of <see cref="Validation"/>.</remarks>
public sealed class XsdQueryResult
{
    internal XsdQueryResult(XsdAnnotatedResult validation, XdmSequence value, bool isEvaluated)
    {
        ArgumentNullException.ThrowIfNull(validation);

        Validation = validation;
        Value = value;
        IsEvaluated = isEvaluated;
    }

    /// <summary>Gets the validation result with the annotated tree.</summary>
    public XsdAnnotatedResult Validation { get; }

    /// <summary>Gets the value of the expression; empty when <see cref="IsEvaluated"/> is <see langword="false"/>.</summary>
    public XdmSequence Value { get; }

    /// <summary>Gets a value indicating whether the expression was evaluated, which it is only for a valid instance.</summary>
    public bool IsEvaluated { get; }
}
