# XPath 4.0 grammar audit

This page audits the grammar of the `V40` language version of `NetEvolve.Schemas.XPath` against the XPath 4.0 draft. It is the result of [#2770](https://github.com/dailydevops/schemas/issues/2770) and belongs to the `xpath4` binding of [#50](https://github.com/dailydevops/schemas/issues/50).

## Baseline

| Item | Value |
| --- | --- |
| Repository | [qt4cg/qtspecs](https://github.com/qt4cg/qtspecs), branch `main` (the baseline decision on #50) |
| Commit | `f0c99407a0db5b0f23fe892f2c6a66602aaece49` |
| Commit date | 2026-12-15 (17:58 UTC) |
| Audit date | 2026-12-23 |
| Grammar source | `specifications/grammar-40/xpath-grammar.xml`, every production that is not restricted to `xquery40`, `xslt40-patterns`, `fulltext`, `scripting`, or an update language |
| Engine state | `main` of this repository at the time of the audit (record types of #2819 included) |

## Method

1. The productions of the language `xpath40` were read from the grammar file of the pinned commit: 176 productions here, plus the productions that exist only in the XQuery grammar (see the last section).
2. For each production, a probe expression was compiled under `V40` (and under `V31` for the comparison) with the internal compile entry that hosts use. A status of **supported** means that every probe of the row compiles; a status of **gap** means that the probe fails with XPST0003 or XPST0017, and the row links the issue that fixes it. An XPST0008 on a schema declaration that the probe does not provide counts as a successful parse.
3. The evidence column names the TUnit test class that proves the construct on `main`; paths are relative to `tests/NetEvolve.Schemas.XPath.Tests.Unit/`. For productions of XPath 2.0 to 3.1, the class is the parser test of that version. A gap has no test yet; its issue describes the failing test (test first).
4. Probes use the variables `$d` (a document node), `$f` (an inline function), `$m` (a map with a function), and `$x`, which a wrapper `let` binds.

Totals: **119** supported, **55** gap (each with an issue), **2** out of scope with a reason. XQuery-only productions are listed separately below.

## Project extension

The ternary `C ?? T !! E` is parsed under `V40` but is not a production of the pinned draft. It stays a documented project extension (decision on #50, 2026-12-23).

## Productions

| Production | Status | Probe | Evidence / issue |
| --- | --- | --- | --- |
| `XPath` | gap | `declare namespace a = 'u'; 1` | failing test described in #2844 |
| `NamespaceDecl` | gap | `declare namespace a = 'u'; 1` | failing test described in #2844 |
| `DefaultElementNamespaceDecl` | gap | `declare default element namespace 'u'; 1` | failing test described in #2844 |
| `Constant` | supported | `$x instance of jnode(true())` | `Syntax/V40/XPath40JNodeTypeParserTests.cs`; the key selector of `JNodeType` accepts a string, numeric, boolean, or QName literal |
| `FunctionSignature` | supported | `fn($a as xs:integer) as xs:integer { $a }` | `Syntax/V40/XPath40FocusFunctionTests.cs` |
| `ParamList` | supported | `fn($a as xs:integer) as xs:integer { $a }` | `Syntax/V40/XPath40FocusFunctionTests.cs` |
| `FunctionBody` | supported | `fn { 1 }` | `Syntax/V40/XPath40FocusFunctionTests.cs` |
| `EnclosedExpr` | supported | `if (1) { 2 }` | `Syntax/V40/XPath40BracedIfTests.cs` |
| `FieldNameAndType` | out of scope |  | used only by XQuery item type declarations |
| `Expr` | supported | `(1, 2)` | `Syntax/Parser/XPathParserTests.cs` |
| `ExprSingle` | supported | `1` | `Syntax/Parser/XPathParserTests.cs` |
| `ForExpr` | supported | `for $i in (1, 2) return $i` | `Syntax/Parser/XPathParserTests.cs` |
| `ForLetReturn` | gap | `for $i in 1 let $j := 2 return $i` | failing test described in #2846 |
| `LetExpr` | supported | `let $x := 1 return $x` | `Syntax/V30/XPath30ParserTests.cs` |
| `ForClause` | supported | `for $i in (1, 2) return $i` | `Syntax/Parser/XPathParserTests.cs` |
| `ForBinding` | gap | `for member $m in [1, 2] return $m` | failing test described in #2825 |
| `ForItemBinding` | gap | `for $i at $p in (1, 2) return $p` | failing test described in #2824 |
| `VarName` | supported | `$x` | `Syntax/Parser/XPathParserTests.cs` |
| `VarNameAndType` | gap | `let $x as xs:integer := 1 return $x` | failing test described in #2824 |
| `ForMemberBinding` | gap | `for member $m in [1, 2] return $m` | failing test described in #2825 |
| `ForEntryBinding` | gap | `for key $k value $v in map { 1: 2 } return $k` | failing test described in #2825 |
| `ForEntryKeyBinding` | gap | `for key $k in map { 1: 2 } return $k` | failing test described in #2825 |
| `ForEntryValueBinding` | gap | `for value $v in map { 1: 2 } return $v` | failing test described in #2825 |
| `PositionalVar` | gap | `for $i at $p in (1, 2) return $p` | failing test described in #2824 |
| `LetClause` | supported | `let $x := 1 return $x` | `Syntax/V30/XPath30ParserTests.cs` |
| `LetBinding` | gap | `let $(a, b) := (1, 2) return $a` | failing test described in #2826 |
| `LetValueBinding` | gap | `let $x as xs:integer := 1 return $x` | failing test described in #2824 |
| `LetSequenceBinding` | gap | `let $(a, b) := (1, 2) return $a` | failing test described in #2826 |
| `LetArrayBinding` | gap | `let $[a, b] := [1, 2] return $a` | failing test described in #2826 |
| `LetMapBinding` | gap | `let ${x, y} := map { 'x': 1, 'y': 2 } return $x` | failing test described in #2826 |
| `QuantifiedExpr` | supported | `some $x in (1, 2) satisfies $x gt 1` | `Syntax/Parser/XPathParserTests.cs` |
| `QuantifierBinding` | gap | `some $x as xs:integer in 1 satisfies $x` | failing test described in #2824 |
| `IfExpr` | supported | `if (1) { 2 }  /  if (1) then 2 else 3` | `Syntax/V40/XPath40BracedIfTests.cs` |
| `UnbracedActions` | supported | `if (1) then 2 else 3` | `Syntax/Parser/XPathParserTests.cs` |
| `BracedAction` | supported | `if (1) { 2 }` | `Syntax/V40/XPath40BracedIfTests.cs` |
| `NameTestUnion` | gap | `self::element(a\|b)` | failing test described in #2833 |
| `OrExpr` | supported | `1 or 2` | `Syntax/Parser/XPathParserTests.cs` |
| `AndExpr` | supported | `1 and 2` | `Syntax/Parser/XPathParserTests.cs` |
| `ComparisonExpr` | supported | `1 = 1` | `Syntax/Parser/XPathParserTests.cs` |
| `OtherwiseExpr` | supported | `() otherwise 1` | `Syntax/V40/XPath40OtherwiseTests.cs` |
| `StringConcatExpr` | supported | `'a' \|\| 'b'` | `Syntax/V30/XPath30ParserTests.cs` |
| `RangeExpr` | supported | `1 to 3` | `Syntax/Parser/XPathParserTests.cs` |
| `AdditiveExpr` | supported | `1 + 2` | `Syntax/Parser/XPathParserTests.cs` |
| `MultiplicativeExpr` | supported | `2 × 3  /  6 ÷ 3` | `Syntax/V40/XPath40SynonymOperatorsTests.cs` |
| `UnionExpr` | supported | `(1) \| (2)` | `Syntax/Parser/XPathParserTests.cs` |
| `IntersectExceptExpr` | supported | `(1) intersect (2)` | `Syntax/Parser/XPathParserTests.cs` |
| `ButWithExpr` | gap | `map { 'a': 1 } but with ('a': 2)` | failing test described in #2827 |
| `InstanceofExpr` | supported | `1 instance of xs:integer` | `Syntax/Parser/XPathParserTests.cs` |
| `TreatExpr` | supported | `1 treat as xs:integer` | `Syntax/Parser/XPathParserTests.cs` |
| `CoerceExpr` | gap | `1 coerce as xs:string` | failing test described in #2828 |
| `CastableExpr` | supported | `1 castable as xs:integer` | `Syntax/Parser/XPathParserTests.cs` |
| `CastExpr` | supported | `1 cast as xs:integer?` | `Syntax/Parser/XPathParserTests.cs` |
| `PipelineExpr` | supported | `1 -> string()` | `Syntax/V40/XPath40PipelineTests.cs` |
| `ArrowExpr` | supported | `1 => string()` | `Syntax/V31/XPath31ParserTests.cs` |
| `UnaryExpr` | supported | `-1` | `Syntax/Parser/XPathParserTests.cs` |
| `ValueExpr` | supported | `1` | `Syntax/Parser/XPathParserTests.cs` |
| `SequenceArrowTarget` | supported | `1 => string()` | `Syntax/V31/XPath31ParserTests.cs` |
| `MappingArrowTarget` | supported | `(1, 2) =!> string()` | `Syntax/V40/XPath40MappingArrowTests.cs` |
| `ArrowTarget` | supported | `1 => string()` | `Syntax/V40/XPath40MappingArrowTests.cs` |
| `RestrictedDynamicCall` | supported | `let $f := fn($a) { $a } return 1 => $f()` | `Syntax/V40/XPath40MappingArrowTests.cs` |
| `GeneralComp` | supported | `1 != 2` | `Syntax/Parser/XPathParserTests.cs` |
| `ValueComp` | supported | `1 eq 1` | `Syntax/Parser/XPathParserTests.cs` |
| `NodeComp` | gap | `$d is-not $d` | failing test described in #2830 |
| `NodePrecedes` | supported | `$d precedes $d` | `Syntax/V40/XPath40SynonymOperatorsTests.cs` |
| `NodeFollows` | supported | `$d follows $d` | `Syntax/V40/XPath40SynonymOperatorsTests.cs` |
| `SimpleMapExpr` | supported | `(1, 2) ! (. + 1)` | `Syntax/V30/XPath30ParserTests.cs` |
| `PathExpr` | supported | `$d/a` | `Syntax/Parser/XPathParserTests.cs` |
| `AbsolutePathExpr` | supported | `/` | `Syntax/Parser/XPathParserTests.cs` |
| `RelativePathExpr` | supported | `$d//a` | `Syntax/Parser/XPathParserTests.cs` |
| `StepExpr` | supported | `$d/a` | `Syntax/Parser/XPathParserTests.cs` |
| `AxisStep` | supported | `$d/a[1]` | `Syntax/Parser/XPathParserTests.cs` |
| `FullStep` | supported | `$d/ancestor::node()` | `Syntax/Parser/XPathParserTests.cs` |
| `Axis` | gap | `$d/following-or-self::node()` | failing test described in #2831 |
| `AbbreviatedStep` | supported | `$d/@*` | `Syntax/Parser/XPathParserTests.cs` |
| `NodeTest` | supported | `$d/a` | `Syntax/Parser/XPathParserTests.cs` |
| `UnionNodeTest` | supported | `$d/child::(a\|b)` | `Syntax/V40/XPath40UnionAndDynamicNodeTestTests.cs` |
| `SimpleNodeTest` | supported | `$d/a` | `Syntax/Parser/XPathParserTests.cs` |
| `DynamicNodeTest` | supported | `$d/child::{'a'}` | `Syntax/V40/XPath40UnionAndDynamicNodeTestTests.cs` |
| `TypeTest` | supported | `$d/node()` | `Syntax/Parser/XPathParserTests.cs` |
| `Selector` | supported | `$d/a` | `Syntax/Parser/XPathParserTests.cs` |
| `NameTest` | supported | `$d/a` | `Syntax/Parser/XPathParserTests.cs` |
| `Wildcard` | gap | `$d/Q{u}*` | failing test described in #2835 |
| `FilterExpr` | supported | `(1, 2)[. gt 1]` | `Syntax/Parser/XPathParserTests.cs` |
| `PostfixExpr` | supported | `(1, 2)[1]` | `Syntax/V30/XPath30ParserTests.cs` |
| `DynamicFunctionCall` | supported | `let $f := fn($a) { $a } return $f(1)` | `Syntax/V30/XPath30ParserTests.cs` |
| `MethodCall` | gap | `$m =?> f()` | failing test described in #2829 |
| `MethodArgumentList` | gap | `$m =?> f()` | failing test described in #2829 |
| `ArgumentList` | supported | `max((1, 2))` | `Syntax/V40/XPath40KeywordArgumentTests.cs` |
| `PositionalArgumentList` | supported | `$f(1)` | `Syntax/V30/XPath30ParserTests.cs` |
| `PositionalArguments` | supported | `max((1, 2))` | `Syntax/Parser/XPathParserTests.cs` |
| `KeywordArguments` | supported | `$f(a := 1)  (all built-ins: see #2845)` | `Syntax/V40/XPath40KeywordArgumentTests.cs` |
| `KeywordArgument` | supported | `$f(a := 1)` | `Syntax/V40/XPath40KeywordArgumentTests.cs` |
| `Predicate` | supported | `(1, 2)[1]` | `Syntax/Parser/XPathParserTests.cs` |
| `LookupExpr` | supported | `map { 'a': 1 }?a` | `Syntax/V31/XPath31ParserTests.cs` |
| `Lookup` | supported | `map { 'a': 1 }?a` | `Syntax/V31/XPath31ParserTests.cs` |
| `KeySpecifier` | supported | `map { 'a': 1 }?'a'` | `Syntax/V40/XPath40KeySpecifierTests.cs` |
| `LookupWildcard` | supported | `map { 'a': 1 }?*` | `Syntax/V31/XPath31ParserTests.cs` |
| `PrimaryExpr` | supported | `1` | `Syntax/Parser/XPathParserTests.cs` |
| `Literal` | supported | `1.5` | `Syntax/Parser/XPathParserTests.cs` |
| `NumericLiteral` | gap | `0xFF` | failing test described in #2837 |
| `QNameLiteral` | supported | `#xs:integer` | `Syntax/V40/XPath40QNameLiteralTests.cs` |
| `MarkedNCName` | supported | `#a` | `Syntax/V40/XPath40QNameLiteralTests.cs` |
| `VarRef` | supported | `$x` | `Syntax/Parser/XPathParserTests.cs` |
| `ParenthesizedExpr` | supported | `(1)` | `Syntax/Parser/XPathParserTests.cs` |
| `ContextValueRef` | supported | `.` | `Syntax/Parser/XPathParserTests.cs` |
| `FunctionCall` | supported | `max((1, 2))` | `Syntax/Parser/XPathParserTests.cs` |
| `Argument` | supported | `max((1, 2))` | `Syntax/Parser/XPathParserTests.cs` |
| `ArgumentPlaceholder` | supported | `substring(?, 2)` | `Syntax/V30/XPath30ParserTests.cs` |
| `NodeConstructor` | supported | `element a { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `ComputedConstructor` | supported | `element a { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompDocConstructor` | supported | `document { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompElemConstructor` | supported | `element a { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompNodeName` | supported | `element #a { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompNodeNCName` | supported | `namespace #a { 'u' }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `EnclosedContentExpr` | supported | `element a { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompAttrConstructor` | supported | `attribute a { 1 }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompNamespaceConstructor` | supported | `namespace a { 'u' }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompTextConstructor` | supported | `text { 'a' }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompCommentConstructor` | supported | `comment { 'a' }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `CompPIConstructor` | supported | `processing-instruction a { 'b' }` | `Syntax/V40/XPath40ComputedConstructorTests.cs` |
| `FunctionItemExpr` | supported | `fn:abs#1` | `Syntax/V30/XPath30ParserTests.cs` |
| `NamedFunctionRef` | supported | `fn:abs#1` | `Syntax/V30/XPath30ParserTests.cs` |
| `InlineFunctionExpr` | supported | `fn($a) { $a }  /  fn { 1 }` | `Syntax/V40/XPath40FnKeywordTests.cs` |
| `MapConstructor` | supported | `{ 'a': 1 }` | `Syntax/V40/XPath40BareMapConstructorTests.cs` |
| `MapConstructorEntry` | supported | `{ $a }` | `Syntax/V40/XPath40BareMapConstructorTests.cs` |
| `ArrayConstructor` | supported | `[1, 2]` | `Syntax/V31/XPath31ParserTests.cs` |
| `SquareArrayConstructor` | supported | `[1, 2]` | `Syntax/V31/XPath31ParserTests.cs` |
| `CurlyArrayConstructor` | supported | `array { 1, 2 }` | `Syntax/V31/XPath31ParserTests.cs` |
| `StringTemplate` | gap | ``a{1}b`` | failing test described in #2839 |
| `StringTemplateFixedPart` | gap | ``a{{b}}``c`` | failing test described in #2839 |
| `StringTemplateVariablePart` | gap | ``a{1}b`` | failing test described in #2839 |
| `UnaryLookup` | supported | `map { 'a': 1 } ! ?a` | `Syntax/V31/XPath31ParserTests.cs` |
| `TypeDeclaration` | supported | `fn($a as xs:integer) as xs:integer { $a }` | `Syntax/V40/XPath40FocusFunctionTests.cs` |
| `SequenceType` | supported | `1 instance of empty-sequence()` | `Types/SequenceTypeMatcherTests.cs` |
| `OccurrenceIndicator` | supported | `1 instance of xs:integer+` | `Types/OccurrenceTests.cs` |
| `ItemType` | supported | `1 instance of item()` | `Types/SequenceTypeMatcherTests.cs` |
| `RegularItemType` | supported | `1 instance of item()` | `Types/SequenceTypeMatcherTests.cs` |
| `AnyItemType` | supported | `1 instance of item()` | `Types/SequenceTypeMatcherTests.cs` |
| `GNodeType` | supported | `$d instance of node()` | `Types/SequenceTypeMatcherTests.cs` |
| `JNodeType` | gap | `1 instance of jnode()` | failing test described in #2834 |
| `JRootSelector` | gap | `1 instance of jnode(())` | failing test described in #2834 |
| `XNodeType` | supported | `$d instance of element(a)` | `Types/SequenceTypeMatcherTests.cs` |
| `AnyXNodeType` | supported | `$x instance of xnode()` | `Syntax/V40/XPath40XNodeTests.cs` |
| `DocumentNodeType` | supported | `1 instance of document-node(element(a))` | `Types/SequenceTypeMatcherTests.cs` |
| `TextNodeType` | supported | `1 instance of text()` | `Types/SequenceTypeMatcherTests.cs` |
| `CommentNodeType` | supported | `1 instance of comment()` | `Types/SequenceTypeMatcherTests.cs` |
| `NamespaceNodeType` | supported | `1 instance of namespace-node()` | `Types/SequenceTypeMatcherTests.cs` |
| `ProcessingInstructionNodeType` | supported | `1 instance of processing-instruction('a')` | `Types/SequenceTypeMatcherTests.cs` |
| `AttributeNodeType` | supported | `1 instance of attribute(a)  (name union: see #2833)` | `Types/SequenceTypeMatcherTests.cs` |
| `SchemaAttributeNodeType` | supported | `1 instance of schema-attribute(a)` | `Types/SequenceTypeMatcherTests.cs` |
| `ElementNodeType` | supported | `1 instance of element(a, xs:string?)  (name union: see #2833)` | `Types/SequenceTypeMatcherTests.cs` |
| `SchemaElementNodeType` | supported | `1 instance of schema-element(a)` | `Types/SequenceTypeMatcherTests.cs` |
| `AttributeName` | supported | `1 instance of schema-attribute(a)` | `Types/SequenceTypeMatcherTests.cs` |
| `ElementName` | supported | `1 instance of schema-element(a)` | `Types/SequenceTypeMatcherTests.cs` |
| `CastTarget` | gap | `[] cast as array(*)` | failing test described in #2842 |
| `TypeName` | supported | `1 instance of xs:integer` | `Types/BuiltInTypeTests.cs` |
| `FunctionType` | supported | `fn:abs#1 instance of fn(xs:numeric) as xs:numeric` | `Types/SequenceTypeMatcherTests.cs` |
| `AnyFunctionType` | supported | `fn:abs#1 instance of fn(*)` | `Types/SequenceTypeMatcherTests.cs` |
| `TypedFunctionType` | supported | `fn:abs#1 instance of fn(xs:numeric) as xs:numeric` | `Types/SequenceTypeMatcherTests.cs` |
| `TypedFunctionParam` | gap | `fn:abs#1 instance of fn($n as xs:numeric) as xs:numeric` | failing test described in #2843 |
| `MapType` | supported | `map { } instance of map(xs:string, item())` | `Types/ArrayMapTypeSubtypeTests.cs` |
| `AnyMapType` | supported | `map { } instance of map(*)` | `Types/ArrayMapTypeSubtypeTests.cs` |
| `TypedMapType` | supported | `map { } instance of map(xs:string, item())` | `Types/ArrayMapTypeSubtypeTests.cs` |
| `RecordType` | supported | `map { } instance of record(a as xs:integer)` | `Syntax/V40/XPath40RecordTypeParserTests.cs` |
| `AnyRecordType` | supported | `map { } instance of record(*)` | `Syntax/V40/XPath40RecordTypeParserTests.cs` |
| `TypedRecordType` | supported | `map { 'a': 1 } instance of record(a as xs:integer)` | `Syntax/V40/XPath40RecordTypeParserTests.cs` |
| `FieldDecl` | supported | `map { 'a': 1 } instance of record(a as xs:integer)` | `Syntax/V40/XPath40RecordTypeParserTests.cs` |
| `FieldName` | supported | `map { } instance of record('a b')` | `Syntax/V40/XPath40RecordTypeParserTests.cs` |
| `EnumerationType` | gap | `'a' instance of enum('a')` | #2772 (already filed) |
| `ArrayType` | supported | `[] instance of array(*)` | `Types/ArrayMapTypeSubtypeTests.cs` |
| `AnyArrayType` | supported | `[] instance of array(*)` | `Types/ArrayMapTypeSubtypeTests.cs` |
| `TypedArrayType` | supported | `[] instance of array(xs:integer)` | `Types/ArrayMapTypeSubtypeTests.cs` |
| `ChoiceItemType` | gap | `1 instance of (xs:integer \| xs:string)` | #2772 (already filed) |
| `URILiteral` | gap | `declare namespace a = 'u'; 1` | failing test described in #2844 |
| `EQName` | supported | `Q{u}a` | `Syntax/V30/XPath30ParserTests.cs` |
| `NCName` | supported | `a` | `Syntax/Parser/XPathParserTests.cs` |

## Gap issues

Each gap is a sub-issue of #50 with the same template as the slices (context, test first, owned paths, acceptance, public API impact, blocked by).

| Issue | Gap |
| --- | --- |
| [#2824](https://github.com/dailydevops/schemas/issues/2824) | feat(xpath): add positional and typed variable bindings in for, let, and quantified expressions under V40 |
| [#2825](https://github.com/dailydevops/schemas/issues/2825) | feat(xpath): add the for member, for key, and for value bindings under V40 |
| [#2826](https://github.com/dailydevops/schemas/issues/2826) | feat(xpath): add the let sequence, array, and map destructuring bindings under V40 |
| [#2827](https://github.com/dailydevops/schemas/issues/2827) | feat(xpath): add the but with expression under V40 |
| [#2828](https://github.com/dailydevops/schemas/issues/2828) | feat(xpath): add the coerce as expression under V40 |
| [#2829](https://github.com/dailydevops/schemas/issues/2829) | feat(xpath): add the =?> method call under V40 |
| [#2830](https://github.com/dailydevops/schemas/issues/2830) | feat(xpath): add the is-not, precedes-or-is, and follows-or-is node comparisons under V40 |
| [#2831](https://github.com/dailydevops/schemas/issues/2831) | feat(xpath): add the following-or-self, following-sibling-or-self, preceding-or-self, preceding-sibling-or-self, and item axes under V40 |
| [#2832](https://github.com/dailydevops/schemas/issues/2832) | feat(xpath): add union and dynamic node tests under V40 |
| [#2833](https://github.com/dailydevops/schemas/issues/2833) | feat(xpath): accept name test unions in element, attribute, and document-node kind tests under V40 |
| [#2834](https://github.com/dailydevops/schemas/issues/2834) | feat(xpath): add the xnode() and jnode() item types under V40 |
| [#2835](https://github.com/dailydevops/schemas/issues/2835) | fix(xpath): parse the URIQualifiedStar wildcard Q{uri}* in node tests |
| [#2836](https://github.com/dailydevops/schemas/issues/2836) | feat(xpath): add literal, context value, and variable key specifiers to the lookup operator under V40 |
| [#2837](https://github.com/dailydevops/schemas/issues/2837) | feat(xpath): add hexadecimal, binary, and underscore-separated numeric literals under V40 |
| [#2838](https://github.com/dailydevops/schemas/issues/2838) | feat(xpath): add QName literals and marked names under V40 |
| [#2839](https://github.com/dailydevops/schemas/issues/2839) | feat(xpath): add string templates under V40 |
| [#2840](https://github.com/dailydevops/schemas/issues/2840) | feat(xpath): add the computed node constructors under V40 |
| [#2841](https://github.com/dailydevops/schemas/issues/2841) | feat(xpath): add the bare map constructor and the shorthand entry under V40 |
| [#2842](https://github.com/dailydevops/schemas/issues/2842) | feat(xpath): accept choice, enumeration, record, map, and array types as cast and castable targets under V40 |
| [#2843](https://github.com/dailydevops/schemas/issues/2843) | feat(xpath): accept parameter names in typed function types under V40 |
| [#2844](https://github.com/dailydevops/schemas/issues/2844) | feat(xpath): accept namespace declarations before the expression under V40 |
| [#2845](https://github.com/dailydevops/schemas/issues/2845) | feat(xpath): bind keyword arguments by name for every built-in function under V40 |
| [#2846](https://github.com/dailydevops/schemas/issues/2846) | feat(xpath): allow for and let clauses to follow each other without return under V40 |
| [#2772](https://github.com/dailydevops/schemas/issues/2772) | feat(xpath): parse and match enumeration and choice item types under V40 (filed before the audit) |
| [#2619](https://github.com/dailydevops/schemas/issues/2619) | feat(xpath): sequence as context value for focus functions and the -> pipeline (filed before the audit; semantics, not grammar) |

The function library of Functions and Operators 4.0 is not part of the grammar. It is tracked by #2773 to #2776, and the conformance evidence by #2777.

## Out of scope: XQuery-only productions

These productions of the grammar file carry no `xpath40` language flag. They are not part of XPath 4.0, so `V40` rejects them by design. The XQuery package covers them.

| Productions | Reason |
| --- | --- |
| `FLWORExpr` and every clause (`WindowClause`, `CountClause`, `WhereClause`, `WhileClause`, `GroupByClause`, `OrderByClause`, `ReturnClause`, `TraceClause`, `AllowingEmpty`) | XQuery 4.0 only |
| `SwitchExpr`, `TypeswitchExpr`, `TryCatchExpr` and their clauses | XQuery 4.0 only |
| `OrderedExpr`, `UnorderedExpr`, `ValidateExpr`, `ExtensionExpr`, `Pragma` | XQuery 4.0 only |
| `DirectConstructor` and its parts, `StringConstructor` and its parts, `UnreservedName` | XQuery 4.0 only |
| `Annotation`, `FunctionAssertion`, `ParamWithDefault`, `ParamListWithDefaults` | XQuery 4.0 only |
| `Module`, `Prolog` and every declaration except `NamespaceDecl` and `DefaultElementNamespaceDecl`, `Import`, `VarDecl`, `FunctionDecl`, `ItemTypeDecl`, `OptionDecl`, `QueryBody` | XQuery 4.0 only |
| `Pattern` and the other XSLT 4.0 pattern productions | XSLT 4.0 only |
| Full-text, scripting, and update productions (`FTScoreVar`, `ApplyExpr`, `InsertExpr`, `CopyModifyExpr`, and so on) | Extensions that the draft marks as not maintained in this grammar |

## Reproducing the audit

Check out `qt4cg/qtspecs` at the pinned commit, read the file `specifications/grammar-40/xpath-grammar.xml`, and compile each probe of the table under `V40`. Re-run the audit when the baseline moves; update the commit, the dates, and the statuses in the same change.
