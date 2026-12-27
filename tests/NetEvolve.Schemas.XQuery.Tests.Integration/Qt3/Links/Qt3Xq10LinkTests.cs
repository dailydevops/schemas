namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Links;

using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>Every baseline entry links an open issue that will fix it; these tests need no network and run in the default set.</summary>
public class Qt3Xq10LinkTests
{
    [Test]
    public async Task Baseline_EveryEntry_LinksAKnownOpenIssue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ids = Qt3Xq10Suite.LoadBaselines().Values.SelectMany(baseline => baseline.Ids).ToList();
        var links = Qt3Xq10Links.ParseLinks(await File.ReadAllTextAsync(Qt3Xq10Links.LinksPath, cancellationToken));
        var open = Qt3Xq10Links.ParseIssues(
            await File.ReadAllTextAsync(Qt3Xq10Links.OpenIssuesPath, cancellationToken)
        );

        var problems = Qt3Xq10Links.Verify(ids, links, open);

        await Assert.That(ids).IsNotEmpty();
        await Assert.That(problems).IsEmpty().Because(string.Join('\n', problems.Take(20)));
    }

    [Test]
    public async Task Verify_EntryWithoutLink_IsAProblem()
    {
        var problems = Qt3Xq10Links.Verify(["set/a", "set/b"], Qt3Xq10Links.ParseLinks("set/a\t#7\treason\n"), [7]);

        await Assert.That(problems).HasSingleItem();
        await Assert.That(problems[0]).Contains("set/b");
    }

    [Test]
    public async Task Verify_LinkToIssueOutsideTheOpenList_IsAProblem()
    {
        var problems = Qt3Xq10Links.Verify(["set/a"], Qt3Xq10Links.ParseLinks("set/a\t#8\treason\n"), [7]);

        await Assert.That(problems).HasSingleItem();
        await Assert.That(problems[0]).Contains("#8");
    }

    [Test]
    public async Task Verify_LinkWithoutBaselineEntry_IsAProblem()
    {
        var problems = Qt3Xq10Links.Verify([], Qt3Xq10Links.ParseLinks("set/a\t#7\treason\n"), [7]);

        await Assert.That(problems).HasSingleItem();
        await Assert.That(problems[0]).Contains("set/a");
    }

    [Test]
    public async Task ParseLinks_LineWithoutIssueNumber_Throws() =>
        await Assert.That(() => Qt3Xq10Links.ParseLinks("set/a\tseven\treason\n")).Throws<InvalidDataException>();

    [Test]
    [Arguments("prod-ForClause", 2793)]
    [Arguments("prod-LetClause", 2793)]
    [Arguments("prod-FLWORExpr", 2793)]
    [Arguments("prod-TypeswitchExpr", 2795)]
    [Arguments("prod-ValidateExpr", 2796)]
    [Arguments("prod-CompElemConstructor", 2798)]
    [Arguments("prod-DirElemConstructor", 2799)]
    [Arguments("prod-DirCommentConstructor", 2800)]
    [Arguments("prod-VarDecl", 2801)]
    [Arguments("prod-ModuleImport", 2803)]
    public async Task IssueFor_TestSetOfASlice_IsTheIssueOfThatSlice(string testSet, int issue) =>
        await Assert.That(Qt3Xq10Links.IssueFor($"{testSet}/case-1", "")).IsEqualTo(issue);

    [Test]
    public async Task IssueFor_QueryWithADirectComment_IsTheIssueOfTheDirectCommentSliceWhateverTheSet() =>
        await Assert.That(Qt3Xq10Links.IssueFor("fn-id/id-1", "<a>{1}<!-- c --></a>")).IsEqualTo(2800);

    [Test]
    public async Task IssueFor_DirectElementQuery_HasNoSliceThatOwnsIt() =>
        await Assert.That(Qt3Xq10Links.IssueFor("fn-id/id-1", "<a>{1}</a>")).IsNull();

    [Test]
    public async Task IssueFor_PrologSetterQuery_IsOwnedByNoSliceBecauseTheSetterSliceIsDone() =>
        await Assert
            .That(Qt3Xq10Links.IssueFor("prod-NamespaceDecl/case-1", "declare namespace p = \"urn:p\"; 1"))
            .IsNull();

    [Test]
    [Arguments("prod-BaseURIDecl/base-uri-26", 2931)]
    [Arguments("prod-FunctionDecl/K2-FunctionProlog-20", 2800)]
    [Arguments("prod-CastExpr/CastAs675", 2933)]
    [Arguments("misc-CombinedErrorCodes/XQTY0086_1", 3059)]
    [Arguments("fn-count/cbcl-count-002", 3055)]
    [Arguments("app-CatalogCheck/Catalog005", 3056)]
    [Arguments("prod-DirElemConstructor/cbcl-directconelem-001", 3057)]
    [Arguments("op-subtract-yearMonthDuration-from-dateTime/cbcl-subtract-yearMonthDuration-from-dateTime-002", 2736)]
    public async Task IssueFor_CaseWithABugIssueOfItsOwn_IsThatIssueWhateverItsQueryUses(string caseId, int issue) =>
        await Assert
            .That(Qt3Xq10Links.IssueFor(caseId, "for $x in (1, 2) return declare namespace a = \"b\"; $x"))
            .IsEqualTo(issue);

    [Test]
    public async Task IssueFor_CaseNoSliceOwns_IsNull() =>
        await Assert.That(Qt3Xq10Links.IssueFor("fn-abs/abs-1", "abs(1)")).IsNull();
}
