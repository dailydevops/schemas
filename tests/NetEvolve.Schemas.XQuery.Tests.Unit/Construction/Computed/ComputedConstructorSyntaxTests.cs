namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed;

using System;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Construction.Computed;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The syntax node of a computed constructor: its kind, the literal name or name expression, the content, and the children that a visitor walks.</summary>
public class ComputedConstructorSyntaxTests
{
    private static ComputedConstructorExpression Parse(string query)
    {
        _ = XQueryParser.TryParse(query, out var module, out _);
        return (ComputedConstructorExpression)module!.Body;
    }

    [Test]
    [Arguments("element a {1}", "Element", 2)]
    [Arguments("element a {}", "Element", 1)]
    [Arguments("element {\"a\"} {1}", "Element", 2)]
    [Arguments("element {\"a\"} {}", "Element", 1)]
    [Arguments("attribute a {1}", "Attribute", 2)]
    [Arguments("document {1}", "Document", 1)]
    [Arguments("text {1}", "Text", 1)]
    [Arguments("comment {1}", "Comment", 1)]
    [Arguments("processing-instruction t {1}", "ProcessingInstruction", 2)]
    [Arguments("processing-instruction {\"t\"} {1}", "ProcessingInstruction", 2)]
    public async Task Parse_Constructor_HasTheKindAndTheChildrenOfItsParts(string query, string kind, int children)
    {
        var node = Parse(query);

        await Assert.That(node.Kind).IsEqualTo(Enum.Parse<ComputedConstructorKind>(kind));
        await Assert.That(node.Children.Count).IsEqualTo(children);
    }

    [Test]
    public async Task Parse_LiteralName_HasNoNameExpression()
    {
        var node = Parse("element p:a {1}");

        await Assert.That(node.LiteralName!.Prefix).IsEqualTo("p");
        await Assert.That(node.LiteralName.LocalName).IsEqualTo("a");
        await Assert.That(node.NameExpression).IsNull();
        await Assert.That(node.Content).IsNotNull();
    }

    [Test]
    public async Task Parse_NameExpression_HasNoLiteralName()
    {
        var node = Parse("element {\"a\"} {}");

        await Assert.That(node.LiteralName).IsNull();
        await Assert.That(node.NameExpression).IsTypeOf<StringLiteral>();
        await Assert.That(node.Content).IsNull();
    }

    [Test]
    public async Task Accept_Visitors_ReachTheChildrenOfTheConstructor()
    {
        var node = Parse("element a { 1 + 2 }");
        var visitor = new CountingVisitor();
        var typed = new CountingTypedVisitor();

        node.Accept(visitor);
        var result = node.Accept(typed);

        await Assert.That(visitor.Names).IsEqualTo(1);
        await Assert.That(typed.Names).IsEqualTo(1);
        await Assert.That(result).IsNull();
    }

    private sealed class CountingVisitor : SyntaxVisitor
    {
        public int Names { get; private set; }

        public override void VisitQualifiedName(QualifiedName node) => Names++;
    }

    private sealed class CountingTypedVisitor : SyntaxVisitor<object>
    {
        public int Names { get; private set; }

        public override object? VisitQualifiedName(QualifiedName node)
        {
            Names++;
            return null;
        }
    }
}
