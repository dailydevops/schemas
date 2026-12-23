namespace NetEvolve.Schemas.Xml.Tests.Unit.Namespaces;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Namespaces;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// Documents repeat the same few names; these tests pin that resolving a name again, with other names between, in other scopes, and
/// on a table that is full or frozen, gives what the first resolution of that name gave.
/// </summary>
public class XmlNamespaceScopeRepeatedNamesTests
{
    private static string Resolve(
        XmlNamespaceScope scope,
        SpanInterningNameTable table,
        string raw,
        bool attribute = false
    )
    {
        var error = attribute ? scope.ResolveAttribute(raw, out var name) : scope.ResolveElement(raw, out name);
        return error is not null
            ? error.ToString()
            : $"{{{table.GetString(name.NamespaceUri)}}}{table.GetString(name.Prefix)}:{table.GetString(name.Local)}";
    }

    [Test]
    public async Task ResolveElement_NamesThatShareTheShapeOfTheirKey_StayDistinct()
    {
        // Same length, first, middle, and last character: whatever key a cache uses for them, they must not be mixed up.
        string[] names = ["abXcd", "abYcd", "abXdd", "acXcd", "abXce", "abXcd1", "abXcdd", "x", "y", "xx", "xy"];
        var table = new SpanInterningNameTable(1000);
        var scope = new XmlNamespaceScope(table);
        var first = new string[names.Length];

        scope.PushElement();
        for (var i = 0; i < names.Length; i++)
        {
            first[i] = Resolve(scope, table, names[i]);
        }

        for (var round = 0; round < 3; round++)
        {
            for (var i = names.Length - 1; i >= 0; i--)
            {
                await Assert.That(Resolve(scope, table, names[i])).IsEqualTo(first[i]);
                await Assert.That(first[i]).IsEqualTo($"{{}}:{names[i]}");
            }
        }

        scope.PopElement();
    }

    [Test]
    public async Task ResolveElement_APrefixThatWasInternedAsALocalName_IsUnboundUntilDeclaredAndAgainAfterTheScopeEnds()
    {
        var table = new SpanInterningNameTable(1000);
        var scope = new XmlNamespaceScope(table);

        scope.PushElement();
        await Assert.That(Resolve(scope, table, "p")).IsEqualTo("{}:p");
        await Assert.That(scope.ResolveElement("p:x", out _)).IsEqualTo(XmlErrorCodes.XML3001);

        scope.PushElement();
        await Assert.That(scope.Declare("xmlns:p", "urn:one", out _)).IsNull();
        await Assert.That(Resolve(scope, table, "p:x")).IsEqualTo("{urn:one}p:x");

        scope.PushElement();
        await Assert.That(scope.Declare("xmlns:p", "urn:two", out _)).IsNull();
        await Assert.That(Resolve(scope, table, "p:x")).IsEqualTo("{urn:two}p:x");
        await Assert.That(Resolve(scope, table, "p:x")).IsEqualTo("{urn:two}p:x");
        scope.PopElement();

        await Assert.That(Resolve(scope, table, "p:x")).IsEqualTo("{urn:one}p:x");
        scope.PopElement();

        await Assert.That(scope.ResolveElement("p:x", out _)).IsEqualTo(XmlErrorCodes.XML3001);
        scope.PopElement();
    }

    [Test]
    public async Task Resolve_OnAFrozenTable_KnownNamesStayResolvedAndNewNamesStayRefused()
    {
        var table = new SpanInterningNameTable(1000);
        var scope = new XmlNamespaceScope(table);
        scope.PushElement();
        await Assert.That(Resolve(scope, table, "known")).IsEqualTo("{}:known");
        table.Freeze();

        for (var round = 0; round < 3; round++)
        {
            await Assert.That(Resolve(scope, table, "known")).IsEqualTo("{}:known");
            await Assert.That(scope.ResolveElement("unknown", out _)).IsEqualTo(XmlErrorCodes.XML1116);
        }
    }

    [Test]
    public async Task Resolve_OnAFullTable_KnownNamesStayResolvedAndNewNamesStayRefused()
    {
        // The table holds the empty string, xml, and the xml namespace name; room for exactly one more name.
        var table = new SpanInterningNameTable(4);
        var scope = new XmlNamespaceScope(table);
        scope.PushElement();
        await Assert.That(Resolve(scope, table, "one")).IsEqualTo("{}:one");

        for (var round = 0; round < 3; round++)
        {
            await Assert.That(Resolve(scope, table, "one")).IsEqualTo("{}:one");
            await Assert.That(scope.ResolveElement("two", out _)).IsEqualTo(XmlErrorCodes.XML1111);
        }
    }

    [Test]
    public async Task ResolveAttribute_ARepeatedNameInOneTagIsStillADuplicate_AndInTheNextTagIsNot()
    {
        var table = new SpanInterningNameTable(1000);
        var scope = new XmlNamespaceScope(table);

        for (var tag = 0; tag < 3; tag++)
        {
            scope.PushElement();
            await Assert.That(Resolve(scope, table, "a", attribute: true)).IsEqualTo("{}:a");
            await Assert.That(scope.ResolveAttribute("a", out _)).IsEqualTo(XmlErrorCodes.XML3003);
            scope.PopElement();
        }
    }

    [Test]
    public async Task Declare_TheSameNamespaceNameOnManyElements_BindsTheSameSymbol()
    {
        var table = new SpanInterningNameTable(1000);
        var scope = new XmlNamespaceScope(table);
        XmlNamespaceBinding firstBinding = default;

        for (var tag = 0; tag < 3; tag++)
        {
            scope.PushElement();
            await Assert.That(scope.Declare("xmlns:p", "urn:same", out var binding)).IsNull();
            if (tag == 0)
            {
                firstBinding = binding;
            }

            await Assert.That(binding).IsEqualTo(firstBinding);
            await Assert.That(table.GetString(binding.Uri)).IsEqualTo("urn:same");
            scope.PopElement();
        }
    }

    [Test]
    public async Task Release_TheScopeKeepsResolvingWithTheSameResults()
    {
        var table = new SpanInterningNameTable(1000);
        var scope = new XmlNamespaceScope(table);
        scope.PushElement();
        var before = Resolve(scope, table, "name");

        scope.Release();
        scope.Release();

        await Assert.That(Resolve(scope, table, "name")).IsEqualTo(before);
        await Assert.That(before).IsEqualTo("{}:name");
    }
}
