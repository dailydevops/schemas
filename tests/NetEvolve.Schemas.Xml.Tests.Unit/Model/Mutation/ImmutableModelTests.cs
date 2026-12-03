namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Mutation;

using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>
/// Characterization of the node model before a mutable model is designed (#407): the tree is an immutable arena, no public member of the
/// tree or of a node changes it, a node is a pair of tree and row index, and any number of threads read one tree. A mutable model must keep
/// these facts for the existing types, so they are pinned.
/// </summary>
public class ImmutableModelTests
{
    private const string Sample = "<a id=\"1\"><b>one</b><!--c--><b>two</b><?pi d?><c x=\"y\"/></a>";

    private static readonly string[] MutatorPrefixes =
    [
        "Set",
        "Add",
        "Remove",
        "Insert",
        "Append",
        "Prepend",
        "Replace",
        "Delete",
        "Clear",
        "Detach",
        "Move",
        "Rename",
        "Append",
    ];

    [Test]
    [Arguments(typeof(XmlNode))]
    [Arguments(typeof(XmlTree))]
    [Arguments(typeof(XmlDocumentTree))]
    public async Task PublicMembers_HaveNoMutator(Type type, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(type);

        var mutators = type.GetMembers(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly
            )
            .Where(member => member is MethodBase { IsSpecialName: false } && StartsWithMutator(member.Name))
            .Select(member => member.Name)
            .ToArray();
        var setters = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true })
            .Select(property => property.Name)
            .ToArray();

        await Assert.That(mutators).IsEmpty();
        await Assert.That(setters).IsEmpty();
    }

    [Test]
    public async Task Node_IsAReadOnlyPairOfTreeAndRow(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load(Sample.AsSpan());
        var root = tree.Document.FirstChild;
        var copy = new XmlNode(tree, root.Index);

        await Assert.That(typeof(XmlNode).IsValueType).IsTrue();
        await Assert
            .That(
                typeof(XmlNode)
                    .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .All(field => field.IsInitOnly)
            )
            .IsTrue();
        await Assert.That(root).IsEqualTo(copy);
        await Assert.That(root.Tree).IsSameReferenceAs(tree);
    }

    [Test]
    public async Task TwoLoads_GiveIndependentTreesWhoseNodesNeverCompareEqual(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var first = XmlDocumentLoader.Load(Sample.AsSpan());
        var second = XmlDocumentLoader.Load(Sample.AsSpan());

        await Assert.That(first.TreeId).IsNotEqualTo(second.TreeId);
        await Assert.That(first.Document.FirstChild == second.Document.FirstChild).IsFalse();
        await Assert.That(Describe(first.Document)).IsEqualTo(Describe(second.Document));
    }

    [Test]
    public async Task Reads_AreStable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load(Sample.AsSpan());
        var before = Describe(tree.Document);

        _ = tree.Document.FirstChild.FirstChild.StringValue;
        _ = tree.Document.FirstChild.FirstAttribute.StringValue;

        await Assert.That(Describe(tree.Document)).IsEqualTo(before);
        await Assert.That(before).IsEqualTo("#document[a[@id=1,b[one],<c>,b[two],?pi,c[@x=y]]]");
    }

    [Test]
    public async Task ConcurrentReads_OfOneTree_GiveTheSingleThreadedResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load(Sample.AsSpan());
        var expected = Describe(tree.Document);

        var results = await Task.WhenAll(
            Enumerable
                .Range(0, 8)
                .Select(_ =>
                    Task.Run(
                        () => string.Concat(Enumerable.Range(0, 200).Select(__ => Describe(tree.Document))),
                        cancellationToken
                    )
                )
        );

        await Assert.That(results.All(result => result == string.Concat(Enumerable.Repeat(expected, 200)))).IsTrue();
    }

    private static bool StartsWithMutator(string name)
    {
        foreach (var prefix in MutatorPrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    internal static string Describe(XmlNode node)
    {
        var text = new StringBuilder();
        Write(node, text);
        return text.ToString();
    }

    private static void Write(XmlNode node, StringBuilder text)
    {
        switch (node.Kind)
        {
            case XmlNodeKind.Document:
                text.Append("#document[");
                WriteChildren(node, text);
                text.Append(']');
                break;
            case XmlNodeKind.Element:
                text.Append(node.Tree!.Names.GetString(node.Name.Local)).Append('[');
                var first = true;
                for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
                {
                    text.Append(first ? "" : ",")
                        .Append('@')
                        .Append(node.Tree.Names.GetString(attribute.Name.Local))
                        .Append('=')
                        .Append(attribute.StringValue);
                    first = false;
                }

                if (!node.FirstChild.IsEmpty && !first)
                {
                    text.Append(',');
                }

                WriteChildren(node, text);
                text.Append(']');
                break;
            case XmlNodeKind.Text:
                text.Append(node.StringValue);
                break;
            case XmlNodeKind.Comment:
                text.Append('<').Append(node.StringValue).Append('>');
                break;
            case XmlNodeKind.ProcessingInstruction:
                text.Append('?').Append(node.Tree!.Names.GetString(node.Name.Local));
                break;
            default:
                break;
        }
    }

    private static void WriteChildren(XmlNode node, StringBuilder text)
    {
        var first = true;
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            text.Append(first ? "" : ",");
            first = false;
            Write(child, text);
        }
    }
}
