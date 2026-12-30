namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using NetEvolve.Schemas.Schematron.Xslt.Streaming;

public class StreamabilityAnalyzerTests
{
    [Test]
    [Arguments("snapshot(item)")]
    [Arguments("copy-of(item/part)")]
    public async Task Expression_Copies_AreGroundedAndConsuming(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Grounded);
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Consuming);
    }

    [Test]
    [Arguments("snapshot()", "snapshot(.)")]
    [Arguments("copy-of()", "copy-of(.)")]
    public async Task Expression_ZeroArgumentCopies_AnalyzeAsTheContextItemForm(string text, string explicitForm)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);
        var expected = StreamabilityAnalyzer.AnalyzeExpression(explicitForm, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Grounded);
        await Assert.That(result.Sweep).IsEqualTo(expected.Sweep);
        await Assert.That(result.IsStreamable).IsEqualTo(expected.IsStreamable);
    }

    [Test]
    public async Task Expression_CopyOfCrawlingElements_IsNotStreamable()
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression("snapshot(.//item)", StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("1")]
    [Arguments("'text'")]
    [Arguments("1.5e0")]
    [Arguments("$v")]
    [Arguments("()")]
    [Arguments("$v + 1")]
    public async Task Expression_WithoutContextAccess_IsGroundedAndMotionless(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Grounded);
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Motionless);
    }

    [Test]
    public async Task Expression_AttributeOfContext_IsStridingAndMotionless()
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression("@id", StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Striding);
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Motionless);
    }

    [Test]
    [Arguments("item")]
    [Arguments("item/part")]
    [Arguments("item/@id")]
    [Arguments("child::item")]
    public async Task Expression_ChildSteps_AreStridingAndConsuming(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Striding);
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Consuming);
    }

    [Test]
    [Arguments(".//item")]
    [Arguments("descendant::item")]
    [Arguments("item//part")]
    [Arguments("descendant-or-self::node()/item")]
    public async Task Expression_DescendantSteps_AreCrawlingAndConsuming(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Crawling);
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Consuming);
    }

    [Test]
    [Arguments("..")]
    [Arguments("parent::item")]
    [Arguments("ancestor::item")]
    [Arguments("ancestor-or-self::item")]
    [Arguments("following-sibling::item")]
    [Arguments("preceding-sibling::item")]
    [Arguments("following::item")]
    [Arguments("preceding::item")]
    [Arguments("item/..")]
    [Arguments("/root")]
    [Arguments("//item")]
    [Arguments("@id/@other")]
    public async Task Expression_UpwardSidewaysOrRootedNavigation_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
        await Assert.That(result.Reason).IsNotNull();
    }

    [Test]
    [Arguments("/root/item")]
    [Arguments("//item[@id]")]
    [Arguments("ancestor::item/preceding::part")]
    [Arguments("item/..")]
    public async Task Expression_OnGroundedContext_IsGroundedWhateverTheAxis(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Grounded);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Grounded);
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Motionless);
    }

    [Test]
    [Arguments("string(@id)", false)]
    [Arguments("string-length(@id) > 3", false)]
    [Arguments("name()", false)]
    [Arguments("local-name(.)", false)]
    [Arguments("@id = 'x'", false)]
    [Arguments("exists(@id)", false)]
    [Arguments("string(item)", true)]
    [Arguments("string()", true)]
    [Arguments("normalize-space(.)", true)]
    [Arguments("item = 'x'", true)]
    [Arguments("count(item)", true)]
    [Arguments("string(head(item))", true)]
    [Arguments("copy-of(head(item))", true)]
    [Arguments("sum(item/@price)", true)]
    [Arguments("count(.//part) + 1", true)]
    [Arguments("exists(item) and @id", true)]
    [Arguments("not(empty(item))", true)]
    [Arguments("max(item/@n) > 3", true)]
    public async Task Expression_AtomizingAndFoldingFunctions_AreGrounded(string text, bool consuming)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsEqualTo(StreamPosture.Grounded);
        await Assert.That(result.Sweep).IsEqualTo(consuming ? StreamSweep.Consuming : StreamSweep.Motionless);
    }

    [Test]
    [Arguments("count(item) + count(part)")]
    [Arguments("count(item) = count(part)")]
    [Arguments("item = part")]
    [Arguments("string-join((item, part))")]
    [Arguments("concat(item, part)")]
    [Arguments("-count(item) * count(part)")]
    [Arguments("(count(item), count(part))")]
    public async Task Expression_WithTwoConsumingOperands_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
        await Assert.That(result.Reason).IsNotNull();
    }

    [Test]
    [Arguments("item[@id = 'x']")]
    [Arguments("item[@id][@kind = 'y']")]
    [Arguments("item[1]")]
    [Arguments("item[position() = 2]")]
    [Arguments("@*[name() = 'id']")]
    [Arguments(".//part[starts-with(@id, 'p')]")]
    public async Task Expression_MotionlessPredicates_KeepThePostureOfTheStep(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Posture).IsNotEqualTo(StreamPosture.Grounded);
    }

    [Test]
    [Arguments("item[part]")]
    [Arguments("item[. = 'x']")]
    [Arguments("item[last()]")]
    [Arguments("item[count(part) > 1]")]
    [Arguments("item[../@id]")]
    [Arguments("item[string() = 'x']")]
    public async Task Expression_PredicateThatConsumesOrLooksAround_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("my:lookup(@id)")]
    [Arguments("key('k', @id)")]
    [Arguments("id(@ref)")]
    [Arguments("root(.)")]
    [Arguments("if (@id) then 1 else 2")]
    [Arguments("for $i in item return $i")]
    [Arguments("item union part")]
    [Arguments("item/string()")]
    [Arguments("(item)[1]")]
    [Arguments("item is part")]
    [Arguments("1 to count(item)")]
    [Arguments("let $n := item return $n")]
    [Arguments("function($x) { $x }")]
    [Arguments("last()")]
    [Arguments("(((")]
    public async Task Expression_OutsideTheConservativeSubset_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
        await Assert.That(result.Reason).IsNotNull();
    }

    [Test]
    public async Task Expression_LastOnGroundedContext_IsStreamable()
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression("last()", StreamPosture.Grounded);

        await Assert.That(result.IsStreamable).IsTrue();
    }

    [Test]
    public async Task Expression_NotStreamableResult_CarriesNoPostureClaim()
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression("..", StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
        await Assert.That(result.Reason).Contains("parent");
    }

    [Test]
    [Arguments("item")]
    [Arguments("/")]
    [Arguments("/root")]
    [Arguments("/root/item")]
    [Arguments("item/part")]
    [Arguments("item//part")]
    [Arguments("//part")]
    [Arguments("@id")]
    [Arguments("item/@id")]
    [Arguments("*")]
    [Arguments("text()")]
    [Arguments("comment()")]
    [Arguments("item | part")]
    [Arguments("item[@id]")]
    [Arguments("item[@id = 'x']/part")]
    [Arguments("item[starts-with(@id, 'p')]")]
    [Arguments("item[not(@hidden)]")]
    [Arguments("item[@a and @b]")]
    [Arguments("child::item")]
    [Arguments("attribute::id")]
    public async Task Pattern_OverSpineAndAttributes_IsStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzePattern(text);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Motionless);
    }

    [Test]
    [Arguments("item[part]")]
    [Arguments("item[1]")]
    [Arguments("item[last()]")]
    [Arguments("item[position() = 1]")]
    [Arguments("item[$n]")]
    [Arguments("item[count(@*)]")]
    [Arguments("item[. = 'x']")]
    [Arguments("item[string(.) = 'x']")]
    [Arguments("item[following-sibling::part]")]
    [Arguments("id('a')")]
    [Arguments("key('k', 'a')")]
    [Arguments("root(.)/item")]
    [Arguments("$v/item")]
    [Arguments("my:fn(.)")]
    [Arguments("item intersect part")]
    [Arguments("ancestor::item")]
    [Arguments("following-sibling::item")]
    [Arguments("self::item")]
    [Arguments("descendant::item")]
    [Arguments(".")]
    [Arguments("item | part[child]")]
    [Arguments("(((")]
    public async Task Pattern_ThatCountsConsumesOrLooksAround_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzePattern(text);

        await Assert.That(result.IsStreamable).IsFalse();
        await Assert.That(result.Reason).IsNotNull();
    }

    [Test]
    [Arguments("item[max(.) > 3]")]
    [Arguments("item[sum(.) > 3]")]
    [Arguments("item[avg(.) > 3]")]
    [Arguments("item[min(.) > 3]")]
    public async Task Expression_AggregateOfTheContextNodeInAPredicate_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    public async Task Expression_AggregateOfTheContextNode_Consumes()
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression("sum(.)", StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Consuming);
    }

    [Test]
    [Arguments("string-join(.//section)")]
    [Arguments(".//item = 'x'")]
    [Arguments("sum(.//item)")]
    [Arguments("data(descendant::item)")]
    [Arguments("string(.//item)")]
    public async Task Expression_AtomizingCrawlingElements_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("sum(.//part/@price)")]
    [Arguments("count(.//part)")]
    [Arguments("exists(.//part)")]
    [Arguments(".//part/@price = 3")]
    public async Task Expression_CrawlingAttributesAndCounts_AreStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Consuming);
    }

    [Test]
    [Arguments("title")]
    [Arguments("count(part)")]
    [Arguments("string()")]
    [Arguments("@id = 'x' and exists(part)")]
    public async Task Expression_ConsumingOverACrawlingContext_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Crawling);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("@id")]
    [Arguments("name()")]
    [Arguments("string(@id)")]
    [Arguments("@id = 'x'")]
    [Arguments("1")]
    public async Task Expression_MotionlessOverACrawlingContext_IsStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Crawling);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Sweep).IsEqualTo(StreamSweep.Motionless);
    }

    [Test]
    [Arguments("fn:count(item)")]
    [Arguments("f:count(item)")]
    [Arguments("fn:string(@id)")]
    public async Task Expression_PrefixedFunctionName_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions}count(item)")]
    [Arguments("count(item)")]
    public async Task Expression_UnprefixedOrExplicitFunctionNamespace_IsStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
    }

    [Test]
    public async Task Expression_AGroundedStepAfterAConsumingStep_StaysConsuming()
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression("item/$v", StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("item[sum(.) > 3]")]
    [Arguments("item[fn:not(@a)]")]
    public async Task Pattern_AggregateOrPrefixedFunction_IsNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzePattern(text);

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("'a' || 'b'", false)]
    [Arguments("@id || 'b'", false)]
    [Arguments("item || 'b'", true)]
    [Arguments("(1, count(item))", true)]
    [Arguments("($v)[1]", false)]
    [Arguments("($v)[..]", false)]
    [Arguments("$v/a", false)]
    [Arguments("$v/a/b", false)]
    [Arguments("count(item)/string()", true)]
    [Arguments("$v/string()", false)]
    [Arguments("self::item", false)]
    [Arguments("self::item[@id]", false)]
    [Arguments("sum(item/@price, 0)", true)]
    [Arguments("name(@a)", false)]
    public async Task Expression_AdditionalStreamableShapes_AreRecognized(string text, bool consuming)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Sweep).IsEqualTo(consuming ? StreamSweep.Consuming : StreamSweep.Motionless);
    }

    [Test]
    [Arguments("(.., 1)")]
    [Arguments("(item, 1)")]
    [Arguments("(..)[1]")]
    [Arguments("($v)[my:f()]")]
    [Arguments("count()")]
    [Arguments("sum(item/@price, item)")]
    [Arguments("sum(item/@price, ..)")]
    [Arguments("name(@a, @b)")]
    [Arguments("name(..)")]
    [Arguments("name(item)")]
    [Arguments("element(foo)")]
    [Arguments("item/element(foo, xs:string)")]
    [Arguments("namespace::p")]
    [Arguments("$v/..[my:f()]")]
    [Arguments("my:f(1)")]
    [Arguments("a/@b/x")]
    public async Task Expression_AdditionalRejectedShapes_AreNotStreamable(string text)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, StreamPosture.Striding);

        await Assert.That(result.IsStreamable).IsFalse();
        await Assert.That(result.Reason).IsNotNull();
    }

    [Test]
    [Arguments("(item | part)")]
    [Arguments("item[(@a)]")]
    [Arguments("item[@a = 'x' or not(@b)]")]
    [Arguments("item[@a/x]", false)]
    [Arguments("item[element(foo)]", false)]
    [Arguments("element(foo)", false)]
    [Arguments("item[1 + 1]", false)]
    [Arguments("item[()]", false)]
    [Arguments("item[($v)]", false)]
    [Arguments("item[$v/string()]", false)]
    [Arguments("item//part[@a]", true)]
    [Arguments("item/descendant-or-self::part", false)]
    [Arguments("item/descendant-or-self::node()[@a]/part", false)]
    [Arguments("namespace::p", false)]
    [Arguments("following::item", false)]
    public async Task Pattern_AdditionalShapes_AreClassified(string text, bool streamable = true)
    {
        var result = StreamabilityAnalyzer.AnalyzePattern(text);

        await Assert.That(result.IsStreamable).IsEqualTo(streamable);
    }

    [Test]
    public async Task Analysis_StreamableAndNotStreamable_AreDistinguishable()
    {
        var ok = StreamAnalysis.Streamable(StreamPosture.Crawling, StreamSweep.Consuming);
        var bad = StreamAnalysis.NotStreamable("because");

        await Assert.That(ok.IsStreamable).IsTrue();
        await Assert.That(ok.Reason).IsNull();
        await Assert.That(bad.IsStreamable).IsFalse();
        await Assert.That(bad.Reason).IsEqualTo("because");
    }

    [Test]
    public async Task AnalyzeExpression_NullText_Throws()
    {
        await Assert
            .That(() => StreamabilityAnalyzer.AnalyzeExpression(null!, StreamPosture.Grounded))
            .Throws<ArgumentNullException>();
        await Assert.That(() => StreamabilityAnalyzer.AnalyzePattern(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    [Arguments("accumulator-before('c')", StreamPosture.Striding, StreamSweep.Motionless)]
    [Arguments("accumulator-after('c')", StreamPosture.Striding, StreamSweep.Consuming)]
    [Arguments("accumulator-after('c')", StreamPosture.Grounded, StreamSweep.Motionless)]
    public async Task Expression_AccumulatorCall_HasTheSweepOfItsPhase(string text, object context, object sweep)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, (StreamPosture)context);

        await Assert.That(result.IsStreamable).IsTrue();
        await Assert.That(result.Sweep).IsEqualTo((StreamSweep)sweep);
    }

    [Test]
    public async Task Pattern_WithAnAccumulatorCall_IsNotStreamable()
    {
        var result = StreamabilityAnalyzer.AnalyzePattern("item[accumulator-before('c') = 1]");

        await Assert.That(result.IsStreamable).IsFalse();
    }

    [Test]
    [Arguments("(")]
    [Arguments("/a/b")]
    [Arguments("a//b")]
    [Arguments("a/@b")]
    public async Task TryGetBurstDepth_OtherThanChildNames_IsFalse(string select)
    {
        var found = StreamabilityAnalyzer.TryGetBurstDepth(select, out var depth);

        await Assert.That(found).IsFalse();
        await Assert.That(depth).IsZero();
    }

    [Test]
    [Arguments("(", false)]
    [Arguments("()", true)]
    [Arguments("a", false)]
    public async Task IsContextFree_AcceptsLiteralsAndVariables(string select, bool expected) =>
        await Assert.That(StreamabilityAnalyzer.IsContextFree(select)).IsEqualTo(expected);

    [Test]
    [Arguments("(", false)]
    [Arguments("(1)", true)]
    [Arguments("()", true)]
    [Arguments("(1, 'a')", true)]
    [Arguments("(1, a)", false)]
    [Arguments("-1", true)]
    [Arguments("1 = 2", true)]
    [Arguments("name(a)", true)]
    [Arguments("position()", true)]
    [Arguments("current-grouping-key()", true)]
    [Arguments("current-group()", false)]
    public async Task IsAtomicValued_AcceptsExpressionsThatCannotGiveNodes(string text, bool expected) =>
        await Assert.That(StreamabilityAnalyzer.IsAtomicValued(text)).IsEqualTo(expected);
}
