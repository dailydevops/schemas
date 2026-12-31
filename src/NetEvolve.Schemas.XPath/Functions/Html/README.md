# HTML functions (Functions and Operators 4.0)

`fn:parse-html($value, $options)` and `fn:html-doc($source, $options)` are registered for XPath 4.0 only; XPath 3.1 and lower do not see them.

## Parser

The tokenizer and the tree construction of the HTML Living Standard (13.2.5 and 13.2.6) are implemented in this folder, without a dependency, so every target framework behaves the same. The result is built through an intermediate tree and mapped to the XDM tree as the draft describes: elements are in the XHTML namespace, SVG and MathML elements in their own namespaces (with the case of the SVG names), the content of a `template` element is an ordinary child, and the document type declaration is not a node.

Names and characters that XML cannot hold follow the coercion rules of the standard (13.2.9): a name is escaped with `U` and six hexadecimal digits per character (`a:b` becomes `aU00003Ab`), a character that XML cannot hold becomes U+FFFD, and two hyphens in a comment are separated by a space.

## Options

- `encoding`: the encoding of binary input. A byte order mark wins, then this option, then a `meta` declaration in the first 1024 octets, then UTF-8. Supported: UTF-8, UTF-16 (both byte orders), windows-1252 (and its aliases ISO-8859-1, Latin-1, US-ASCII), windows-1251. Another name is FODC0011. The empty sequence means no option; a string input ignores it.
- `fail-on-error`: a parse error of the standard (including a missing document type declaration, an end tag without a start tag, an unknown named character reference, and a name that needs escaping) is FODC0011.
- Every other key is XPTY0004, except a key of the type `xs:QName` in a namespace, which is ignored.

## Secure by default

The input is only parsed. Nothing the content names is ever read (`link`, `script`, `img`, `iframe`, and `base` are plain elements), and no script runs. `fn:html-doc` loads the octets through the resource resolver of the evaluation context like `fn:unparsed-binary` (FOUT1170 when the resolver denies or does not know the resource; the default resolver denies every URI). Every loop of the parser is iterative and bounded: the nesting depth, the number of times a token is processed again, and the adoption agency algorithm have limits, and the limits of the XML tree (256 levels, 256 attributes per element) apply, so a hostile document is refused with FODC0011.

## Limitations of this first slice

- `frameset` documents are not modeled; `frameset` and `frame` tags are ignored.
- The escaped and double-escaped script data states are not modeled: a `script` ends at the first `</script`.
- XHTML (the XML syntax) is not detected; every input is parsed with the rules for HTML.
- Scripting is disabled, so `noscript` content is parsed as markup.
- The select modes follow the behavior of current browsers for markup inside `select`, but not every corner of the customizable select.
- Quirks mode is derived from the document type declaration with a short list of public identifiers; the limited quirks mode is not distinguished.
- `id` attributes are not typed as IDs, and the document has neither a base URI nor a document URI.
- Only the encodings listed above are supported.
