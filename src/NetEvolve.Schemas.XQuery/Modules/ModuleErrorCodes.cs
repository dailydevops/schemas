namespace NetEvolve.Schemas.XQuery.Modules;

using NetEvolve.Schemas.XPath.Errors;

/// <summary>The error codes of the module declarations and imports (XQuery 1.0, appendix F) and the engine codes of the module limits.</summary>
internal static class ModuleErrorCodes
{
    /// <summary>The namespace of the engine codes of this package.</summary>
    public const string EngineNamespace = "urn:netevolve:schemas:xquery";

    /// <summary>XQST0047: two module imports of one prolog name the same target namespace.</summary>
    public const string DuplicateImport = "XQST0047";

    /// <summary>XQST0048: a function or variable of a library module is outside the target namespace of the module.</summary>
    public const string OutsideTargetNamespace = "XQST0048";

    /// <summary>XQST0059: no module was found for an import.</summary>
    public const string ModuleNotFound = "XQST0059";

    /// <summary>XQST0088: the target namespace of a module declaration or import is empty.</summary>
    public const string EmptyTargetNamespace = "XQST0088";

    /// <summary>XQST0093: modules depend on each other in a cycle.</summary>
    public const string CyclicDependency = "XQST0093";

    /// <summary>The engine code for a module graph with more modules than <see cref="XQueryModuleOptions.MaxModuleCount"/> allows.</summary>
    public static readonly XPathErrorCode ModuleCountExceeded = new(EngineNamespace, "XQ0001");

    /// <summary>The engine code for a chain of imports longer than <see cref="XQueryModuleOptions.MaxImportDepth"/> allows.</summary>
    public static readonly XPathErrorCode ImportDepthExceeded = new(EngineNamespace, "XQ0002");

    /// <summary>The engine code for a library module that is larger than the resource size limit.</summary>
    public static readonly XPathErrorCode ModuleSizeExceeded = new(EngineNamespace, "XQ0003");
}
