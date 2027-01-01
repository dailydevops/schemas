namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of <c>fn:load-xquery-module</c> (Functions and Operators 3.1, 16.3.1).</summary>
internal static class DynamicErrorCodes
{
    /// <summary>FODC0016: an untrusted module (XPath 4.0) tried to reach an external resource: it imports a module or loads one.</summary>
    public static readonly XPathErrorCode NotTrusted = new("FODC0016");

    /// <summary>FOQM0002: no library module with the target namespace was found.</summary>
    public static readonly XPathErrorCode NoModule = new("FOQM0002");

    /// <summary>FOQM0003: a static error occurred while the library module was processed.</summary>
    public static readonly XPathErrorCode StaticError = new("FOQM0003");

    /// <summary>FOQM0005: a supplied value does not conform to the type that the module declares.</summary>
    public static readonly XPathErrorCode ValueMismatch = new("FOQM0005");

    /// <summary>FOQM0006: no suitable XQuery processor is available.</summary>
    public static readonly XPathErrorCode NoProcessor = new("FOQM0006");
}
