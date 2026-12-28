namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>One execution of an <see cref="IXsltStreamedPush"/> instruction.</summary>
internal interface IXsltStreamedPass
{
    /// <summary>Gets a value indicating whether the instruction needs no further burst.</summary>
    bool IsDone { get; }

    /// <summary>Takes the next burst.</summary>
    /// <param name="burst">The focus on the document node of the burst.</param>
    QueryStatus Accept(in QueryFocus burst);

    /// <summary>Ends the execution at the end of the document, or when <see cref="IsDone"/>; it produces the result that waited for it.</summary>
    QueryStatus Finish();
}
