#if NET8_0_OR_GREATER
namespace NetEvolve.Schemas.XPath.Xdm.Values;

using System.Runtime.CompilerServices;

/// <summary>
/// Room for up to <see cref="Length"/> argument sequences in the frame of a call. A sequence holds object references, so the buffer
/// cannot come from <see langword="stackalloc"/>; it dies with the frame and keeps nothing alive, so it needs no cleanup.
/// </summary>
[InlineArray(Length)]
internal struct XdmArgumentBuffer
{
    /// <summary>The number of sequences the buffer holds.</summary>
    internal const int Length = 4;

#pragma warning disable IDE0044, S1144, CS0169, RCS1169 // The field is the element of the inline array.
    private XdmSequence _first;
#pragma warning restore IDE0044, S1144, CS0169, RCS1169
}
#endif
