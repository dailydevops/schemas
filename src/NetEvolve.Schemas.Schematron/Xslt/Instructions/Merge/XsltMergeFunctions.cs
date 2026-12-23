namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using System;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Creates the functions of the merge instruction for a binding: <c>current-merge-group</c> and <c>current-merge-key</c> belong to
/// XSLT 3.0 (section 15.6), so only the binding <c>xslt3</c> has them.
/// </summary>
internal static class XsltMergeFunctions
{
    /// <summary>Creates the functions of a binding.</summary>
    /// <param name="binding">The binding.</param>
    /// <returns>The two functions for <c>xslt3</c>, none for any other binding.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="binding"/> is <see langword="null"/>.</exception>
    internal static XPathHostFunction[] Create(IQueryBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);

        return XPathQueryBinding.IsXslt3OrLater(binding.Name)
            ? [new CurrentMergeGroupFunction(), new CurrentMergeKeyFunction()]
            : [];
    }
}
