namespace NetEvolve.Schemas.Xsd.Contracts;

using System;

/// <summary>The hooks a listener wants. <c>BeginRun</c> and <c>EndRun</c> are always called.</summary>
[Flags]
internal enum ListenerInterest
{
    None = 0,
    StartElement = 1,
    Attribute = 2,
    SimpleValue = 4,
    EndElement = 8,
    XsiAttribute = 16,
    Doctype = 32,

    /// <summary>
    /// The raw content of an element: the text, the namespace declarations of every start tag, and the elements the validator skips
    /// (<see cref="ValidationListener.Text"/>, <see cref="ValidationListener.NamespaceDeclaration"/>, <see cref="ValidationListener.EndNamespaces"/>,
    /// <see cref="ValidationListener.SkippedStart"/>, <see cref="ValidationListener.SkippedAttribute"/>, <see cref="ValidationListener.SkippedEnd"/>).
    /// </summary>
    Content = 64,
    All = StartElement | Attribute | SimpleValue | EndElement,
}
