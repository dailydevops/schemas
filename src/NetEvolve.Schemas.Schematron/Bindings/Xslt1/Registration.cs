namespace NetEvolve.Schemas.Schematron.Bindings.Xslt1;

using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The registration file of the bindings with XPath 1.0 compatibility mode: <c>xslt</c> (which is also the binding of a missing
/// <c>queryBinding</c>), <c>xslt1</c>, <c>xslt1.1</c> (#71), and <c>xpath</c> (SCH-16, #310).
/// </summary>
/// <remarks>
/// <see cref="Registry.QueryBindingRegistry.Default"/> adds the result to its list. A module initializer that stages the bindings, as the
/// registration files of the XSLT instruction folders do, would need the CA2255 suppression that design #150 approved for those files
/// only, so none is used here.
/// </remarks>
internal static class Registration
{
    /// <summary>Creates the bindings of the folder.</summary>
    /// <param name="extension">Adds the host functions to every static context, or <see langword="null"/> for none.</param>
    /// <returns>The bindings, one instance per name.</returns>
    internal static IQueryBinding[] Create(XPathQueryBinding.StaticContextExtension? extension = null) =>
        [
            new XPath10QueryBinding("xpath", allowsXsltInstructions: false, extension),
            new XPath10QueryBinding("xslt", allowsXsltInstructions: true, extension),
            new XPath10QueryBinding("xslt1", allowsXsltInstructions: true, extension),
            // XSLT 1.1 (W3C Working Draft of 24 August 2001, #71): the contract of xslt1; the additions that a validator needs are
            // already behaviors of the engine, the output and foreign code constructs of the draft are the unsupported construct error.
            new XPath10QueryBinding("xslt1.1", allowsXsltInstructions: true, extension),
            // EXSLT: the contract of xslt1; the functions of the modules are added by the composition (#68).
            new XPath10QueryBinding("exslt", allowsXsltInstructions: true, extension),
        ];
}
