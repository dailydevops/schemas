namespace NetEvolve.Schemas.Schematron;

using System;

/// <summary>The bounds of the result documents of one validation run; exceeding one fails the run and nothing is written.</summary>
public sealed class SchematronResultDocumentLimits
{
    /// <summary>Initializes a new instance of the <see cref="SchematronResultDocumentLimits"/> class.</summary>
    /// <param name="maxDocuments">The most documents of one run.</param>
    /// <param name="maxTotalSize">The most bytes of all documents of one run.</param>
    public SchematronResultDocumentLimits(int maxDocuments = 64, long maxTotalSize = 16 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDocuments, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTotalSize, 1);

        MaxDocuments = maxDocuments;
        MaxTotalSize = maxTotalSize;
    }

    /// <summary>Gets the default limits: 64 documents and 16 MiB.</summary>
    public static SchematronResultDocumentLimits Default { get; } = new();

    /// <summary>Gets the most documents of one run.</summary>
    public int MaxDocuments { get; }

    /// <summary>Gets the most bytes of all documents of one run.</summary>
    public long MaxTotalSize { get; }
}
