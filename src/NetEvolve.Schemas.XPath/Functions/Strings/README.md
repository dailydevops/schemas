# String functions

The XPath 2.0 string functions of the Functions and Operators, section 7 (and the XPath 4.0 additions, below), on top of the function registry
(`Functions/Binding`). One registration file (`Registration.cs`) stages the group into the default catalog; one sealed
class per function.

| Function                                                                          | Arity | Notes                                                                         |
| --------------------------------------------------------------------------------- | ----- | ----------------------------------------------------------------------------- |
| `fn:concat`                                                                       | 2..n  | variadic; an empty sequence is the zero-length string                         |
| `fn:string-join`                                                                  | 2     | the one-argument form is XPath 3.0 (XP-71, #334)                              |
| `fn:substring`                                                                    | 2..3  | rounds as `fn:round` rounds; NaN and infinite arguments follow the text       |
| `fn:string-length`, `fn:normalize-space`                                          | 0..1  | without an argument they read the context item                                |
| `fn:translate`                                                                    | 3     | the first occurrence in the map string wins                                   |
| `fn:contains`, `fn:starts-with`, `fn:ends-with`, `fn:substring-before`, `fn:substring-after` | 2..3  | the third argument is the collation                         |
| `fn:upper-case`, `fn:lower-case`                                                  | 1     | full case mappings (a sharp s gives two letters); Final_Sigma                 |
| `fn:normalize-unicode`                                                            | 1..2  | NFC, NFD, NFKC, NFKD, FULLY-NORMALIZED                                       |
| `fn:codepoints-to-string`, `fn:string-to-codepoints`                              | 1     | FOCH0001 for a value that is not a character of XML                           |

## XPath 4.0 additions

Functions and Operators 4.0 adds the functions below to the same group (#2773, baseline `qt4cg/qtspecs` commit `f0c99407a0db5b0f23fe892f2c6a66602aaece49`
of 2026-12-15, see the XPath README). Each is visible under `V40` only: `V20` to `V31` raise XPST0017, and the functions above are unchanged.
The changed signatures of existing functions (for example `fn:string-length` over `xs:anyAtomicType?`) belong to #2776.

| Function                                                  | Arity | Notes                                                                                                         |
| --------------------------------------------------------- | ----- | ------------------------------------------------------------------------------------------------------------- |
| `fn:trim-space`                                           | 0..2  | strips the four XML white space characters; option `side` (`start`, `end`, `both`)                           |
| `fn:index-of-substring`                                   | 2     | code point positions, overlapping matches, `1 to length + 1` for a zero-length substring                      |
| `fn:substring-before-last`, `fn:substring-after-last`     | 2..3  | the last starting occurrence; the third argument is the collation, an empty one is the default collation      |
| `fn:char`                                                 | 1     | a code point, an HTML5 character reference name, or `\n`, `\r`, `\t`; FOCH0001 for anything not permitted     |
| `fn:characters`, `fn:graphemes`                           | 1     | one string per code point, or per extended grapheme cluster (UAX #29, Unicode 18.0.0 tables)                   |
| `fn:pad-string`                                           | 2..3  | options `padding` and `side`; counts and cuts in code points; a zero-length padding is FORG0001               |
| `fn:collation`, `fn:collation-available`                  | 1     | builds a UCA collation URI from a map; asks the lookup that raises FOCH0002                                   |
| `fn:hash`                                                 | 1..3  | `MD5` (default), `SHA-1`, `SHA-256`, `BLAKE3`, `CRC-32` as `xs:hexBinary`; FOHA0001 for any other algorithm  |

Limits of these functions:

- The options maps follow the option parameter conventions: option values are atomized (an attribute node or a one-member array works), an unknown
  string option name, a value of the wrong type, and a value that is not one of the permitted values of `side` are all XPTY0004 (the draft names
  no code for the last case), and a key of type `xs:QName` in a namespace is an option of an implementation and is ignored. `fn:hash` defines no option.
- `fn:hash` takes the algorithms of the draft: MD5, SHA-1, and SHA-256 from `System.Security.Cryptography` (the analyzer warnings for MD5 and SHA-1 are
  suppressed at the one place with the reason: the draft requires them), CRC-32 (IEEE 802.3, four octets big-endian), and a managed BLAKE3 (`Blake3.cs`,
  default mode, 32 octets), which `Blake3Tests` checks against the digests of the reference implementation for lengths from 0 to 102,400 octets.
- `fn:char("\b")` and `fn:char("\f")` are FOCH0001. The draft lists both escapes and also requires every character of the result to be permitted, which U+0008
  and U+000C are not in XML 1.0; the permitted-character rule wins. Only the names of the HTML5 table are known, in `Html5CharacterReferences.generated.cs`
  (the 2,125 names that end in a semicolon, transcribed from `html.entities.html5` of the Python standard library because `entities.json` of the
  WHATWG site was not reachable when the file was made; the table is checked for order and size, not regenerated).
- `fn:graphemes` reads `GraphemeBreakTables.generated.cs` (generated by `StringTablesGenerator` like the other tables, from `GraphemeBreakProperty.txt`,
  `emoji-data.txt`, and `DerivedCoreProperties.txt`) and not `StringInfo`. `GraphemeBreakTests` runs every line of `GraphemeBreakTest.txt`. Rule GB9c is
  the form of Unicode 18.0.0: a linker, any number of extenders, and a consonant.
- `fn:collation` writes only the entries that the map supplies and whose value is not empty, never a default, sorted by the ordinal order of the key so the
  result does not depend on the order of the map; booleans are `yes` and `no`, and the string values are written as they are (no percent-encoding).
- `fn:collation-available` is `false` for a URI the engine cannot build a collation for. The draft example `collation-available("http://www.w3.org/2013/collation/UCA?lang=de")`
  returns `true`; here it is `false`, because the UCA collations of this engine have no language tailoring (`lang`, `reorder`, and `version` are not
  recognized) and answering `true` would make `fn:contains(..., $collation)` raise FOCH0002.

All functions count and index in Unicode code points. They are span based: a result is built in a stack buffer that grows
into a pooled array (`TextBuilder`), so only the result string is allocated, and a function that changes nothing returns
its argument. `fn:string-length`, `fn:contains`, `fn:starts-with`, and `fn:ends-with` allocate nothing.

## Embedded Unicode tables

Case mapping and normalization follow the one pinned **Unicode 18.0.0** (the version of `tests/conformance/suites/ucd.json` and of
`UnicodeTables.Version` in the Xml package) on every target framework (`netstandard2.0`, `net10.0`, `net11.0`).
Neither the case mapping of the runtime (`ToUpperInvariant`, `ToLowerInvariant`) nor `string.Normalize` is used: they follow the
Unicode version and the platform of the running process, and the first cannot apply the full mappings the specification asks for.

- `CaseMappingTables.generated.cs`: the simple mappings of `UnicodeData.txt`, overridden by the unconditional rows of
  `SpecialCasing.txt`, and the `Cased` and `Case_Ignorable` ranges of `DerivedCoreProperties.txt` for the Final_Sigma rule.
- `NormalizationTables.generated.cs`: the canonical combining classes, the full canonical and compatibility decompositions
  (Hangul is computed by the algorithm), and the primary composites without the composition exclusions
  (`Full_Composition_Exclusion` of `DerivedNormalizationProps.txt`).

Both files are generated by `StringTablesGenerator` in `tests/NetEvolve.Schemas.XPath.Tests.Unit/Functions/Strings`, and the test
`StringTablesTests` fails when a committed file differs from the generator output. To move to a new Unicode version:

1. Update `url` and `sha256` in `tests/conformance/suites/ucd.json`, and `UnicodeTables.Version` in the Xml package (see the
   README of `Text/Unicode` there).
2. Run the tests of this folder with the variable set, which rewrites the files instead of only comparing them:

   ```shell
   SCHEMAS_UCD_REGENERATE=1 dotnet test --project tests/NetEvolve.Schemas.XPath.Tests.Unit -f net10.0 \
     --treenode-filter "/*/*/StringTablesTests/*"
   ```

3. Run the whole test project. `CaseMappingTests` compares every code point with the pinned files, and
   `UnicodeNormalizationTests` runs `NormalizationTest.txt` of the pinned release for the four forms.

## Limitations

- Case mapping is culture-invariant: the Lithuanian, Turkish, and Azeri rows of `SpecialCasing.txt` are not applied. The
  Final_Sigma rule is applied by `fn:lower-case` (a capital sigma at the end of a word becomes the final small sigma U+03C2).
- The codepoint and the HTML ASCII case-insensitive collation are the built-in collations; a host adds others on the static context, and any collation that is not
  registered is FOCH0002 (#123 AP19, DEF-43 #55, #752). An ordinal comparison of the code units is the codepoint collation for valid strings.
- A surrogate that is not part of a valid pair counts as one code point of its own and maps to itself.
- `fn:encode-for-uri`, `fn:iri-to-uri`, and `fn:escape-html-uri` live in `Functions/QNames` (XP-28, #270; #96); the functions that use
  regular expressions live in `Functions/Regex`. `fn:compare` and `fn:codepoint-equal` belong to XP-25 (#267).
