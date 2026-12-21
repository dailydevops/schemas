namespace NetEvolve.Schemas.Xsd.Tests.Unit.Assertions.ComplexTypes;

/// <summary>
/// Characterization of the typed annotations of assertion subtrees across several subtrees of one run (#2744): the typing of each
/// subtree must not depend on the subtrees that came before it or that enclose it.
/// </summary>
public class AssertionSubtreeAnnotationTests
{
    [Test]
    public async Task Subtrees_OfSiblingElements_AreTypedIndependently()
    {
        // As strings 9 does not come before 10, so a pass of the inner assertion on each c shows the typed child.
        var instance = AssertionFixture.Instance(["count(c) = 3"], ["n lt 10", "data(n) instance of xs:int"]);

        var issues = AssertionFixture.Run(instance, "\n<r><c><n>9</n></c><c><n>10</n></c><c><n>2</n></c></r>");

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Location.Line).IsEqualTo(2);
        await Assert.That(issues[0].Message).Contains("n lt 10");
    }

    [Test]
    public async Task Subtree_OfTheEnclosingElement_SeesTheTypesOfItsNestedAssertedChildren()
    {
        var instance = AssertionFixture.Instance(
            ["c[1]/n lt c[2]/n and c[2]/n lt c[3]/n and @d lt c[1]/n", "data(c[1]/n) instance of xs:int"],
            ["data(n) instance of xs:int"]
        );

        var issues = AssertionFixture.Run(instance, "\n<r><c><n>10</n></c><c><n>11</n></c><c><n>100</n></c></r>");

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Subtrees_AfterAFailingOne_KeepTheirOwnTypes()
    {
        var instance = AssertionFixture.Instance([], ["n lt 10"]);

        var issues = AssertionFixture.Run(instance, "\n<r>\n<c><n>20</n></c>\n<c><n>9</n></c>\n<c><n>30</n></c>\n</r>");

        await Assert.That(issues.Count).IsEqualTo(2);
        await Assert.That(issues[0].Location.Line).IsEqualTo(3);
        await Assert.That(issues[1].Location.Line).IsEqualTo(5);
    }

    [Test]
    public async Task Subtree_WithAttributesAndDefaults_TypesThemPerSubtree()
    {
        var first = AssertionFixture.Run("\n<r d=\"3\"><a>2</a></r>", "@d gt a", "data(@d) instance of xs:int");
        var second = AssertionFixture.Run("\n<r><a>10</a></r>", "@d lt a", "data(@d) instance of xs:int");

        await Assert.That(first).IsEmpty();
        await Assert.That(second).IsEmpty();
    }
}
