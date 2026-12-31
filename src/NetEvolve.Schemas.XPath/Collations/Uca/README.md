# Unicode collation (DEF-43, #55)

The collation URIs of the Unicode Collation Algorithm (Functions and Operators 3.1, 5.3.3): `http://www.w3.org/2013/collation/UCA`
followed by `?` and the parameters `name=value`, separated by semicolons. This folder holds the embedded table, its
loader, the canonical decomposition table, and the comparison at primary, secondary, tertiary, quaternary, and identical strength, with
`caseLevel`, `caseFirst`, `alternate`, `maxVariable`, `numeric`, and `backwards`, and the substring matching.

## The embedded table

`Ducet.bin` is the Default Unicode Collation Element Table (UTS #10, `allkeys.txt`, Unicode 18.0.0) in a compact format, embedded as the
resource `NetEvolve.Schemas.XPath.Collations.Uca.Ducet.bin`. The platform culture data is not used (`CompareInfo`, `string.Normalize`
differ between ICU and NLS), so the result is the same on `netstandard2.0`, `net10.0`, and `net11.0`.

| Part | Content |
| --- | --- |
| Header | `DUCT`, format version (1), Unicode version (3 bytes), entry count, contraction count, implicit-weight ranges of the data file (`@implicitweights`) |
| Primary section | Per code point with an entry, sorted: delta of the code point (varint), element count (byte), per element `primary << 1 \| variable` (varint) |
| Secondary section | One varint per element, in the order of the primary section |
| Tertiary section | One byte per element, in the order of the primary section |
| Contraction section | Per contraction: code points, then elements (primary, secondary, tertiary) |

Every section is length-prefixed (raw length, packed length) and compressed with raw deflate (`DeflateStream`, the one that exists on
all three target frameworks). A reader inflates the sections it needs and skips the others by their packed length.

### Size budget

| | Bytes (Unicode 18.0.0) | Budget |
| --- | --- | --- |
| Whole resource | 69,810 | 100,000 |
| Primary section, packed | 62,002 | 70,000 |
| Secondary + tertiary + contractions, packed | 7,678 | none (the contraction part is not read yet) |

Both budgets are asserted by `DucetTableTests`; a table that outgrows them is a design decision, not a silent change. The data changes
about once a year and grows slowly; a CLDR tailoring (a language) adds a section of its own, never entries to these.

### The canonical decomposition table

`Nfd.bin` (embedded as `NetEvolve.Schemas.XPath.Collations.Uca.Nfd.bin`, about 6.5 KB) holds the full canonical decompositions
(2,081 code points, singletons included, no compatibility mappings) and the nonzero combining classes (1,002) of UnicodeData.txt 18.0.0.
The header is `NFD1`, format version (1), the Unicode version (3 bytes), and the two counts; the two sections are length-prefixed and
deflated like those of `Ducet.bin` (code point deltas as varints, per decomposition a length byte and the code points, per class one
byte). The Hangul syllables are decomposed by the algorithm of the standard and not stored. `CanonicalDecomposition.Decompose` is
the NFD used by `strength=identical`; `string.Normalize` is not used. The table loads lazily on the first identical comparison of a
string with a code point from U+00C0 on. Regenerate with
`dotnet run scripts/generate-nfd.cs -- <UnicodeData.txt> src/NetEvolve.Schemas.XPath/Collations/Uca/Nfd.bin`
(input pinned by `tests/conformance/suites/ucd.json`).

### Lazy load, no startup cost

Nothing reads the resource at startup or when a codepoint or HTML collation is used. `DucetTable.Shared` is a `Lazy<DucetTable>`; the
first resolution of a supported Unicode collation URI inflates the primary, secondary, and tertiary sections (about 200 KB raw for the primary section) and builds a direct index of the
Basic Multilingual Plane (256 KB); the supplementary code points use a binary search. An unsupported URI is refused before the table is
touched. The comparison is allocation-free (`UcaLevelReader` is a `ref struct`, one pass per level).

### Regenerating

`dotnet run scripts/generate-ducet.cs -- <allkeys.txt> src/NetEvolve.Schemas.XPath/Collations/Uca/Ducet.bin` with the pinned input
`https://www.unicode.org/Public/UCA/18.0.0/allkeys.txt`. The program prints the SHA-256 of the uncompressed sections, which
`DucetTableTests` pins.

## URI handling

`CollationRegistry` looks an exact URI up first (a collation registered under a UCA URI wins), then asks `UcaCollationFactory`. The
factory resolves a URI only when this slice honors all parameters exactly; every other URI is FOCH0002, never a silent fallback.

| Parameter | Honored |
| --- | --- |
| `strength` | `primary` or `1`, `secondary` or `2`, `tertiary` or `3`, `quaternary` or `4` (the same as tertiary unless `alternate=shifted`), `identical` or `5` (a tie-break on the NFD code points); without it, tertiary (the default of the specification) |
| `caseLevel=yes` | A case-only level after the secondary level (after the primary level at primary strength); at tertiary strength the tertiary level then drops the case |
| `caseFirst=upper` | Uppercase before lowercase: at the case level with `caseLevel=yes`, otherwise at the tertiary level; no effect below tertiary strength without a case level. `lower` and `off` coincide for this table |
| `normalization=yes` | Both strings are put in canonical decomposition (`CanonicalDecomposition`, Hangul included) before the levels are read, so equivalent sequences are equal on every level |
| `alternate=shifted`, `blanked` | Variable elements (and the primary-ignorable ones after them) do not count up to the tertiary level; `shifted` compares their primary weights at quaternary strength |
| `maxVariable=space`, `punct`, `symbol`, `currency` | The highest variable group (default `punct`); no effect with `alternate=non-ignorable` |
| `numeric=yes` | Runs of decimal digits (Nd) compare by their value; leading zeros do not count |
| `backwards=yes` | The secondary weights compare from the end |
| `caseFirst=off`, `caseLevel=no`, `numeric=no`, `backwards=no`, `alternate=non-ignorable`, `normalization=no` | accepted; no effect |
| `fallback` | `yes` or `no`; `yes` lets only a parameter of unknown name be ignored, `no` refuses it |
| `reorder=<codes>` | A comma-separated list of the script codes `Latn`, `Grek`, `Cyrl`, `Geor`, `Armn`, `Hebr`, `Arab` (any case, each at most once): the listed scripts sort first, in the order of the list, then the scripts that are not listed in the order of the table; space, punctuation, symbols, currency symbols, and digits stay before all of them. See "Script reordering" |
| `lang`, `version`, `reorder` with any other code (`Hani`, `others`, `space`, `digit`, and so on), other values of the parameters above | refused (need later slices or CLDR tailoring) |

## How the levels compare

A string is read once per level (UTS #10, 8.1): the nonzero primary weights of its collation elements, then the secondary, then the
tertiary ones. Two strings compare by the first level on which the sequences differ, a shorter sequence that is a prefix of the other
first. A code point without an entry has the implicit primary weights, the secondary weight 0x20, and the tertiary weight 0x02.
`GetHashCode` hashes the levels up to the strength, so equal strings hash equal.

## Substring matching

`UcaSearch` cuts both strings into segments of a starter and its combining marks and attributes the weights of every level to them. A
match is the shortest run of segments whose weights equal those of the value on every level: ignorable characters around it are not part
of it (`substring-after` keeps them), a character is never split (`f` is not in the ligature U+FB00), and neither is a letter and its
marks (`e` is not in `é` from secondary strength on). A value without weights matches at the start. At identical strength the code points
of the canonical decomposition are the units. The substring operations allocate.

## Identical strength

After all other levels are equal, the NFD forms of the two strings (`CanonicalDecomposition`) compare by code point order, not UTF-16
order, so `é` and `e` + U+0301 are equal and a completely ignorable code point (U+200B) still tells strings apart. `GetHashCode` adds
the NFD code points. The levels themselves still read the string as it is (`normalization=no`): a string whose combining marks are not
in canonical order, or Hangul jamo against a precomposed syllable, differs on the levels before the tie-break unless
`normalization=yes` is given.

## Case classes

The case of an element is read from its tertiary weight: `0x02`-`0x06` are the lowercase variants (common, wide, compatibility, font,
circled) and `0x08`-`0x0C` the same variants in uppercase; every other tertiary weight (kana, small forms) is uncased and sorts with
lowercase. Only elements with a primary weight have a case weight, so a combining mark has none. `caseFirst=upper` at the tertiary level
moves the case above the variant, so the variant keeps its order inside each case.

## Script reordering

`reorder` moves script groups (UTS #35, Part 5). A group is a range of primary weights of `Ducet.bin`: the first and last primary weight of
the letters (general categories Lu, Ll, Lt, Lo) of the script, taken from `allkeys.txt`, `UnicodeData.txt`, and `Scripts.txt` 18.0.0
(`UcaReorder.Groups`, a constant to update with the Unicode version). No CLDR data is embedded and no resource grew: the table has seven
rows. At the primary level a weight in a listed group gets the rank of the group in the bits above its 16 bits, every other weight from the
first script on gets the rank after the last listed group, and a weight before the first script (spaces, punctuation, symbols, currency
symbols, digits, modifier letters of other scripts) is not changed. The ranks make the collation keys and `GetHashCode` follow the
reordering. Only scripts whose range is closed in the table are supported; a code without a group here (Han has implicit weights, and
the special groups share ranges with other characters) makes the URI FOCH0002, never an approximation.

## Remaining slices

1. Done: secondary, tertiary, and quaternary strength, `caseFirst`, `caseLevel`.
2. Partly done: `strength=identical`, the embedded canonical decomposition table, and `normalization=yes`. Open: contractions and
   discontiguous contractions (the section is already in the table).
3. Done: Han implicit weights (core Han `FB40`, the other unified ideographs `FB80`, everything else `FBC0`; the ranges are the Unified_Ideograph
   ranges of UCD 18.0.0, pinned by `ucd.json`, and are a constant of `DucetTable` to update with the Unicode version).
4. Done: `alternate=shifted` and `blanked`, `maxVariable`, `numeric`, `backwards`. The Nd ranges are a constant of `UcaLevelReader` to update
   with the Unicode version.
5. Done: substring matching (`contains`, `starts-with`, `ends-with`, `substring-before`, `substring-after`) on collation units.
6. Partly done: `reorder` for seven scripts (see above). Open: `lang` through embedded CLDR tailoring, `reorder` for the other scripts, Han, and the
   special groups; both need the script boundaries and tailoring rules of CLDR.
7. Done: `fn:collation-key` (#80, #2143) over the level keys: the weights of every compared level (the secondary ones reversed with
   `backwards=yes`), four octets each, a zero weight after each level, and at identical strength the code points of the canonical
   decomposition; the keys compare octet by octet as `Compare` does, and equal strings give equal keys.

## License of the data

`allkeys.txt` is © Unicode, Inc., distributed under the Unicode License v3 (https://www.unicode.org/license.txt), which allows the use
of the data in any product provided the notice is kept; `THIRD-PARTY-NOTICES.md` at the root carries it.
