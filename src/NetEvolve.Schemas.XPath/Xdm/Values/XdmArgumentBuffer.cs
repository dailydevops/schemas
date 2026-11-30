#if NET8_0_OR_GREATER
namespace NetEvolve.Schemas.XPath.Xdm.Values;

using System.Runtime.CompilerServices;

/// <summary>
/// A fixed buffer for the evaluated arguments of one function call. It lives in the frame of the call, so it needs no cleanup and keeps
/// nothing alive after the call returns; a sequence holds object references, so the buffer cannot be stack-allocated as a plain span.
/// </summary>
[InlineArray(Length)]
internal struct XdmArgumentBuffer
{
    /// <summary>The number of arguments the buffer holds; a call with more arguments uses the cached arrays.</summary>
    internal const int Length = 4;

#pragma warning disable IDE0044, IDE0051, CS0169, RCS1169 // The field is the element the InlineArray attribute repeats.
    private XdmSequence _element0;
#pragma warning restore IDE0044, IDE0051, CS0169, RCS1169
}
#endif
