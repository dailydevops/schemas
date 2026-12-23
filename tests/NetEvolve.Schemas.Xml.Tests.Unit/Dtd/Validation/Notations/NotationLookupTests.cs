namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Notations;

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Notations;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Notations.NotationHarness;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Notations.NotationModel;

/// <summary>#1876: the membership check of a notation attribute does not depend on the number of listed notations.</summary>
public class NotationLookupTests
{
    [Test]
    public async Task NotationAttribute_WithManyNotations_ChecksEachAttributeWithoutAScan()
    {
        var names = new CountingList([.. Enumerable.Range(1, 1_000).Select(i => "n" + i)]);
        var definition = new DtdAttributeDefinition(
            "fmt",
            DtdAttributeType.Notation,
            names,
            DtdDefaultKind.Implied,
            null
        );
        var declarations = new NotationModel().Element("r").Attlist("r", definition).Build();
        var issues = new NetEvolve.Schemas.Formats.ValidationIssueCollector(NetEvolve.Schemas.ValidationLimits.Default);
        var step = new DtdNotationStep();
        step.BeginDocument(Context(issues, declarations));
        var before = issues.ToResult().Issues.Count;
        var element = Element("r", "fmt", "n1000", DtdAttributeType.Notation);
        var readsAfterBegin = names.Reads;

        step.StartElement(in element);

        await Assert.That(issues.ToResult().Issues.Count).IsEqualTo(before);
        await Assert.That(readsAfterBegin).IsGreaterThan(0);
        await Assert.That(names.Reads).IsEqualTo(readsAfterBegin);
    }

    // Counts every name that is read. Deliberately no ICollection<string>, so no shortcut bypasses the count.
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
