# Collations

The collation registry of the XPath 2.0 engine (Functions and Operators 1.0, section 7.3, Equality and Comparison of Strings), and
the two functions that compare strings: `fn:compare` (two and three arguments) and `fn:codepoint-equal`. One registration file
(`Registration.cs`) stages the group into the default function catalog.

## Built-in collations

The HTML ASCII case-insensitive collation, `http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive`
(Functions and Operators 3.1, 5.3.2), folds the letters A to Z to a to z and compares every other character by code point; `é` and
`É` stay different. The Unicode codepoint collation, `http://www.w3.org/2005/xpath-functions/collation/codepoint`, is the other built-in collation. It
orders strings by Unicode code point, not by UTF-16 code unit: a supplementary character follows U+FFFD, which a comparison of the
code units gets the other way round. No operating system culture data is used, so the result is the same on every target framework
(`netstandard2.0`, `net10.0`, `net11.0`), and a comparison allocates nothing.

The Unicode case-insensitive collation, `http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive` (Functions and
Operators 4.0, 5.3.4), is known under XPath 4.0 only; under XPath 3.1 and lower it stays `FOCH0002`. Two strings compare as their
lower-cased forms (`fn:lower-case`, full case mapping with the Final_Sigma rule) in the codepoint collation, and the collation key of
a string is its lower-cased form. The collation units are the code points of the lower-cased form: a match can start or end inside the
code points of one character that lower-cases to several (U+0130 gives `i` and U+0307), and then the whole character counts as matched.
The registry of a static context is `CollationRegistry.ForVersion`; a host collation under the same URI wins. The functions that
search for the last occurrence lower-case the whole text once, so the Final_Sigma rule sees the characters before a match.

A URI of the Unicode Collation Algorithm family (`http://www.w3.org/2013/collation/UCA`, with or without `?strength=primary|secondary|tertiary`) resolves to the Unicode
collation of `Uca/` (DEF-43, #55; strengths primary to tertiary, see `Uca/README.md`). Every other collation URI is the
error `FOCH0002`, never a silent fallback: an unknown absolute URI, and a UCA URI whose parameters the slice does not honor yet.

| Type                | Role                                                                                                       |
| ------------------- | ---------------------------------------------------------------------------------------------------------- |
| `Collation`         | A collation: `Compare`, `AreEqual`, and the substring matching `StartsWith`, `EndsWith`, and `TryFind`.    |
| `CodepointCollation`| A built-in collation; a match never starts or ends inside a surrogate pair.                                |
| `HtmlAsciiCaseInsensitiveCollation` | A built-in collation; folds the ASCII letters A to Z only.                                   |
| `CollationRegistry` | Maps a collation URI to a collation; immutable, `With` returns a new registry; `Resolve` raises `FOCH0002`. |
| `CompareFunction`, `CodepointEqualFunction`, `DefaultCollationFunction` | `fn:compare`, `fn:codepoint-equal`, and `fn:default-collation`. |

## Resolution of a URI

An absolute URI (it starts with a scheme) is looked up as written. A relative URI is resolved against the static base URI first, and
then looked up. A relative URI without an absolute static base URI finds no collation. `fn:codepoint-equal` always uses the codepoint
collation and takes no collation argument.

## Registering a collation of the host

`CollationRegistry.Default.With(collation)` returns a registry that also knows the collation, found by its absolute URI; a collation
registered under the URI of another one replaces it. A function that takes a collation argument is built over a registry:
`new CompareFunction(registry, staticBaseUri)` is a function of the `fn` namespace that a host registers in its own layer, which
overrides the built-in one (the layering of the function registry).

## Comparison rules of XPath 4.0

Under `V40`, `fn:compare`, `fn:min`, `fn:max`, and `fn:index-of` follow the comparison rules of the draft ([#3351](https://github.com/dailydevops/schemas/issues/3351)): `fn:compare` orders any two comparable atomic values (`XPTY0004` otherwise), `fn:min` and `fn:max` return a value of the input without promotion and the first NaN they meet, `fn:index-of` finds NaN and compares numbers exactly, and all four accept an empty collation argument. `fn:sort`, `fn:highest`, `fn:lowest`, and `fn:distinct-values` keep their comparison rules.

## Limitations

- Only the codepoint, the HTML ASCII case-insensitive, and the Unicode collation at primary to tertiary strength ship; other collations raise `FOCH0002`.
- A host registers a collation with `XPathStaticContext.Builder.WithCollation(XPathCollation)`. The function registry binds every
  function that takes a collation argument (`fn:compare`, `fn:contains`, `fn:starts-with`, `fn:ends-with`, `fn:substring-before`,
  `fn:substring-after`, `fn:index-of`, `fn:distinct-values`, `fn:deep-equal`, `fn:min`, `fn:max`, `fn:contains-token`,
  `array:sort`) to the registry and the static base URI of the static context (`CollationScope`), so a relative collation URI is
  resolved against the base URI and an unregistered one is `FOCH0002`. A call that was not bound sees the built-in registry and no
  base URI.
- `fn:distinct-values` hashes strings through `XPathCollation.GetHashCode(string)`. Its default is a constant, which is correct for any
  equality but quadratic for strings; a host that wants the linear hash set overrides it with a hash of the sort key.
- A host sets the default collation of the static context with `XPathStaticContext.Builder.WithDefaultCollation(string)` (a relative URI is resolved against the base URI, an unregistered one is `FOCH0002` at `Build`); `DefaultCollationUri` reads it. A function that takes a collation argument and gets none, the string comparison operators (`eq`, `ne`, `lt`, `le`, `gt`, `ge`, `=`, `!=`, `<`, `<=`, `>`, `>=`), and `fn:default-collation` use it. Without one the codepoint collation applies, and the comparison nodes keep their allocation-free codepoint path.
- An unpaired surrogate counts as the code point of its own code unit; a valid `xs:string` holds none.
