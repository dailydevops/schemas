namespace NetEvolve.Schemas.Schematron;

using System.Collections.Generic;
using System.Threading;

/// <summary>
/// Locates the XSLT packages that <c>xsl:use-package</c> names (DEF-13). A host registers one with
/// <c>SchematronValidatorBuilder.WithPackageResolver</c>; without a registration no package is resolved and every
/// <c>xsl:use-package</c> is a build error.
/// </summary>
/// <remarks>
/// The resolver only says which versions of a package exist and where each one is. The library selects the version
/// (the <c>package-version</c> pattern of <c>xsl:use-package</c>, highest match) and fetches the package document
/// through the resolver of the validator (<c>WithResolver</c>), so the deny-by-default policy and the resource limits
/// of the build apply to a package as to every other module. Implementations must be thread-safe and must not throw
/// for an unknown package; they return an empty list.
/// </remarks>
public interface IXsltPackageResolver
{
    /// <summary>Lists the available versions of a package.</summary>
    /// <param name="packageName">The package name URI, as written in the <c>name</c> attribute of <c>xsl:use-package</c>.</param>
    /// <param name="cancellationToken">The cancellation token of the build.</param>
    /// <returns>The candidates; empty when the package is unknown.</returns>
    IReadOnlyList<XsltPackageCandidate> GetCandidates(string packageName, CancellationToken cancellationToken);
}
