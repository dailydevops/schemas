namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

public class XQueryParserTests
{
    [Test]
    public async Task TryParse_BodyOnly_HasNoVersionDeclarationAndAnEmptyProlog()
    {
        var parsed = XQueryParser.TryParse("1 + 2", out var module, out _);

        await Assert.That(parsed).IsTrue();
        await Assert.That(module!.VersionDeclaration).IsNull();
        await Assert.That(module.Prolog.Count).IsEqualTo(0);
        await Assert.That(module.Body).IsNotNull();
    }

    [Test]
    public async Task TryParse_StringLiteralBody_IsDecodedInTheTree()
    {
        _ = XQueryParser.TryParse("\"a&amp;b\"", out var module, out _);

        await Assert.That(module!.Body).IsTypeOf<StringLiteral>();
        await Assert.That(((StringLiteral)module.Body).Value).IsEqualTo("a&b");
    }

    [Test]
    public async Task TryParse_VersionDeclaration_LocationsAreOffsetsIntoTheWholeText()
    {
        const string text = "xquery version \"1.0\" encoding \"utf-8\"; 7";

        _ = XQueryParser.TryParse(text, out var module, out _);

        await Assert.That(module!.VersionDeclaration!.Location.Offset).IsEqualTo(0);
        await Assert
            .That(module.VersionDeclaration.Location.End)
            .IsEqualTo(text.IndexOf(';', StringComparison.Ordinal) + 1);
        await Assert.That(module.Body.Location.Offset).IsEqualTo(text.Length - 1);
    }

    [Test]
    public async Task TryParse_DiagnosticOffsetOfABodyError_RefersToTheWholeText()
    {
        const string text = "xquery version \"1.0\"; 1 +";

        var parsed = XQueryParser.TryParse(text, out var module, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(module).IsNull();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(diagnostic.Offset).IsGreaterThanOrEqualTo(text.Length - 1);
    }

    [Test]
    public async Task TryParse_TrailingTokensAfterTheBody_RaiseXPST0003()
    {
        var parsed = XQueryParser.TryParse("1 + 2 )", out _, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(diagnostic.Offset).IsEqualTo(6);
    }

    [Test]
    public async Task TryParse_TrailingSemicolon_RaisesXPST0003()
    {
        var parsed = XQueryParser.TryParse("1;", out _, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task TryParse_TrailingComment_IsAccepted() =>
        await Assert.That(XQueryParser.TryParse("1 (: done :)", out _, out _)).IsTrue();

    [Test]
    public async Task TryParse_NullText_Throws()
    {
        _ = Assert.Throws<ArgumentNullException>(() => _ = XQueryParser.TryParse(null!, out _, out _));
        await Task.CompletedTask;
    }
}
