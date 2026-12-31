# JSON functions

`fn:parse-json`, `fn:json-doc`, `fn:json-to-xml`, and `fn:xml-to-json` (Functions and Operators 3.1, chapter 17; 4.0 draft pinned on
[#50](https://github.com/dailydevops/schemas/issues/50)). `fn:json-doc` reads its text through the same pool and resolver as
`fn:unparsed-text` (`../Documents`), so a denied resource stays denied.

## XPath 3.1

`fn:json-to-xml` keeps the lexical form of a number, ignores a leading byte order mark, and gives its result the static base URI as base
URI. `fn:xml-to-json` rejects an attribute in the namespace of the functions (FOJS0006), accepts a boolean `escaped` on any element
(it counts for strings only), and compares the keys of a map after their escape sequences are resolved. `fn:parse-json` still rejects a
byte order mark and returns `xs:double` for every number.

## XPath 4.0

The 4.0 forms are separate registrations with the version mask `V40`; XPath 3.1 keeps its rules.

| Function | What changes under `V40` |
| -------- | ------------------------ |
| all four | an empty option argument counts as the empty map |
| `fn:parse-json`, `fn:json-doc` | the options `null` (the value of JSON null, at most one item, XPTY0004 otherwise), `number-format` (`double`, `decimal`, `adaptive`, XPTY0004 otherwise), and `retain-order` (type checked; a map keeps the order of its entries anyway) |
| `fn:parse-json`, `fn:json-doc`, `fn:json-to-xml` | the permitted characters are those of XML 1.1: U+0000, unpaired surrogates, U+FFFE, and U+FFFF go to the `fallback` function (U+FFFD by default), whose atomic result is used as its string value; `escape` keeps only the characters that need it in escaped form (U+0000 to U+001F, U+007F to U+009F, backslash, and the characters that are not permitted), and duplicate keys are compared in that form; `fallback` together with `escape` is FOJS0005; a leading byte order mark is skipped |
| `fn:json-to-xml` | a `number` element keeps the lexical form of the input (as in XPath 3.1), or the string value of the result of the `number-parser` function |
| `fn:xml-to-json` | the option `escape-solidus`, a number keeps its lexical form adjusted to the JSON grammar (no plus sign, no redundant leading zeros, a digit on both sides of the decimal point) |

## Limitations

- The option `validate` of `fn:json-to-xml` is not supported (FOJS0004).
- The result tree of `fn:json-to-xml` is XML 1.0: a control character (U+0001 to U+001F except tab, carriage return, and line feed) that the input
  writes as an escape sequence becomes U+FFFD there, although `fn:parse-json` keeps it. The base URI of the result document is not set.
- The option `liberal` accepts trailing commas, raw control characters, unknown escape sequences, and leading zeros; it does not accept a plus sign.
- `fn:json-doc` does not look at the media type of the resource, and the permitted characters of its text are those of `fn:unparsed-text`.
