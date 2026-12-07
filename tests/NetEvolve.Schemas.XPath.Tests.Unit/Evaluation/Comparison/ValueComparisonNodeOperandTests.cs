namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;

using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static ComparisonFixture;

/// <summary>A value comparison of an untyped node with a string or another node compares characters and allocates no string (#1246).</summary>
public class ValueComparisonNodeOperandTests
{
    private static XdmSequence Element(string xml, int child)
    {
        var tree = XmlDocumentLoader.Load(xml.AsSpan());
        var node = new XPathNode(tree.Document).FirstChild().FirstChild();
        for (var i = 0; i < child; i++)
        {
            node = node.NextSibling();
        }

        return XdmSequence.Create(XdmItem.FromNode(node));
    }

    private static XdmSequence Run(ComparisonOperator op, XdmSequence left, XdmSequence right)
    {
        var node = new ValueComparisonNode(op, new ConstantOperand(left), new ConstantOperand(right), Table());
        using var context = new XPathEvaluationContext();
        return node.Evaluate(context);
    }

    [Test]
    [Arguments("eq", "s:Item 7", "true")]
    [Arguments("eq", "s:Item 8", "false")]
    [Arguments("ne", "s:Item 8", "true")]
    [Arguments("lt", "s:Item 8", "true")]
    [Arguments("ge", "s:Item 8", "false")]
    [Arguments("eq", "i:7", "XPTY0004")]
    public async Task ElementAgainstItem_GivesTheValueOfTheCastComparison(string op, string other, string expected)
    {
        var element = Element("<r><a>Item 7</a></r>", 0);

        var actual = Outcome(() => Run(Operator(op), element, One(other)));

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    public async Task TwoElements_AreComparedAsStrings()
    {
        var tree = "<r><a>x</a><b>y</b></r>";

        await Assert
            .That(Show(Run(ComparisonOperator.ValueLessThan, Element(tree, 0), Element(tree, 1))))
            .IsEqualTo("true");
        await Assert
            .That(Show(Run(ComparisonOperator.ValueEqual, Element(tree, 0), Element(tree, 0))))
            .IsEqualTo("true");
    }

    [Test]
    public async Task EmptyOperand_GivesTheEmptySequence() =>
        await Assert
            .That(Show(Run(ComparisonOperator.ValueEqual, XdmSequence.Empty, Element("<r><a>x</a></r>", 0))))
            .IsEqualTo("()");

    [Test]
    public async Task ElementAgainstString_AllocatesNothing()
    {
        var element = Element("<r><a>Item 7</a></r>", 0);
        var literal = One("s:Item 7");
        var node = new ValueComparisonNode(
            ComparisonOperator.ValueEqual,
            new ConstantOperand(element),
            new ConstantOperand(literal),
            Table()
        );
        using var context = new XPathEvaluationContext();
        var result = false;

        AllocationAssert.NoAllocation(() => result = node.EvaluateBoolean(context), warmups: 50);

        await Assert.That(result).IsTrue();
    }
}
