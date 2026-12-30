# URI functions

The URI functions that XPath and XQuery Functions and Operators 4.0 adds, on top of the function registry (`Functions/Binding`), measured against the
draft at `qt4cg/qtspecs` commit `f0c99407a0db5b0f23fe892f2c6a66602aaece49`. One registration file (`Registration.cs`) stages the group into the default
catalog; one sealed class per function. The functions are visible under `V40` only; XPath 3.1 and lower do not know them.

| Function             | Arity | Result                                    | Notes                                                                                          |
| -------------------- | ----- | ----------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `fn:decode-from-uri` | 1     | `xs:string`                               | percent escapes become the characters that their octets spell in UTF-8; `+` stays a plus sign  |
| `fn:parse-uri`       | 1..2  | `fn:uri-structure-record?` (a map)        | options `allow-deprecated-features`, `omit-default-ports`, `unc-path`; FOUR0001 for a bracket  |
| `fn:build-uri`       | 1..2  | `xs:string`                               | options `allow-deprecated-features`, `omit-default-ports`; the field `uri` is ignored          |

- `UriText` holds the percent-decoding and the percent-encoding, `UriParser` the transformations of `fn:parse-uri` in the order of the draft, and
  `UriSchemes` the lists that the draft leaves to the implementation.
- Decoding works on the UTF-8 octets. A percent sign that is no escape stands for U+FFFD and consumes up to two of the octets after it (so `%ü!` gives
  U+FFFD and `!`, which the QT4 cases fn-decode-from-uri-13 to 15 expect). The octets are read as UTF-8 by a reader of this library, so every target
  framework replaces an invalid sequence the same way (the maximal invalid subpart becomes one U+FFFD). U+0000, U+FFFE, and U+FFFF become U+FFFD.
- Known hierarchical schemes: `file`, `ftp`, `ftps`, `http`, `https`, `ldap`, `ldaps`, `sftp`, `ssh`, `telnet`, `ws`, `wss`. Known non-hierarchical schemes:
  `about`, `cid`, `data`, `fax`, `geo`, `jar`, `javascript`, `magnet`, `mailto`, `mid`, `news`, `sip`, `sips`, `sms`, `tag`, `tel`, `urn`. Any other scheme is
  hierarchical when the remainder starts with a solidus. Default ports: http 80, https 443, ftp 21, ssh 22. The scheme is compared without regard to case and
  returned as written.
- The result of `fn:parse-uri` is an ordinary map with all fourteen fields in the order of the draft; a field that is not present is the empty sequence.
  The query, the fragment, and the authority are the empty sequence when they have zero length (the userinfo is not: `http://@host` has the userinfo `""`),
  and a port that is no decimal number is the empty sequence. A port of more than 4096 digits raises FOCA0003. A bare `//` matches no authority expression of
  the draft, so it stays the path. `unc-path` makes a string without a scheme or drive letter the scheme `file`, as the numbered step of the draft says.
- Options follow the option parameter conventions: a key may be an `xs:string`, `xs:untypedAtomic`, or `xs:anyURI` equal to the name, a key that is an `xs:QName`
  in a namespace is ignored, and any other key that the function does not know is XPTY0004. A value is one `xs:boolean` (an untyped value is cast).
- `fn:build-uri` takes a map that matches the record type: a key that is not a field, or a value of another type, is XPTY0004; an untyped value is cast to the
  field type (FORG0001 when it does not fit) and an `xs:anyURI` is promoted to a string. A field is present when it is not the empty sequence, so an empty
  `query-parameters` map is present and builds no query (the `query` field is the fallback of an absent field only). Limitation: a record without a scheme
  but with an authority gets no leading `//`, because the draft ties that delimiter to the scheme.
- Limitations: the maps carry no record label, so `fn:uri-structure-record` as a declared type in a function signature (the keyword cases
  `Keywords-fn-parse-uri-1` and `Keywords-fn-build-uri-1`) is not matched; the QT4 cases `fn-build-uri-020` and `fn-build-uri-023` pass `unc-path` to
  `fn:build-uri`, which the pinned draft does not list as an option of that function.
