namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes;

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes.AttributeStepHarness;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes.AttributeStepModel;

/// <summary>#1876: the membership check of an enumeration does not depend on the number of declared tokens.</summary>
public class EnumerationLookupTests
{
    [Test]
    public async Task Enumeration_WithManyTokens_ChecksEachAttributeWithoutAScan()
    {
        var tokens = new CountingList([.. Enumerable.Range(1, 1_000).Select(i => "t" + i)]);
        var definition = new DtdAttributeDefinition(
            "e",
            DtdAttributeType.Enumeration,
            tokens,
            DtdDefaultKind.Implied,
            null
        );
        var declarations = new AttributeStepModel().Element("r").Attlist("r", definition).Build();
        var issues = new NetEvolve.Schemas.Formats.ValidationIssueCollector(NetEvolve.Schemas.ValidationLimits.Default);
        var step = new DtdAttributeStep();
        step.BeginDocument(Context(issues, declarations));
        var element = Element("r", "e", "t1000", DtdAttributeType.Enumeration);
        var readsAfterBegin = tokens.Reads;

        step.StartElement(in element);

        await Assert.That(issues.ToResult().Issues).IsEmpty();
        await Assert.That(readsAfterBegin).IsGreaterThan(0);
        await Assert.That(tokens.Reads).IsEqualTo(readsAfterBegin);
    }

    [Test]
    public async Task Enumeration_WithManyTokens_StillReportsAnUndeclaredValue()
    {
        var tokens = Enumerable.Range(1, 1_000).Select(i => "t" + i).ToArray();
        var declarations = new AttributeStepModel().Element("r").Attlist("r", Enumeration("e", tokens)).Build();

        var run = Run("<r e=\"t1000\"/><r e=\"t1\"/><r ~e=\"t1001\"/><r e=\"\"/>", declarations);

        await Assert.That(run.Issues.Count).IsEqualTo(2);
    }

    // Counts every token that is read. Deliberately no ICollection<string>, so no shortcut bypasses the count.
    private sealed class CountingList(string[] items) : IReadOnlyList<string>
    {
        internal int Reads { get; private set; }

        public int Count => items.Length;

        public string this[int index]
        {
            get
            {
                Reads++;

                return items[index];
            }
        }

        public IEnumerator<string> GetEnumerator()
        {
            for (var i = 0; i < items.Length; i++)
            {
                yield return this[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
