namespace NetEvolve.Schemas.Schematron.Tests.Unit.Phases;

using System;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Seams;

public class PhaseScopeSinkTests
{
    [Test]
    public async Task Sink_IgnoresText_AndRejectsTreeBuilding()
    {
        var sink = new PhaseScopeSink();

        sink.Text("ignored");

        await Assert.That(sink.Kind).IsEqualTo(SequenceSinkKind.Items);
        await Assert.That(sink.Nodes.Count).IsEqualTo(0);
        await Assert.That(() => sink.Content).Throws<InvalidOperationException>();
        await Assert.That(sink.BeginTree).Throws<InvalidOperationException>();
        await Assert.That(() => sink.EndTree(null!)).Throws<InvalidOperationException>();
    }
}
