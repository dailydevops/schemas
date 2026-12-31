# Embedded Unicode tables

Lookup tables for the Unicode general category, the block, the script, and the simple case folding of a code point, embedded
in the Xml package so the regex engine gives the same answers on every target framework (`netstandard2.0`,
`net10.0`, `net11.0`). The runtime's own Unicode data is never consulted.

## Pinned version

**Unicode 18.0.0.** The version is exposed as `UnicodeTables.Version`. Results follow this one version, not the
Unicode version of the running .NET. The Unicode Character Database files are pinned by checksum in
`tests/conformance/suites/ucd.json` (the official `UCD.zip` of that release); they are fetched on demand and
never committed.

## API (internal)

| Member                                    | Result                                                                                  |
| ----------------------------------------- | --------------------------------------------------------------------------------------- |
| `GetCategory(int)`                        | `UnicodeGeneralCategory` of a code point                                                |
| `GetBlock(int)` / `GetBlockName(int)`     | Position of the block in `Blocks.txt` (`NoBlock` for `No_Block`) and its name           |
| `FindBlock(ReadOnlySpan<char>)`           | Handle for a normalized block name (spaces and underscores removed, hyphens and case kept) |
| `IsInBlock(int handle, int codePoint)`    | Whether a code point is in the named block                                              |
| `GetScript(int)` / `GetScriptName(int)`   | Script ordinal of a code point (`Scripts.txt`; unlisted code points are `Unknown`) and its long name |
| `FindScript(ReadOnlySpan<char>)`          | Script ordinal by its long name, short name, or other alias of `PropertyValueAliases.txt`; exact match, `NoScript` when unknown |
| `ScriptRanges(int)`                       | The code points of a script as pairs of first and last code point                      |
| `SimpleCaseFold(int)`                     | Simple case folding (`C` and `S` entries of `CaseFolding.txt`)                          |
| `FullCaseFold(int, Span<int>)`            | Full case folding (`F` entries): 2 or 3 code points, or 0 when the code point has none  |

All lookups are allocation-free and accept any `int`; a value outside U+0000 to U+10FFFF is unassigned (`Cn`), in
no block, and folds to itself.

## Documented results and limitations

- Unassigned code points and the noncharacters (U+FDD0 to U+FDEF, U+nFFFE, U+nFFFF) are `Cn`.
- Surrogates (U+D800 to U+DFFF) are `Cs`; private use code points are `Co`, as in `UnicodeData.txt`.
- `SimpleCaseFold` is the simple folding only, and it is the default of the regex engine (XPath F&O 3.1 section 5.6.2
  defines the case variants of a character as single characters). The full foldings (`F` entries, for example U+00DF
  to `ss`) are embedded as well and used only when the host sets `RegexOptions.FullCaseFolding` together with
  `RegexOptions.IgnoreCase`; the parser then lets a run of adjacent literals match the multi-character folds (`ss`
  and U+00DF match each other). Character classes, quantified items, groups, and back references keep the simple
  folding, and an overlapping run such as `ssss` is limited to 1024 alternatives (a limit error). The Turkic
  foldings (`T`) are not applied.
- Block names are the `Blocks.txt` names. `FindBlock` additionally knows the superseded names that XSD 1.1 Part 2
  (G.4.2.3) cites as alias rows: `Greek` (U+0370 to U+03FF), `CombiningMarksforSymbols` (U+20D0 to U+20FF), and
  `PrivateUse` (U+E000 to U+F8FF, U+F0000 to U+FFFFD, U+100000 to U+10FFFD, the ranges as cited there), plus the
  Blocks 4.0.0 name `CyrillicSupplementary` (U+0500 to U+052F). The fixtures `Fixtures/Blocks-3.1.txt` and
  `Fixtures/Blocks-4.0.0.txt` in the unit-test project pin which names exist; a test resolves every one of them.

## Unicode 3.1 tables for XSD 1.0

`UnicodeTables31` holds the general category runs and the block names of Unicode 3.1.0, the version XSD 1.0 Part 2
(Appendix F) cites. The XSD pattern facet selects it in XSD 1.0 mode (`XsdVersion.V10`) for `\p{..}`, `\P{..}`, `\p{IsXxx}`,
`\d`, `\w`, and `\W`; XSD 1.1 mode and the XPath regex functions keep the 18.0.0 tables. Blocks added after 3.1 (for example
`IsTagalog` or `IsGreekandCoptic`) are unknown names in XSD 1.0 mode. Case folding is not part of it: XSD patterns have no
case flag. The generated file is about 29 KB of source (the 18.0.0 file is about 112 KB).

The inputs are the committed fixtures `UnicodeData-3.1.0.txt` and `Blocks-3.1.txt` in
`tests/NetEvolve.Schemas.Xml.Tests.Unit/Text/Unicode/Fixtures`, both pinned by SHA-256 in a test. Regenerate with the
same variable and the filter `/*/*/UnicodeTables31Tests/CommittedTables_AreReproducibleFromThePinnedFixtures`.
## Regenerating the tables

`UnicodeTables.generated.cs` is generated from the pinned files by `UnicodeTableGenerator` in
`tests/NetEvolve.Schemas.Xml.Tests.Unit/Text/Unicode`. To move to a new Unicode version:

1. Download the new `UCD.zip` from `https://www.unicode.org/Public/<version>/ucd/` and compute its SHA-256.
2. Update `url` and `sha256` in `tests/conformance/suites/ucd.json`, and `UnicodeTables.Version`.
3. Run the generator test with the variable set, which rewrites the file instead of only comparing it:

   ```shell
   SCHEMAS_UCD_REGENERATE=1 dotnet test --project tests/NetEvolve.Schemas.Xml.Tests.Unit -f net10.0 \
     --treenode-filter "/*/*/*/CommittedTables_AreReproducibleFromThePinnedFiles"
   ```

4. Run the whole test project. The tests compare every code point against the pinned files; without the variable the
   same test fails whenever the committed file differs from the generator output.
