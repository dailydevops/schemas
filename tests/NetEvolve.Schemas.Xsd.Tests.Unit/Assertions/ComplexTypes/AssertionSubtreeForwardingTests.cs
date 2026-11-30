namespace NetEvolve.Schemas.Xsd.Tests.Unit.Assertions.ComplexTypes;

using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>Pins what the assertion subtree sees of the instance beyond the hooks of the typed events (#948).</summary>
public class AssertionSubtreeForwardingTests
{
    private const string Xsi = " xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"";

    [Test]
    public async Task Assertion_MixedContentText_IsVisible()
    {
        var issues = AssertionFixture.Run(
            "\n<r><m> hello  world </m></r>",
            "string(m) = ' hello  world '",
            "normalize-space(m) = 'hello world'",
            "m/text() = ' hello  world '"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_WhiteSpaceBetweenElements_IsVisible()
    {
        var issues = AssertionFixture.Run("\n<r> <a>1</a> <b>2</b> </r>", "string(.) = ' 1 2 '", "count(text()) = 3");

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_SimpleContentAndDefaultedValue_AreNotDuplicated()
    {
        var issues = AssertionFixture.Run(
            "\n<r><sc>5</sc><e/></r>",
            "string(sc) = '5'",
            "string(e) = 'x'",
            "count(sc/text()) = 1"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_InScopeNamespaces_AreVisible()
    {
        var issues = AssertionFixture.Run(
            "\n<r xmlns:p=\"urn:p\"><m xmlns:q=\"urn:q\"/></r>",
            "string(namespace-uri-for-prefix('p', .)) = 'urn:p'",
            "'p' = in-scope-prefixes(.)",
            "string(namespace-uri-for-prefix('q', m)) = 'urn:q'",
            "empty(namespace-uri-for-prefix('q', .))"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_InScopeNamespacesOfAnAncestor_AreVisibleOnTheSubtreeRoot()
    {
        var instance = AssertionFixture.Instance(
            [],
            [
                "string(namespace-uri-for-prefix('p', .)) = 'urn:p2'",
                "string(namespace-uri-for-prefix('o', .)) = 'urn:o'",
            ]
        );

        var issues = AssertionFixture.Run(
            instance,
            "\n<r xmlns:p=\"urn:p\" xmlns:o=\"urn:o\"><c xmlns:p=\"urn:p2\"><n>1</n></c></r>"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_DefaultNamespaceUndeclaredOnTheSubtreeRoot_IsNotInherited()
    {
        var instance = AssertionFixture.Instance(
            [],
            ["empty(namespace-uri-for-prefix('', .))", "string(namespace-uri-for-prefix('p', .)) = 'urn:d'"],
            ns: "urn:d"
        );

        var issues = AssertionFixture.Run(
            instance,
            "\n<p:r xmlns:p=\"urn:d\" xmlns=\"\"><p:c><p:n>1</p:n></p:c></p:r>"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_TypedSiblingAfterASkippedElement_KeepsItsAnnotation()
    {
        var issues = AssertionFixture.Run(
            AssertionFixture.TypedAndSkipped("a gt b", "a + b = 12"),
            "\n<r><x><y/></x><a>10</a><b>2</b></r>"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_XsiAttribute_IsVisible()
    {
        var instance = AssertionFixture.Instance(
            ["@xsi:noNamespaceSchemaLocation = 'x.xsd'", "count(@*) = 3", "@d lt a"],
            [],
            schemaAttributes: Xsi
        );

        var issues = AssertionFixture.Run(
            instance,
            "\n<r" + Xsi + " xsi:noNamespaceSchemaLocation=\"x.xsd\" k=\"v\"><a>10</a></r>"
        );

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_LaxDescendant_IsVisible()
    {
        var instance = AssertionFixture.Wildcard(
            XsdProcessContents.Lax,
            "string(x/y) = 'text'",
            "x/@k = 'v'",
            "string(x) = 'text'"
        );

        var issues = AssertionFixture.Run(instance, "\n<r><x k=\"v\"><y>text</y></x></r>");

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_SkippedDescendant_IsVisible()
    {
        var instance = AssertionFixture.Wildcard(
            XsdProcessContents.Skip,
            "string(x/y) = 'text'",
            "x/@k = 'v'",
            "string(namespace-uri-for-prefix('p', x/y)) = 'urn:p'",
            "count(x/y) = 1",
            "count(z) = 1"
        );

        var issues = AssertionFixture.Run(instance, "\n<r><x k=\"v\" xmlns:p=\"urn:p\"><y>text</y></x><z/></r>");

        await Assert.That(issues).IsEmpty();
    }

    [Test]
    public async Task Assertion_SkippedContentOfANestedSubtree_ExceedingTheLimit_IsReportedOnce()
    {
        var instance = AssertionFixture.Wildcard(XsdProcessContents.Skip, "true()");
        var limits = ValidationLimits.Default.WithMaxInputSize(8);

        var issues = AssertionFixture.Run(instance, "\n<r><x k=\"0123456789\"/></r>", limits);

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(CoreDiagnosticCodes.InputSizeLimitExceeded);
    }

    [Test]
    public async Task Assertion_TextExceedingTheLimit_IsReportedOnce()
    {
        var limits = ValidationLimits.Default.WithMaxInputSize(8);

        var issues = AssertionFixture.Run(
            AssertionFixture.Instance(["true()"], []),
            "\n<r><m>0123456789</m></r>",
            limits
        );

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(CoreDiagnosticCodes.InputSizeLimitExceeded);
    }
}
