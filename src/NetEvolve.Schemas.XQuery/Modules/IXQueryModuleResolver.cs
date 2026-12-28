namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;

/// <summary>
/// The compile-time resolver of <c>import module</c> (XQuery 1.0, section 4.11; decision D11 of #2292). It is the only way the compiler reaches module text: the
/// engine itself never reads a file or a network resource, and a compile without a resolver denies every import (project rule FND-10).
/// </summary>
internal interface IXQueryModuleResolver
{
    /// <summary>Finds the library modules of an import.</summary>
    /// <param name="request">The target namespace of the import, one location hint or none, and the base URI of the importing module.</param>
    /// <returns>
    /// The modules to import, every one a library module of the target namespace; empty when the resolver has none for the request. A namespace may be
    /// served by several modules, and all of them are imported.
    /// </returns>
    IReadOnlyList<XQueryModuleSource> Resolve(XQueryModuleRequest request);
}
