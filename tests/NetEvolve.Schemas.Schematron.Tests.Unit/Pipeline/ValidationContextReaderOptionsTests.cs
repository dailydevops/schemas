namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>The reader options of a pooled validation context are built once per limits (#1218).</summary>
public class ValidationContextReaderOptionsTests
{
    private static ValidationContext Create() => new ValidationContextPool(new List<string> { "a" }).Rent();

    [Test]
    public async Task ReaderOptions_SameLimits_ReturnsSameInstance()
    {
        var context = Create();
        var limits = ValidationLimits.Default;

        var first = context.ReaderOptions(limits);
        var second = context.ReaderOptions(limits);

        await Assert.That(second).IsSameReferenceAs(first);
    }

    [Test]
    public async Task ReaderOptions_OtherLimits_RebuildsWithThoseLimits()
    {
        var context = Create();
        var first = context.ReaderOptions(ValidationLimits.Default);
        var other = ValidationLimits.Default.WithMaxDepth(7);

        var second = context.ReaderOptions(other);

        await Assert.That(second).IsNotSameReferenceAs(first);
        await Assert.That(second.Limits.MaxElementDepth).IsEqualTo(7);
        await Assert.That(context.ReaderOptions(other)).IsSameReferenceAs(second);
    }

    [Test]
    public async Task ReaderOptions_UsesNameTableOfContext()
    {
        var context = Create();

        var options = context.ReaderOptions(ValidationLimits.Default);

        await Assert.That(options.NameTable).IsSameReferenceAs(context.Names);
    }
}
