# Regular expression functions

`fn:matches`, `fn:replace`, and `fn:tokenize` of the Functions and Operators, section 7.6 (XPath 2.0 arities), on top of the function
registry (`Functions/Binding`) and the regex operations of the Xml package (`NetEvolve.Schemas.Xml.Regex.Operations`). One
registration file (`Registration.cs`) stages the group into the default catalog; one sealed class per function. Everything in this
folder is internal: the group adds no public API.

| Function         | Arity | Notes                                                                                                |
| ---------------- | ----- | ---------------------------------------------------------------------------------------------------- |
| `fn:matches`     | 2..3  | a pattern that matches the zero-length string is allowed                                             |
| `fn:replace`     | 3..4  | `$N`, `\$`, and `\\` in the replacement string; FORX0003 before FORX0004; FORX0004 also without match |
| `fn:tokenize`    | 2..3  | empty first, last, and adjacent tokens; the empty input is the empty sequence; no one-argument form  |

The flags are `s`, `m`, `i`, and `x`, each any number of times and in any order.

| Error      | Raised when                                                                                |
| ---------- | ------------------------------------------------------------------------------------------ |
| `FORX0001` | a flag letter is not `s`, `m`, `i`, or `x` (`q` under XPath 2.0); checked first  |
| `FORX0002` | the pattern is not a regular expression of the XPath dialect                               |
| `FORX0003` | `fn:replace` or `fn:tokenize` with a pattern that matches the zero-length string           |
| `FORX0004` | the replacement string has a lone `$` or a lone backslash                                  |
| `XP0007`   | engine code: the pattern exceeds a limit of the regex engine, or a search reached its step ceiling |

## XPath 4.0 rules

Under XPath 4.0 the three functions have their own registration (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407); the registrations of
XPath 2.0, 3.0, and 3.1 keep the rules above and their signatures. The pattern cache keys on the syntax, so a pattern string is never shared between
the two.

| Rule                  | XPath 4.0                                                                                                                                  |
| --------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| Zero-length matches   | allowed in `fn:replace` and `fn:tokenize` (no `FORX0003`); `fn:tokenize` ignores a zero-length match at the very start and end of the input |
| Empty sequence        | accepted for `$flags` of all three, for `$replacement`, and for `$pattern` of `fn:tokenize`, which then splits at whitespace and ignores the flags |
| Function replacement  | `fn:replace` takes a function item of arity 0, 1, or 2: it gets the match and a map from the group number to the group text, both `xs:untypedAtomic`; the string value of its result is the replacement |
| Word boundaries       | `\b` and `\B`, over the word characters `\w` of the dialect (so `_` is not a word character and symbols are)                                |
| Lookaround            | `(?=...)`, `(?!...)`, `(?<=...)`, `(?<!...)` and the spellings `(*positive_lookahead:...)`, `(*negative_lookahead:...)`, `(*positive_lookbehind:...)`, `(*negative_lookbehind:...)` |
| Comments (flag `c`)   | `#` opens a comment that ends after the next `#` or at the end of the pattern, outside character classes and unless escaped; `\#` is a literal hash sign; `c` is ignored with `q`; `FORX0001` before XPath 4.0 |
| Script property       | `\p{Script=Greek}` and `\P{Script=Grek}`, also in character classes: the long name, the short name, or another alias of Unicode 18.0.0, matched exactly (case counts); an unknown name is `FORX0002`; `Script_Extensions` is not supported |
| Named groups          | `(?<name>...)`, with a name of an ASCII letter followed by ASCII letters and digits, is a capturing group with its number; a name that is invalid or used twice is `FORX0002`. `\k<name>` is the back-reference to that group, which must exist and be closed before it. `$<name>` in the replacement string is that group (empty when it took no part); a name that the pattern does not have, or a `$<` without `>`, is `FORX0004`, also when nothing matches. In the group maps of `fn:replace` and `fn:matching-segments` a named group is keyed by its name only, otherwise by its number; the `name` field of the record and the `name` attribute of `fn:group` and `fn:lookahead-group` of `fn:analyze-string` carry it |
| Quantified assertions | `^`, `$`, `\b`, `\B`, and the lookaround assertions cannot be followed by a quantifier (`FORX0002`)                                        |

