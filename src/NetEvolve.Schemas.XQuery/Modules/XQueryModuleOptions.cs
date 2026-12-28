namespace NetEvolve.Schemas.XQuery.Modules;

/// <summary>The limits that bound the module graph of one compile.</summary>
internal sealed class XQueryModuleOptions
{
    /// <summary>The default for <see cref="MaxImportDepth"/>.</summary>
    public const int DefaultMaxImportDepth = 16;

    /// <summary>The default for <see cref="MaxModuleCount"/>.</summary>
    public const int DefaultMaxModuleCount = 64;

    /// <summary>Initializes a new instance of the <see cref="XQueryModuleOptions"/> class.</summary>
    /// <param name="maxImportDepth">The longest chain of imports, the main module excluded.</param>
    /// <param name="maxModuleCount">The most library modules one compile loads.</param>
    public XQueryModuleOptions(int maxImportDepth = DefaultMaxImportDepth, int maxModuleCount = DefaultMaxModuleCount)
    {
        MaxImportDepth = maxImportDepth;
        MaxModuleCount = maxModuleCount;
    }

    /// <summary>Gets the shared default options.</summary>
    public static XQueryModuleOptions Default { get; } = new();

    /// <summary>Gets the longest chain of imports, the main module excluded: a library that the main module imports is at depth one.</summary>
    public int MaxImportDepth { get; }

    /// <summary>Gets the most library modules one compile loads; the main module is not counted.</summary>
    public int MaxModuleCount { get; }
}
