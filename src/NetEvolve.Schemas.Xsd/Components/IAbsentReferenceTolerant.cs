namespace NetEvolve.Schemas.Xsd.Components;

/// <summary>A referencing component that stays usable when a reference names a component that no document declares (Structures 1.0, 5.3).</summary>
internal interface IAbsentReferenceTolerant : IReferencingComponent
{
    /// <summary>Notes that the target of a reference is absent; the resolver reports nothing for it.</summary>
    /// <param name="index">The index of the reference.</param>
    void NoteAbsent(int index);
}