A lookbehind is limited, as the draft says, to alternatives of single-character constructs, so every alternative has a fixed length; anything else
in it, such as a group, a quantifier, or an anchor, is `FORX0002`. A pattern with a lookaround assertion runs on the backtracking machine of the Xml package
under its step ceiling (`XP0007` when it is reached); one budget covers the assertions nested in a search. A word boundary is a zero-width test of the linear
simulation, like an anchor, and has the larger ceiling of that simulation. A lookahead is matched once and keeps the
captures of the first way that works; the captures of a negative assertion are undone. `fn:matches`, `fn:regex`, `fn:matching-segments`, and `fn:analyze-string` share the
syntax under XPath 4.0. `fn:analyze-string` has its own registration there (#3417): it accepts the empty sequence for `$flags`, keeps `FORX0003` for a pattern
that matches the zero-length string (raised when a zero-length match is found, so also for `\b` and a lookahead), and omits a group that captured text outside the
match, as a lookahead can, because the `match` element cannot hold it.

Not part of this slice, and still in the QT4 baselines: the hyphen rules inside character classes of XSD 1.1, and `\p{Script_Extensions=...}`.

## The match-segment iterator

`MatchSegmentEnumerator` divides an input span at the matches of a pattern into alternating segments in input order: the part before
the first match, each match, the part between two matches, and the part after the last. A match segment carries the bounds of its
capture groups (`TryGetGroup`, `GetGroupText`); a non-matching segment is never empty. It is a `ref struct` over a
`ReadOnlySpan<char>` on top of `RegexMatchEnumerator`, rents one small array per iteration, and allocates nothing per segment.

All three functions read it. `fn:tokenize` reads the tokens from the bounds of the matches, because the empty parts are not segments.
`fn:analyze-string` (XP-64) and `xsl:analyze-string` (SCH-69) reuse it, where the segments are the elements `match` and `non-match`
and the groups are the `group` elements.

## Compiled patterns

`PatternCache` compiles a pattern with its flags once per pattern string instance. The literal pattern of a compiled expression is one
string that every evaluation passes, so it is compiled once per compiled expression; the entry is held weakly by the string, so it
lives as long as the expression and the cache needs no eviction. A pattern that an evaluation computes is a new string and is
compiled again. Each set of flags has its own entry, so `i` and `ii` share one.

## Limitations

- The flag `q` is accepted under XPath 3.0 and 3.1 and is an invalid flag (FORX0001) under XPath 2.0; it makes the pattern and, in `fn:replace`, the replacement literal; `xsl:analyze-string` still rejects it (#404).
- The name escapes `\i` and `\c` use the name characters of XML 1.0 Second Edition, the edition of XSD 1.0 that Functions and
  Operators 1.0 cites. XPath 3.x, which cites the Fifth Edition, is not enabled yet.
- The cache cannot tell a literal from a computed string, because a function call has no per-call-site state; a computed pattern
  that is the same string instance, such as a variable, is cached too.
- A step ceiling of the regex engine ends a function with the engine code `XP0007`, although the specification defines an answer;
  so does a pattern whose program exceeds the limits of the engine (counted repeats, capture state).
- A capture group inside a loop keeps the text of the last iteration in which it took part (limitation of the Xml package).
- `fn:replace` builds its result under the string length limit of the evaluation context (XP0006); `fn:tokenize` is bounded by the
  sequence size limit (XP0004).
- `fn:matches` runs the search that records capture groups, which is slower than a search for the extent alone.
- One-argument `fn:tokenize` is XP-71 (#334); `xsl:analyze-string` is SCH-69.
- `fn:analyze-string` is implemented (XP-64, #332; XPath 3.0 gated).

## fn:regex (XPath 4.0)

`fn:regex($pattern, $flags := "")` is registered under XPath 4.0 only (`RegexRecordFunction`). It compiles the pattern once through the shared cache
and returns the `fn:compiled-regex-record` of the pinned draft (qt4cg/qtspecs commit f0c99407): an ordinary map with the fields `pattern`, `flags`,
`matches`, `tokenize`, `replace`, `analyze-string`, and `matching-segments`. The last five are function items over the compiled pattern. There is no regex item kind and no public API.

- FORX0002 (pattern) and FORX0001 (flags) are raised by the call of `fn:regex`.
- `replace` is the XPath 4.0 `fn:replace` over the compiled pattern: the replacement is a string, a node, the empty sequence, or a function item.

## fn:matching-segments (XPath 4.0)

`fn:matching-segments($value, $pattern, $flags := "")` is registered under XPath 4.0 only (`MatchingSegmentsFunction`) and reads the
`MatchSegmentEnumerator`. It returns one `fn:matching-segment-record` for each match, in input order; the parts between the matches are not
returned. The empty string and the empty sequence have no matches. A pattern that matches the zero-length string is allowed (no FORX0003): the
empty pattern gives a record at every position, including the end of the input.

| Field       | Content                                                                                                         |
| ----------- | --------------------------------------------------------------------------------------------------------------- |
| `substring` | the text of the match                                                                                           |
| `position`  | the 1-based position of the match in code points, not UTF-16 code units                                          |
| `groups`    | a map from the group number to a `fn:captured-group-record` (`value`, `position`, `nr`, `name`); a group that took no part is absent, a group with an empty capture is present |

- The record is an ordinary map without a record label, like the other record results of this package.
- Named capture groups `(?<name>...)` are not part of the regular expression dialect of the Xml package, so such a pattern is FORX0002 here and `name`
  is always the empty sequence. The flag `c` is invalid (FORX0001). A group inside a lookahead takes part like any other group.
- The field `matching-segments` of `fn:regex` calls this function over the compiled pattern.
