namespace NetEvolve.Schemas.XQuery.Modules;

/// <summary>The compiled library modules of one target namespace and hint list, kept for the rest of the evaluation so that a second load compiles nothing.</summary>
internal sealed class LoadedModuleGraph
{
    /// <summary>Initializes a new instance of the <see cref="LoadedModuleGraph"/> class.</summary>
    /// <param name="linked">The linked modules.</param>
    /// <param name="slotStart">The first variable slot of the graph.</param>
    public LoadedModuleGraph(LinkedModules linked, int slotStart)
    {
        Linked = linked;
        SlotStart = slotStart;
    }

    /// <summary>Gets the linked modules; the roots are the modules of the target namespace.</summary>
    public LinkedModules Linked { get; }

    /// <summary>Gets the first variable slot of the graph, above the slots of every other program of the evaluation.</summary>
    public int SlotStart { get; }
}
