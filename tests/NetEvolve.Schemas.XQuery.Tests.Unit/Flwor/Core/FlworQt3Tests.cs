namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Core;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// Cases of the W3C QT3 sets of the FLWOR clauses (<c>prod-ForClause</c>, <c>prod-LetClause</c>, <c>prod-WhereClause</c>, and
/// <c>prod-PositionalVar</c>) of the pinned catalog, run through the XQuery entry. The selection takes every case that an XQuery 1.0 processor
/// without schema, static typing, constructors, or a prolog runs on a main module body alone: no environment source, no <c>declare</c> or
/// <c>import</c>, no <c>order by</c>, no XQuery 3.0 syntax, and no node or function that the XPath 2.0 engine does not have. A case that expects a value
/// is left out when it needs a typed atomic value of the date, duration, binary, or string-derived families, or the names of the XQuery 3.0 and
/// XPath 3.0 variants, whose expected result differs; a case that expects an error code is kept. The expected result is the string value
/// (<c>=</c>) or the error code (<c>!</c>) of the catalog. The set <c>prod-FLWORExpr</c> of the pinned catalog holds 21 cases, all of which start
/// with <c>import schema</c>, so it has none here (design #2292, decision D5). The full run with baselines is work package #2791.
/// </summary>
public class FlworQt3Tests
{
    [Test]
    // prod-ForClause
    [Arguments(
        "prod-ForClause",
        "ForExpr001",
        "for $a in (\"test\", \"test1\", \"test2\") return $a",
        "=test test1 test2"
    )]
    [Arguments("prod-ForClause", "ForExpr009", "for $a in $a/* return $a", "!XPST0008")]
    [Arguments("prod-ForClause", "ForExpr029", "for $var in (1,2) for $var in (2,2) return $var * $var", "=4 4 4 4")]
    [Arguments("prod-ForClause", "ForExpr030", "for $var in (1,2), $var in (2,2) return $var * $var", "=4 4 4 4")]
    [Arguments("prod-ForClause", "ForExpr031", "for $var at $var in (1, 2) return $var * $var", "!XQST0089")]
    [Arguments("prod-ForClause", "K-ForExprWithout-1", "for $foo in 1, $bar in 2, $moo in 3, return 4", "!XPST0003")]
    [Arguments("prod-ForClause", "K-ForExprWithout-2", "for in 1 return 4", "!XPST0003")]
    [Arguments("prod-ForClause", "K-ForExprWithout-3", "for return 4", "!XPST0003")]
    [Arguments("prod-ForClause", "K-ForExprWithout-4", "for $a in 1 satisfies 4", "!XPST0003")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-5",
        "deep-equal(1 to 5, (for $i in (1,2,3,4,5) return $i))",
        "=true"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-6", "3 eq (for $foo in 1 return 3)", "=true")]
    [Arguments("prod-ForClause", "K-ForExprWithout-7", "1 eq (for $foo in 1 return $foo)", "=true")]
    [Arguments("prod-ForClause", "K-ForExprWithout-8", "2 eq (for $foo in 1 return $foo + 1)", "=true")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-9",
        "3 eq (for $foo in 1 return for $foo in 3 return $foo)",
        "=true"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-10",
        "deep-equal((for $var in (1, 2, 3) return $var), (1, 2, 3))",
        "=true"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-11",
        "deep-equal((2, 2), (for $foo in (1, 1) return 1 + $foo))",
        "=true"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-12", "4 eq (for $foo in 1, $bar in 2, $moo in 3 return 4)", "=true")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-13",
        "3 eq (for $foo in 1 return for $bar in 2 return $bar + $foo)",
        "=true"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-14",
        "3 eq (for $foo in 1 return for $bar in 2 return $bar + $foo)",
        "=true"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-15", "3 eq (for $foo in 1, $foo in 3 return $foo)", "=true")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-16",
        "8 eq (for $foo in 1, $foo in 3, $moo in 5 return $moo + $foo)",
        "=true"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-17", "6 eq (for $foo in 1, $foo in 3 return $foo + $foo)", "=true")]
    [Arguments("prod-ForClause", "K-ForExprWithout-19", "empty(for $var in () return 1)", "=true")]
    [Arguments("prod-ForClause", "K-ForExprWithout-21", "empty((for $var in () return 1) eq 1)", "=true")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-24",
        "(for $fn:name in (1, 1) return $fn:name) instance of xs:integer+",
        "=true"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-25",
        "(for $xs:name in (1, 1) return $xs:name) instance of xs:integer+",
        "=true"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-26", "$NOTEXIST", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-27", "$PREFIXNOTEXIST:NOTEXIST", "!XPST0081")]
    [Arguments("prod-ForClause", "K-ForExprWithout-28", "$xs:NOTEXIST", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-29", "1 + $NOTEXIST", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-30", "1 + $prefix:NOTEXIST", "!XPST0081")]
    [Arguments("prod-ForClause", "K-ForExprWithout-31", "1 + $xs:NOTEXIST", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-32", "$NOTEXIST + 1", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-33", "$PREFIXNOTEXIST:NOTEXIST + 1", "!XPST0081")]
    [Arguments("prod-ForClause", "K-ForExprWithout-34", "$xs:NOTEXIST + 1", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-35", "for $foo in 1 return $NOTEXIST", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-36", "for $foo in (1, 2, $foo) return 1", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-37", "for $foo in (1, $foo, 3) return 1", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-38", "for $foo in ($foo, 2, 3) return 1", "!XPST0008")]
    [Arguments("prod-ForClause", "K-ForExprWithout-39", "for $foo in $foo return 1", "!XPST0008")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-40",
        "for $foo in 1 return $bar + (for $bar in 2 return $bar)",
        "!XPST0008"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-41",
        "for $a in (1, 2, 3), $b in (1, 2, 3, $b) return $a, $b",
        "!XPST0008"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-42",
        "for $a in (1, 2), $b in (1, 2), $c in (1, 2) return 1, $a",
        "!XPST0008"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-43", "for $a in (1, 2) return 1, $a", "!XPST0008")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-44",
        "for $a in (1, 2), $b in (1, 2), $c in (1, 2) return 1, $b",
        "!XPST0008"
    )]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-45",
        "for $a in (1, 2), $b in (1, 2), $c in (1, 2) return 1, $c",
        "!XPST0008"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-46", "for $foo in \"foo\" return 1 + $foo", "!XPTY0004")]
    [Arguments(
        "prod-ForClause",
        "K-ForExprWithout-47",
        "for $foo in (\"a string\", \"another one\") return 1 + subsequence($foo, 1, 1)",
        "!XPTY0004"
    )]
    [Arguments("prod-ForClause", "K-ForExprWithout-48", "1 eq (for $a in 1 return $a)", "=true")]
    [Arguments("prod-ForClause", "K-ForExprWithout-50", "1 eq (for $a in 1 return $a)", "=true")]
    [Arguments("prod-ForClause", "K-ForExprWithout-51", "1 eq (for $xs:a in 1 return $xs:a)", "=true")]
    [Arguments("prod-ForClause", "K2-ForExprWithout-1", "FOR $i IN (1, 2, 3)", "!XPST0003")]
    [Arguments("prod-ForClause", "K2-ForExprWithout-7", "for $d in person return $d", "!XPDY0002")]
    [Arguments(
        "prod-ForClause",
        "K2-ForExprWithout-9",
        "for $a at $pos1 in (1, 2, 3) return for $b at $pos2 in (4, 5, 6) return for $c at $pos3 in (7, 8, 9) return ($a, $pos1, $b, $pos2, $c, $pos2)",
        "=1 1 4 1 7 1 1 1 4 1 8 1 1 1 4 1 9 1 1 1 5 2 7 2 1 1 5 2 8 2 1 1 5 2 9 2 1 1 6 3 7 3 1 1 6 3 8 3 1 1 6 3 9 3 2 2 4 1 7 1 2 2 4 1 8 1 2 2 4 1 9 1 2 2 5 2 7 2 2 2 5 2 8 2 2 2 5 2 9 2 2 2 6 3 7 3 2 2 6 3 8 3 2 2 6 3 9 3 3 3 4 1 7 1 3 3 4 1 8 1 3 3 4 1 9 1 3 3 5 2 7 2 3 3 5 2 8 2 3 3 5 2 9 2 3 3 6 3 7 3 3 3 6 3 8 3 3 3 6 3 9 3"
    )]
    [Arguments("prod-ForClause", "K2-ForExprWithout-40", "for $n in node return 1", "!XPDY0002")]
    [Arguments(
        "prod-ForClause",
        "K2-ForExprWith-1",
        "for $i as xs:string in xs:untypedAtomic(\"input\") return $i",
        "!XPTY0004"
    )]
    // prod-LetClause
    [Arguments(
        "prod-LetClause",
        "letexprwith-1",
        "let $salary as xs:decimal := \"cat\" return $salary * 2",
        "!XPTY0004"
    )]
    [Arguments("prod-LetClause", "letexprwith-2", "let $var as xs:decimal := 100 return $var", "=100")]
    [Arguments("prod-LetClause", "letexprwith-3", "let $var as xs:integer := 100 return $var", "=100")]
    [Arguments("prod-LetClause", "letexprwith-5", "let $var as xs:string := \"A String\" return $var", "=A String")]
    [Arguments("prod-LetClause", "letexprwith-6", "let $var as xs:boolean := fn:true() return $var", "=true")]
    [Arguments("prod-LetClause", "letexprwith-7", "let $var as xs:boolean := fn:false() return $var", "=false")]
    [Arguments("prod-LetClause", "letexprwith-12", "let $var as xs:integer := 100+200 return $var", "=300")]
    [Arguments("prod-LetClause", "letexprwith-14", "let $var as xs:boolean := fn:not(fn:true()) return $var", "=false")]
    [Arguments(
        "prod-LetClause",
        "letexprwith-15",
        "let $var as xs:boolean := fn:true() and fn:true() return $var",
        "=true"
    )]
    [Arguments(
        "prod-LetClause",
        "letexprwith-16",
        "let $var as xs:boolean := fn:true() and fn:true() return $var",
        "=true"
    )]
    [Arguments(
        "prod-LetClause",
        "letexprwith-17",
        "let $var as xs:integer := fn:string-length(\"A String\") return $var",
        "=8"
    )]
    [Arguments(
        "prod-LetClause",
        "letexprwith-18",
        "let $var as xs:string := xs:string((xs:integer(100))) return $var",
        "=100"
    )]
    [Arguments(
        "prod-LetClause",
        "letexprwith-19",
        "let $var as xs:string := xs:string((xs:decimal(100))) return $var",
        "=100"
    )]
    [Arguments(
        "prod-LetClause",
        "letexprwith-21",
        "let $var as xs:string := xs:string(fn:true()) return $var",
        "=true"
    )]
    [Arguments("prod-LetClause", "letexprwith-22", "let $var as xs:integer := 100 return $var + 1", "=101")]
    [Arguments(
        "prod-LetClause",
        "letexprwith-23",
        "let $var as xs:boolean := if (fn:true()) then fn:true() else fn:false() return $var",
        "=true"
    )]
    [Arguments("prod-LetClause", "LetExpr001", "let $x := \"92233720368547758\" return $x", "=92233720368547758")]
    [Arguments("prod-LetClause", "LetExpr002", "let $x := 92233720368547758 return $x", "=92233720368547758")]
    [Arguments("prod-LetClause", "LetExpr003", "let $x := 92233720368547758+1 return $x", "=92233720368547759")]
    [Arguments("prod-LetClause", "LetExpr008", "let $x:=1, $y:=$x+1 return $x", "=1")]
    [Arguments("prod-LetClause", "LetExpr010", "let $x:=(1,2,3), $y:=$x+1 return $y", "!XPTY0004")]
    [Arguments(
        "prod-LetClause",
        "LetExpr011",
        "let $x :=(1 to 100)[. mod 5 eq 0] return $x",
        "=5 10 15 20 25 30 35 40 45 50 55 60 65 70 75 80 85 90 95 100"
    )]
    [Arguments(
        "prod-LetClause",
        "LetExpr012",
        "let $x :=(1 to 100)[. mod 5 eq 0], $y := $x[. mod 10 eq 0] return $y",
        "=10 20 30 40 50 60 70 80 90 100"
    )]
    [Arguments(
        "prod-LetClause",
        "LetExpr013",
        "let $x:=\"hello\", $y:=concat($x,\" there\") return $y",
        "=hello there"
    )]
    [Arguments("prod-LetClause", "LetExpr014", "let $x := \"1\", $y := $x+1 return $y", "!XPTY0004")]
    [Arguments("prod-LetClause", "LetExpr020", "let $a := 1 let $b := $a let $c := $a+$b return ($c)", "=2")]
    [Arguments("prod-LetClause", "LetExpr021", "let $a := $b return ($a)", "!XPST0008")]
    [Arguments("prod-LetClause", "K-LetExprWithout-1", "let $i := 5, $j := 20 * $i return $i, $j", "!XPST0008")]
    [Arguments("prod-LetClause", "K-LetExprWithout-2", "let $i = 5 return 3", "!XPST0003")]
    [Arguments("prod-LetClause", "K-LetExprWithout-3", "let $i in 5 return 3", "!XPST0003")]
    [Arguments(
        "prod-LetClause",
        "K2-LetExprWithout-7",
        "let $i as xs:integer := xs:untypedAtomic(\"1\") return $i",
        "!XPTY0004"
    )]
    [Arguments("prod-LetClause", "K2-LetExprWithout-8", "return 1", "!XPST0003")]
    [Arguments("prod-LetClause", "K2-LetExprWithout-9", "let $i as xs:float := 1.1 return $i", "!XPTY0004")]
    [Arguments("prod-LetClause", "K2-LetExprWithout-10", "let $i as xs:double := 1.1 return $i", "!XPTY0004")]
    [Arguments("prod-LetClause", "K2-LetExprWithout-11", "let $i as xs:float := 1 return $i", "!XPTY0004")]
    [Arguments("prod-LetClause", "K2-LetExprWithout-12", "let $i as xs:double := 1 return $i", "!XPTY0004")]
    [Arguments("prod-LetClause", "K2-LetExprWithout-13", "let $i as xs:double := xs:float(3) return $i", "!XPTY0004")]
    [Arguments(
        "prod-LetClause",
        "K2-LetExprWithout-14",
        "let $i as xs:string := xs:untypedAtomic(\"a string\") return $i",
        "!XPTY0004"
    )]
    [Arguments(
        "prod-LetClause",
        "K2-LetExprWithout-15",
        "let $i as xs:string := xs:anyURI(\"http://www.example.com/\") return $i",
        "!XPTY0004"
    )]
    // prod-WhereClause
    [Arguments("prod-WhereClause", "WhereExpr028", "let $x := 1 to 10 where $x = 1 return $x", "=1 2 3 4 5 6 7 8 9 10")]
    [Arguments(
        "prod-WhereClause",
        "whereClause-1",
        "let $var := (fn:true()) where $var or fn:true() return $var or fn:true()",
        "=true"
    )]
    [Arguments(
        "prod-WhereClause",
        "whereClause-2",
        "let $var := (fn:false()) where fn:not($var or fn:false()) return $var or fn:false()",
        "=false"
    )]
    [Arguments(
        "prod-WhereClause",
        "whereClause-3",
        "let $var := (fn:true()) where $var and fn:true() return $var and fn:true()",
        "=true"
    )]
    [Arguments(
        "prod-WhereClause",
        "whereClause-4",
        "let $var := (fn:false()) where fn:not($var and fn:false()) return $var and fn:false()",
        "=false"
    )]
    [Arguments(
        "prod-WhereClause",
        "whereClause-6",
        "let $var := \"String\" where fn:string($var) = \"String\" return $var",
        "=String"
    )]
    [Arguments(
        "prod-WhereClause",
        "whereClause-7",
        "let $var := \"String\" where fn:string-length($var) = 6 return fn:string-length($var)",
        "=6"
    )]
    [Arguments(
        "prod-WhereClause",
        "whereClause-11",
        "let $var := 1 where every $x in (1, 1) satisfies fn:string($var) = \"1\" return fn:string($var )",
        "=1"
    )]
    [Arguments("prod-WhereClause", "K-WhereExpr-1", "(for $fo in (1, 2, 3) where $fo eq 3 return $fo)", "=3")]
    [Arguments(
        "prod-WhereClause",
        "K-WhereExpr-2",
        "string(exactly-one((for $fo in (1, 2, 3) where $fo eq 3 return $fo)))",
        "=3"
    )]
    [Arguments("prod-WhereClause", "K-WhereExpr-5", "empty(for $i in 1 where false() return $i)", "=true")]
    [Arguments("prod-WhereClause", "K-WhereExpr-6", "(for $i in 1 where true() return $i) eq 1", "=true")]
    [Arguments("prod-WhereClause", "K2-WhereExpr-1", "for $a in 1 where true() where true() return $a", "!XPST0003")]
    [Arguments("prod-WhereClause", "K2-WhereExpr-2", "for $a in 1 where true(), true() return $a", "!XPST0003")]
    [Arguments(
        "prod-WhereClause",
        "cbcl-hash-join-2",
        "for $x in (xs:integer(\"123\"), xs:integer(\"234\")) for $y in (xs:integer(\"123\"), xs:integer(\"456\")) where $x = $y return $x",
        "=123"
    )]
    [Arguments(
        "prod-WhereClause",
        "cbcl-hash-join-009",
        "for $x in (1,2,3,\"cheese\") for $y in (1,2,3,\"cheese\") where $x = $y return ($x, $y)",
        "!XPTY0004"
    )]
    [Arguments(
        "prod-WhereClause",
        "cbcl-hash-join-010",
        "for $x in (1,2,3, xs:untypedAtomic(\"1\")) for $y in (1,2,3,\"cheese\") where $x = $y return ($x, $y)",
        "!XPTY0004"
    )]
    [Arguments(
        "prod-WhereClause",
        "cbcl-group-by-key-002",
        "let $items := for $x in 1 to 100 return $x mod 10, $distinct-items := distinct-values($items) for $dist in $distinct-items, $item in $items where $item = $dist return $item",
        "=1 1 1 1 1 1 1 1 1 1 2 2 2 2 2 2 2 2 2 2 3 3 3 3 3 3 3 3 3 3 4 4 4 4 4 4 4 4 4 4 5 5 5 5 5 5 5 5 5 5 6 6 6 6 6 6 6 6 6 6 7 7 7 7 7 7 7 7 7 7 8 8 8 8 8 8 8 8 8 8 9 9 9 9 9 9 9 9 9 9 0 0 0 0 0 0 0 0 0 0"
    )]
    // prod-PositionalVar
    [Arguments("prod-PositionalVar", "K-ForExprPositionalVar-1", "for $a at $p in (1, 2) return 1, $p", "!XPST0008")]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-2",
        "for $a at $p1 in (1, 2), $b at $p2 in (1, 2), $c at $p3 in (1, 2) return 1, $p1",
        "!XPST0008"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-3",
        "for $a at $p1 in (1, 2), $b at $p2 in (1, 2), $c at $p3 in (1, 2) return 1, $p2",
        "!XPST0008"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-4",
        "for $a at $p1 in (1, 2), $b at $p2 in (1, 2), $c at $p3 in (1, 2) return 1, $p3",
        "!XPST0008"
    )]
    [Arguments("prod-PositionalVar", "K-ForExprPositionalVar-5", "for $a at p1 in 1 return 1", "!XPST0003")]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-6",
        "deep-equal((1, 2, 3), for $i at $p in (1, 2, 3) return $p)",
        "=true"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-7",
        "deep-equal((true(), true()), for $i at $p in (1, 2) return boolean($p))",
        "=true"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-8",
        "for $i at $p in (1, 2, 3) return $p + \"1\"",
        "!XPTY0004"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-9",
        "deep-equal((1, 2, 3), for $i at $p in string-to-codepoints(\"abc\") return $p)",
        "=true"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-10",
        "deep-equal((1, 2, 3), for $i at $p in distinct-values((1, 2, 3, 1, 2)) return $p)",
        "=true"
    )]
    [Arguments("prod-PositionalVar", "K-ForExprPositionalVar-11", "empty(for $i at $p in () return $p)", "=true")]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-15",
        "deep-equal((1, 2, 3, 4), for $i at $p in 1 to 4 return $p)",
        "=true"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-16",
        "deep-equal((1, 2, 3, 4), for $i at $p in -10 to -7 return $p)",
        "=true"
    )]
    [Arguments("prod-PositionalVar", "K-ForExprPositionalVar-29", "1 eq (for $i at $p in 0 return $p)", "=true")]
    [Arguments(
        "prod-PositionalVar",
        "K-ForExprPositionalVar-30",
        "deep-equal(for $i at $p in (1, 2, 3, 4) return ($i, $p), (1, 1, 2, 2, 3, 3, 4, 4))",
        "=true"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K2-ForExprPositionalVar-1",
        "for $i at $p in remove((1, 2, 3), 10) return $p",
        "=1 2 3"
    )]
    [Arguments(
        "prod-PositionalVar",
        "K2-ForExprPositionalVar-4",
        "for $i at $pos in (3 to 6) let $let := $pos + 1 return ($let, $let - 1)",
        "=2 1 3 2 4 3 5 4"
    )]
    public async Task Case_RunsAsTheCatalogExpects(string set, string name, string query, string expected)
    {
        var (value, code) = Run(query);
        var actual = code.Length > 0 ? "!" + code : "=" + value;

        await Assert.That(actual).IsEqualTo(expected);
        await Assert.That(set + "/" + name).IsNotEmpty();
    }

    // Cases whose result holds a decimal or a double: the shared fixture renders such an item by its type name, so the query runs inside
    // string-join(for $i in (Q) return string($i), " "), which gives the lexical form that the catalog compares.
    [Test]
    [Arguments("prod-ForClause", "ForExprType034", "for $test as xs:decimal in ( 1, 0.3 ) return $test", "1 0.3")]
    [Arguments(
        "prod-LetClause",
        "LetExpr015",
        "let $x := (0,0.1e-1,2.0,'a',\"cat\",'',true()) return $x",
        "0 0.01 2 a cat  true"
    )]
    [Arguments(
        "prod-WhereClause",
        "cbcl-group-by-key-003",
        "let $items := for $x in 1 to 100 return $x mod 10, $distinct-items := distinct-values($items) for $dist in $distinct-items return min( if ($dist = 0) then 0 else for $item in $items where $item = $dist return fn:round(1000 div $item))",
        "1000 500 333 250 200 167 143 125 111 0"
    )]
    [Arguments(
        "prod-WhereClause",
        "cbcl-group-by-key-004",
        "let $items := for $x in 1 to 100 return $x mod 10, $distinct-items := distinct-values($items) for $dist in $distinct-items return min( for $item in $items where $item = $dist return if ($dist = 0) then 0 else fn:round(1000 div $item))",
        "1000 500 333 250 200 167 143 125 111 0"
    )]
    public async Task Case_WithANumericResult_RunsAsTheCatalogExpects(
        string set,
        string name,
        string query,
        string expected
    )
    {
        var wrapped = "string-join(for $i in (" + query + ") return string($i), \" \")";

        await Assert.That(Run(wrapped)).IsEqualTo((expected, string.Empty));
        await Assert.That(set + "/" + name).IsNotEmpty();
    }
}
