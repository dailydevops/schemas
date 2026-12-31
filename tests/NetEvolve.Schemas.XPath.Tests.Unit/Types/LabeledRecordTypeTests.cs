namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Labeled record types of XPath 4.0 (Record Types): nominal matching, subtyping, coercion, cast, and <c>but with</c>.</summary>
public class LabeledRecordTypeTests
{
    private const string Ada = "map{'name': 'Ada', 'age': 36}";

    [Test]
    [Arguments("map{'name': 'Ada', 'age': 36} instance of t:person", "boolean:False")]
    [Arguments("map{} instance of t:person", "boolean:False")]
    [Arguments("5 instance of t:person", "boolean:False")]
    [Arguments("() instance of t:person?", "boolean:True")]
    [Arguments("() instance of t:person", "boolean:False")]
    [Arguments("map{'name': 'Ada', 'age': 36} instance of record(*)", "boolean:False")]
    public async Task InstanceOf_PlainMap_IsNotAnInstanceOfALabeledRecordType(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments($"({Ada} coerce as t:person) instance of t:person", "boolean:True")]
    [Arguments($"({Ada} coerce as t:person) instance of record(*)", "boolean:True")]
    [Arguments($"({Ada} coerce as t:person) instance of map(*)", "boolean:True")]
    [Arguments($"({Ada} coerce as t:person) instance of map(xs:string, item()*)", "boolean:True")]
    [Arguments($"({Ada} coerce as t:person) instance of record(name as xs:string, age as xs:integer)", "boolean:True")]
    [Arguments($"({Ada} coerce as t:person) instance of record(name)", "boolean:False")]
    [Arguments($"({Ada} coerce as t:person) instance of t:student", "boolean:False")]
    [Arguments($"({Ada} coerce as t:person) instance of t:twin-a", "boolean:False")]
    [Arguments($"({Ada} coerce as t:person) instance of function(*)", "boolean:True")]
    public async Task InstanceOf_LabeledRecord_MatchesByLabel(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(map{'x': 1} coerce as t:twin-a) instance of t:twin-b", "boolean:False")]
    [Arguments("(map{'x': 1} coerce as t:twin-b) instance of t:twin-a", "boolean:False")]
    [Arguments("(map{'x': 1} coerce as t:twin-a) instance of t:twin-a", "boolean:True")]
    public async Task InstanceOf_TypesWithTheSameFields_AreDistinct(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(map{'name': 'Bo', 'school': 'X'} coerce as t:student) instance of t:person", "boolean:True")]
    [Arguments("(map{'name': 'Bo', 'school': 'X'} coerce as t:student) instance of t:student", "boolean:True")]
    [Arguments("(map{'name': 'Bo'} coerce as t:person) instance of t:student", "boolean:False")]
    public async Task InstanceOf_RecordOfAnExtendingType_MatchesTheBaseTypeOnly(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task Treat_PlainMap_AsLabeledRecordType_FailsWithXPDY0050() =>
        await Assert.That(LabeledRecordFixture.Code($"{Ada} treat as t:person")).IsEqualTo("XPDY0050");

    [Test]
    public async Task Treat_LabeledRecord_AsItsType_ReturnsTheRecord() =>
        await Assert
            .That(LabeledRecordFixture.Run($"(({Ada} coerce as t:person) treat as t:person)?name"))
            .IsEqualTo("string:Ada");

    [Test]
    [Arguments("() instance of t:list?", "boolean:True")]
    [Arguments("() instance of t:tree*", "boolean:True")]
    [Arguments("(map{'value': 1, 'next': ()} coerce as t:list) instance of t:list", "boolean:True")]
    public async Task InstanceOf_RecursiveRecordType_BindsWithoutOverflow(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task Coerce_RecursiveRecord_LabelsEveryLevel() =>
        await Assert
            .That(
                LabeledRecordFixture.Run(
                    "let $l := map{'value': 1, 'next': map{'value': 2, 'next': map{'value': 3, 'next': ()}}} coerce as t:list "
                        + "return ($l?next instance of t:list, $l?next?next instance of t:list, $l?next?next?value)"
                )
            )
            .IsEqualTo("boolean:True, boolean:True, integer:3");

    // The nested value is coerced as well: it has an entry that names no field, so the whole coercion fails.
    [Test]
    public async Task Coerce_RecursiveRecord_WithASurplusEntryInANestedField_Fails() =>
        await Assert
            .That(LabeledRecordFixture.Code("map{'value': 1, 'next': map{'value': 2, 'bogus': 3}} coerce as t:list"))
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task Coerce_MutuallyRecursiveRecords_LabelsEveryLevel() =>
        await Assert
            .That(
                LabeledRecordFixture.Run(
                    "let $t := map{'label': 'a', 'kids': map{'trees': (map{'label': 'b', 'kids': map{'trees': ()}})}} coerce as t:tree "
                        + "return ($t?kids instance of t:forest, $t?kids?trees instance of t:tree+, $t?kids?trees?kids instance of t:forest)"
                )
            )
            .IsEqualTo("boolean:True, boolean:True, boolean:True");

    [Test]
    public async Task Coerce_ValuesAreConvertedToTheFieldTypes() =>
        await Assert
            .That(LabeledRecordFixture.Run("(map{'v': 3} coerce as t:measure)?v instance of xs:double"))
            .IsEqualTo("boolean:True");

    [Test]
    public async Task Coerce_MissingFieldWithADefault_TakesTheDefault() =>
        await Assert
            .That(LabeledRecordFixture.Run("(map{'name': 'Ada'} coerce as t:person)?age"))
            .IsEqualTo("integer:18");

    [Test]
    public async Task Coerce_DeliversTheEntriesInTheOrderOfTheFieldDeclarations() =>
        await Assert
            .That(LabeledRecordFixture.KeysOf("map{'age': 3, 'name': 'Ada'} coerce as t:person"))
            .IsEqualTo("name,age");

    [Test]
    [Arguments("map{'name': 'Ada', 'age': 36, 'shoe': 41} coerce as t:person")]
    [Arguments("map{'age': 36} coerce as t:person")]
    [Arguments("map{'name': 'Ada', 'age': 'old'} coerce as t:person")]
    [Arguments("map{1: 'x'} coerce as t:twin-a")]
    [Arguments("5 coerce as t:person")]
    [Arguments("() coerce as t:person")]
    [Arguments("(map{'x': 1}, map{'x': 2}) coerce as t:twin-a")]
    public async Task Coerce_ValueThatCannotBecomeTheRecord_FailsWithXPTY0004(string expression) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Coerce_RecordOfAnExtendingType_IsReturnedUnchanged() =>
        await Assert
            .That(
                LabeledRecordFixture.LabelOf(
                    "(map{'name': 'Bo', 'school': 'X'} coerce as t:student) coerce as t:person"
                )
            )
            .IsEqualTo("student");

    [Test]
    public async Task Coerce_RecordOfAnotherType_RelabelsAndKeepsTheFields() =>
        await Assert
            .That(LabeledRecordFixture.LabelOf("(map{'x': 1} coerce as t:twin-a) coerce as t:twin-b"))
            .IsEqualTo("twin-b");

    [Test]
    public async Task Coerce_FixedField_TakesTheInitialValue() =>
        await Assert.That(LabeledRecordFixture.Run("(map{'n': 1} coerce as t:tagged)?kind")).IsEqualTo("string:k");

    [Test]
    public async Task Coerce_SuppliedEntryForAFixedField_FailsWithXPTY0004() =>
        await Assert
            .That(LabeledRecordFixture.Code("map{'kind': 'other', 'n': 1} coerce as t:tagged"))
            .IsEqualTo("XPTY0004");

    [Test]
    [Arguments("map{'lo': 1, 'hi': 2} coerce as t:range", "")]
    [Arguments("map{'lo': 2, 'hi': 2} coerce as t:range", "")]
    [Arguments("map{'lo': 3, 'hi': 2} coerce as t:range", "XPDY0157")]
    public async Task Coerce_IntegrityConstraint_IsCheckedOnTheResult(string expression, string code) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("map{'name': 'Ada', 'age': 36, 'shoe': 41} cast as t:person", "name,age")]
    [Arguments("map{'age': 36, 'name': 'Ada'} cast as t:person", "name,age")]
    public async Task Cast_DiscardsSurplusEntriesAndOrdersByFieldDeclaration(string expression, string keys) =>
        await Assert.That(LabeledRecordFixture.KeysOf(expression)).IsEqualTo(keys);

    [Test]
    public async Task Cast_LabelsTheResultWithTheTarget() =>
        await Assert
            .That(LabeledRecordFixture.LabelOf("map{'name': 'Ada', 'shoe': 41} cast as t:person"))
            .IsEqualTo("person");

    [Test]
    public async Task Cast_ValuesThatMatchAreKeptAndOthersAreCast() =>
        await Assert
            .That(LabeledRecordFixture.Run("(map{'name': 'Ada', 'age': '36'} cast as t:person)?age"))
            .IsEqualTo("integer:36");

    [Test]
    public async Task Cast_MissingFieldWithADefault_TakesTheDefault() =>
        await Assert
            .That(LabeledRecordFixture.Run("(map{'name': 'Ada'} cast as t:person)?age"))
            .IsEqualTo("integer:18");

    [Test]
    public async Task Cast_RecordOfAnExtendingType_CreatesARecordOfTheTargetWithoutTheAdditionalFields()
    {
        const string student = "(map{'name': 'Bo', 'school': 'X'} coerce as t:student)";

        await Assert.That(LabeledRecordFixture.LabelOf($"{student} cast as t:person")).IsEqualTo("person");
        await Assert.That(LabeledRecordFixture.KeysOf($"{student} cast as t:person")).IsEqualTo("name,age");
    }

    [Test]
    [Arguments("map{'name': 'Ada'} cast as t:person", "")]
    [Arguments("map{'age': 3} cast as t:person", "XPTY0004")]
    [Arguments("map{'name': 'Ada', 'age': 'x'} cast as t:person", "FORG0001")]
    [Arguments("5 cast as t:person", "XPTY0004")]
    [Arguments("() cast as t:person", "XPTY0004")]
    [Arguments("() cast as t:person?", "")]
    [Arguments("map{'lo': 3, 'hi': 2} cast as t:range", "XPDY0157")]
    [Arguments("map{'kind': 'other', 'n': 1} cast as t:tagged", "XPTY0004")]
    public async Task Cast_ReportsTheErrorsOfTheDraft(string expression, string code) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo(code);

    // Casting to a labeled record type casts a field value by the rules of casting to a sequence type (XPath 4.0, Casting to a Sequence Type).
    [Test]
    [Arguments("(map{'m': map{'a': xs:untypedAtomic('1')}} cast as t:with-map)?m?a", "integer:1")]
    [Arguments("(map{'a': [xs:untypedAtomic('1'), xs:untypedAtomic('2')]} cast as t:with-array)?a?2", "integer:2")]
    [Arguments("(map{'c': 'true'} cast as t:with-choice)?c", "boolean:True")]
    [Arguments("(map{'c': '7'} cast as t:with-choice)?c", "integer:7")]
    [Arguments("(map{'e': xs:untypedAtomic('red')} cast as t:with-enum)?e", "string:red")]
    [Arguments("(map{'r': map{'x': xs:untypedAtomic('3')}} cast as t:with-record)?r?x", "integer:3")]
    [Arguments(
        "(map{'m': (map{'a': 1}, map{'a': xs:untypedAtomic('2')})} cast as t:with-items)?m?a",
        "integer:1, integer:2"
    )]
    public async Task Cast_FieldValue_IsCastToAMapArrayChoiceEnumOrSimpleRecordType(
        string expression,
        string expected
    ) => await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{'m': 5} cast as t:with-map", "XPTY0004")]
    [Arguments("map{'a': 5} cast as t:with-array", "XPTY0004")]
    [Arguments("map{'c': 'x'} cast as t:with-choice", "FORG0001")]
    [Arguments("map{'c': map{}} cast as t:with-choice", "XPTY0004")]
    [Arguments("map{'e': 'blue'} cast as t:with-enum", "FORG0001")]
    [Arguments("map{'r': 5} cast as t:with-record", "XPTY0004")]
    [Arguments("map{'r': map{'y': 1}} cast as t:with-record", "XPTY0004")]
    public async Task Cast_FieldValueThatCannotBeCast_ReportsTheError(string expression, string code) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("map{'c': 'true'} castable as t:with-choice", "boolean:True")]
    [Arguments("map{'c': 'x'} castable as t:with-choice", "boolean:False")]
    [Arguments("map{'e': 'blue'} castable as t:with-enum", "boolean:False")]
    [Arguments("map{'r': map{'x': xs:untypedAtomic('3')}} castable as t:with-record", "boolean:True")]
    [Arguments("map{'m': 5} castable as t:with-map", "boolean:False")]
    public async Task Castable_FieldValue_ReportsWhetherItCanBeCast(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    // XPath 4.0, Lookup Expressions: a key that no field of the labeled record type declares is a type error; a plain map and a simple record give nothing.
    [Test]
    [Arguments("(map{'name': 'Ada'} coerce as t:person)?shoe")]
    [Arguments("(map{'name': 'Ada'} coerce as t:person)?('name', 'shoe')")]
    [Arguments("(map{'name': 'Ada'} coerce as t:person)?3")]
    [Arguments("(map{'name': 'Bo'} coerce as t:student)?shoe")]
    [Arguments("let $p := map{'name': 'Ada'} coerce as t:person return $p?(upper-case('x'))")]
    public async Task Lookup_KeyThatIsNoFieldOfALabeledRecord_FailsWithXPTY0004(string expression) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("(map{'name': 'Ada'} coerce as t:person)?name", "string:Ada")]
    [Arguments("(map{'name': 'Bo'} coerce as t:student)?age", "integer:18")]
    [Arguments("(map{'name': 'Bo'} coerce as t:student)?school", "()")]
    [Arguments("(map{'name': 'Ada'} coerce as t:person)?('name')", "string:Ada")]
    [Arguments("count((map{'name': 'Ada'} coerce as t:person)?*)", "integer:2")]
    [Arguments("map{'name': 'Ada'}?shoe", "()")]
    [Arguments("(map{'name': 'Ada'} coerce as record(name as xs:string))?shoe", "()")]
    [Arguments("(map{'name': 'Ada'} coerce as t:person) ! ?name", "string:Ada")]
    public async Task Lookup_KeyThatIsAFieldOrWildcardOrOnAPlainMap_ReturnsTheValue(
        string expression,
        string expected
    ) => await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    // The cast works without an evaluation context, as a host calls it when it has none.
    [Test]
    public async Task Cast_WithoutAnEvaluationContext_CastsAStructuredFieldValue()
    {
        var key = XdmItem.FromString("c");
        var value = XdmSequence.Create(XdmItem.FromString("true"));
        var source = XdmMap.Empty.Put(in key, value);

        var record = LabeledRecordFixture
            .TypeNamed("with-choice")
            .Cast(source, UntypedAnnotationSource.Instance, limits: null);

        _ = record.TryGet(in key, out var cast);
        await Assert.That(cast[0].TryGetBoolean(out var flag) && flag).IsTrue();
    }

    [Test]
    public async Task Cast_EmptyOperandWithTheOptionalMarker_IsTheEmptySequence() =>
        await Assert.That(LabeledRecordFixture.Run("() cast as t:person?")).IsEqualTo("()");

    [Test]
    [Arguments("map{'name': 'Ada'} castable as t:person", "boolean:True")]
    [Arguments("map{'age': 3} castable as t:person", "boolean:False")]
    [Arguments("5 castable as t:person", "boolean:False")]
    [Arguments("() castable as t:person?", "boolean:True")]
    [Arguments("() castable as t:person", "boolean:False")]
    public async Task Castable_ReportsWhetherTheCastSucceeds(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task ButWith_LabeledRecord_KeepsTheLabelAndReplacesTheEntries()
    {
        const string expression = "(map{'name': 'Ada', 'age': 36} coerce as t:person) but with map{'age': 37}";

        await Assert.That(LabeledRecordFixture.LabelOf(expression)).IsEqualTo("person");
        await Assert.That(LabeledRecordFixture.Run($"({expression})?age")).IsEqualTo("integer:37");
    }

    [Test]
    [Arguments("(map{'n': 1} coerce as t:tagged) but with map{'n': 2}", "")]
    [Arguments("(map{'n': 1} coerce as t:tagged) but with map{'kind': 'x'}", "XPTY0004")]
    [Arguments("(map{'name': 'Ada'} coerce as t:person) but with map{'shoe': 1}", "XPTY0004")]
    [Arguments("(map{'lo': 1, 'hi': 2} coerce as t:range) but with map{'lo': 3}", "XPDY0157")]
    [Arguments("(map{'lo': 1, 'hi': 2} coerce as t:range) but with map{'lo': 3, 'hi': 4}", "")]
    public async Task ButWith_LabeledRecord_AppliesTheCoercionRules(string expression, string code) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("map{'a': 1} but with map{'b': 2}")]
    [Arguments("map{'a': 2, 'b': 3} but with map{'a': 1}")]
    public async Task ButWith_PlainMap_IsATypeError(string expression) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("map:put(map{'name': 'Ada'} coerce as t:person, 'age', 1)")]
    [Arguments("map:remove(map{'name': 'Ada'} coerce as t:person, 'age')")]
    [Arguments("map:remove(map{'name': 'Ada'} coerce as t:person, 'unknown')")]
    [Arguments("map:merge(map{'name': 'Ada'} coerce as t:person)")]
    public async Task MapFunctions_OnARecord_DeliverAPlainMap(string expression) =>
        await Assert.That(LabeledRecordFixture.LabelOf(expression)).IsNull();

    [Test]
    public async Task FunctionParameter_OfALabeledRecordType_CoercesAMap()
    {
        const string function = "function($p as t:person) { $p?name }";

        await Assert.That(LabeledRecordFixture.Run($"{function}({Ada})")).IsEqualTo("string:Ada");
        await Assert.That(LabeledRecordFixture.Run($"{function}({Ada} coerce as t:person)")).IsEqualTo("string:Ada");
        await Assert
            .That(LabeledRecordFixture.Run("function($p as t:person) { $p?age }(map{'name': 'Ada'})"))
            .IsEqualTo("integer:18");
        await Assert.That(LabeledRecordFixture.Code($"{function}(map{{'age': 3}})")).IsEqualTo("XPTY0004");
        await Assert.That(LabeledRecordFixture.Code($"{function}(5)")).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task FunctionParameter_OfALabeledRecordType_GivesTheArgumentALabel() =>
        await Assert
            .That(LabeledRecordFixture.Run("function($p as t:person) { $p instance of t:person }(map{'name': 'Ada'})"))
            .IsEqualTo("boolean:True");

    [Test]
    public async Task FunctionResult_OfALabeledRecordType_CoercesAMap()
    {
        await Assert
            .That(LabeledRecordFixture.Run("(function() as t:person { map{'name': 'Ada'} }() instance of t:person)"))
            .IsEqualTo("boolean:True");
        await Assert
            .That(LabeledRecordFixture.Code("function() as t:person { map{'shoe': 1} }()"))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("function($x as t:twin-a) as item()* { $x } instance of function(t:twin-a) as item()*", "True")]
    [Arguments("function($x as t:twin-a) as item()* { $x } instance of function(t:twin-b) as item()*", "False")]
    [Arguments("function($x as t:person) as item()* { $x } instance of function(t:student) as item()*", "False")]
    [Arguments("function($x as t:student) as item()* { $x } instance of function(t:person) as item()*", "False")]
    [Arguments("function($x as item()*) as item()* { $x } instance of function(t:person) as item()*", "False")]
    [Arguments("function($x as record(*)) as item()* { $x } instance of function(t:person) as item()*", "False")]
    [Arguments("function($x as t:person) as item()* { $x } instance of function(record(*)) as item()*", "False")]
    [Arguments("function($x as map(*)) as item()* { $x } instance of function(t:person) as item()*", "False")]
    [Arguments("function($x as record(*)) as item()* { $x } instance of function(record(*)) as item()*", "True")]
    public async Task InstanceOf_FunctionTest_ComparesLabeledRecordTypesInParameterPosition(
        string expression,
        string expected
    ) => await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo($"boolean:{expected}");

    [Test]
    [Arguments("function() as t:person { () } instance of function() as t:person", "True")]
    [Arguments("function() as t:student { () } instance of function() as t:person", "True")]
    [Arguments("function() as t:person { () } instance of function() as t:student", "False")]
    [Arguments("function() as t:twin-a { () } instance of function() as t:twin-b", "False")]
    [Arguments("function() as t:person { () } instance of function() as record(*)", "True")]
    [Arguments("function() as record(*) { () } instance of function() as t:person", "False")]
    [Arguments("function() as t:person { () } instance of function() as map(*)", "True")]
    [Arguments("function() as t:person { () } instance of function() as map(xs:string, item()*)", "True")]
    [Arguments("function() as t:person { () } instance of function() as map(xs:string, xs:string)", "False")]
    [Arguments("function() as record(*) { () } instance of function() as map(*)", "True")]
    public async Task InstanceOf_FunctionTest_ComparesLabeledRecordTypesInResultPosition(
        string expression,
        string expected
    ) => await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo($"boolean:{expected}");

    [Test]
    public async Task Cast_RecursiveRecord_CastsEveryLevel()
    {
        const string expression =
            "map{'value': 1, 'next': map{'value': 2, 'junk': 0, 'next': map{'value': 3, 'next': ()}}} cast as t:list";

        await Assert
            .That(
                LabeledRecordFixture.Run(
                    $"let $l := {expression} return ($l?next instance of t:list, $l?next?next instance of t:list, map:size($l?next))"
                )
            )
            .IsEqualTo("boolean:True, boolean:True, integer:2");
    }

    [Test]
    public async Task Cast_MutuallyRecursiveRecords_CastsEveryItemAndLevel() =>
        await Assert
            .That(
                LabeledRecordFixture.Run(
                    "let $t := map{'label': 'a', 'kids': map{'trees': (map{'label': 'b', 'kids': map{'trees': (), 'junk': 1}}, map{'label': 'c', 'kids': map{'trees': ()}})}} cast as t:tree "
                        + "return ($t?kids instance of t:forest, count($t?kids?trees[. instance of t:tree]), map:size($t?kids?trees[1]?kids))"
                )
            )
            .IsEqualTo("boolean:True, integer:2, integer:1");

    [Test]
    public async Task Cast_NestedFieldThatIsNoMap_FailsWithXPTY0004() =>
        await Assert.That(LabeledRecordFixture.Code("map{'value': 1, 'next': 5} cast as t:list")).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("(map{'n': 1, 'a': 'x'} coerce as t:kinded-a) cast as t:kinded-b", "")]
    [Arguments("(map{'n': 1} coerce as t:kinded) cast as t:kinded-b", "")]
    [Arguments("(map{'n': 1, 'a': 'x'} coerce as t:kinded-a) cast as t:kinded", "")]
    [Arguments("map{'kind': 'k', 'n': 1} cast as t:kinded-b", "XPTY0004")]
    [Arguments("(map{'n': 1, 'a': 'x'} coerce as t:kinded-a) cast as t:twin-a", "XPTY0004")]
    public async Task Cast_FixedFieldEntry_IsAllowedFromARecordInTheHierarchy(string expression, string code) =>
        await Assert.That(LabeledRecordFixture.Code(expression)).IsEqualTo(code);

    [Test]
    public async Task Coerce_RecordOfABaseType_MayCarryTheFixedField() =>
        await Assert
            .That(LabeledRecordFixture.LabelOf("(map{'n': 1} coerce as t:kinded) coerce as t:kinded-b"))
            .IsEqualTo("kinded-b");

    [Test]
    public async Task Coerce_KeyThatIsTheSameKeyAsAFieldName_NamesTheField() =>
        await Assert
            .That(LabeledRecordFixture.Run("(map{xs:anyURI('name'): 'Ada'} coerce as t:person)?name"))
            .IsEqualTo("string:Ada");

    [Test]
    [Arguments("(map{'name': 'Ada'} cast as t:human) instance of t:person", "boolean:True")]
    [Arguments("(map{'name': 'Ada'} coerce as t:human) instance of t:human", "boolean:True")]
    [Arguments("map{'name': 'Ada'} castable as t:human", "boolean:True")]
    public async Task Cast_AliasOfALabeledRecordType_IsTheRecordType(string expression, string expected) =>
        await Assert.That(LabeledRecordFixture.Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task InstanceOf_UnknownTypeName_StillFailsWithXPST0051() =>
        await Assert.That(LabeledRecordFixture.Code("map{} instance of t:nothing")).IsEqualTo("XPST0051");

    [Test]
    [Arguments("map{'name': 'Ada'} instance of t:person")]
    [Arguments("function($p as t:person?) { $p }(())")]
    [Arguments("(map{'name': 'Ada'} cast as t:person)?name")]
    [Arguments("map{'name': 'Ada'} castable as t:person")]
    public async Task Compile_LabeledRecordType_WithStaticTyping_Succeeds(string expression) =>
        await Assert.That(LabeledRecordFixture.Code(expression, staticTyping: true)).IsEqualTo(string.Empty);

    [Test]
    public async Task Coerce_FieldWithItsOwnStaticContext_ResolvesItsTypeThere()
    {
        await Assert.That(LabeledRecordFixture.LabelOf("map{'n': 1} coerce as t:own-context")).IsEqualTo("own-context");
        await Assert.That(LabeledRecordFixture.Code("map{'n': 'x'} coerce as t:own-context")).IsEqualTo("XPTY0004");
    }
}
