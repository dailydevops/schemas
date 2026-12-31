namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Schema;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The handles of anonymous atomic types of a schema provider (#3422).</summary>
public class XdmUserTypesAnonymousTests
{
    private static readonly XdmTypeId Integer = XdmTypes.Get("integer");

    [Test]
    public async Task TryRegisterAnonymous_SameIdentity_GivesTheSameHandle(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var provider = new FakeSchemaProvider();
        var identity = new object();

        var first = XdmUserTypes.TryRegisterAnonymous(provider, identity, Integer, new View(), out var a);
        var again = XdmUserTypes.TryRegisterAnonymous(provider, identity, Integer, new View(), out var b);
        var other = XdmUserTypes.TryRegisterAnonymous(provider, new object(), Integer, new View(), out var c);

        await Assert.That(first && again && other).IsTrue();
        await Assert.That(a).IsEqualTo(b);
        await Assert.That(c).IsNotEqualTo(a);
    }

    [Test]
    public async Task Handle_OfAnAnonymousType_IsAnonymousAndDerivesFromItsBase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var provider = new FakeSchemaProvider();
        _ = XdmUserTypes.TryRegisterAnonymous(provider, new object(), Integer, new View(), out var inner);
        _ = XdmUserTypes.TryRegisterAnonymous(provider, new object(), inner, new View(), out var outer);

        await Assert.That(XdmUserTypes.IsAnonymous(outer)).IsTrue();
        await Assert.That(XdmUserTypes.IsAnonymous(Integer)).IsFalse();
        await Assert.That(XdmTypes.IsAtomic(outer)).IsTrue();
        await Assert.That(XdmTypes.IsDerivedFrom(outer, inner)).IsTrue();
        await Assert.That(XdmTypes.IsDerivedFrom(outer, Integer)).IsTrue();
        await Assert.That(XdmTypes.IsDerivedFrom(inner, outer)).IsFalse();
        await Assert.That(XdmUserTypes.BuiltInAncestor(outer)).IsEqualTo(Integer);
        await Assert.That(XdmUserTypes.NearestNamed(outer)).IsEqualTo(Integer);
        await Assert.That(XdmUserTypes.NearestNamed(Integer)).IsEqualTo(Integer);
    }

    [Test]
    public async Task TryGetAnonymousView_IsScopedToTheProvider(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var owner = new FakeSchemaProvider();
        var view = new View();
        _ = XdmUserTypes.TryRegisterAnonymous(owner, new object(), Integer, view, out var id);

        await Assert.That(XdmUserTypes.TryGetAnonymousView(owner, id, out var found)).IsTrue();
        await Assert.That(found).IsSameReferenceAs(view);
        await Assert.That(XdmUserTypes.TryGetAnonymousView(new FakeSchemaProvider(), id, out _)).IsFalse();
    }

    [Test]
    public async Task TryRegisterAnonymous_NonAtomicParent_IsRefused(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var registered = XdmUserTypes.TryRegisterAnonymous(
            new FakeSchemaProvider(),
            new object(),
            XdmTypes.Get("anySimpleType"),
            new View(),
            out var id
        );

        await Assert.That(registered).IsFalse();
        await Assert.That(id).IsEqualTo(default(XdmTypeId));
    }

    [Test]
    public async Task TryRegisterAnonymous_BeyondTheLimit_IsRefusedAndKeepsTheKnownTypes(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var provider = new FakeSchemaProvider();
        var known = new object();
        _ = XdmUserTypes.TryRegisterAnonymous(provider, known, Integer, new View(), out var first);
        var view = new View();
        for (var i = 1; i < XdmUserTypes.MaxAnonymousTypes; i++)
        {
            _ = XdmUserTypes.TryRegisterAnonymous(provider, new object(), Integer, view, out _);
        }

        var refused = XdmUserTypes.TryRegisterAnonymous(provider, new object(), Integer, view, out _);
        var again = XdmUserTypes.TryRegisterAnonymous(provider, known, Integer, view, out var id);

        await Assert.That(refused).IsFalse();
        await Assert.That(again).IsTrue();
        await Assert.That(id).IsEqualTo(first);
    }

    private sealed class View : IXPathSchemaType
    {
        public XPathQName Name => default;

        public XPathSchemaTypeVariety Variety => XPathSchemaTypeVariety.Atomic;

        public XPathQName BaseTypeName => new(XdmTypes.SchemaNamespace, "integer");

        public XPathQName? ItemTypeName => null;

        public IReadOnlyList<XPathQName> MemberTypeNames => [];

        public bool TryValidate(string lexical, out string normalized)
        {
            normalized = lexical;
            return true;
        }
    }
}
