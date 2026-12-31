# Third-party notices

## Unicode Collation Algorithm data

`src/NetEvolve.Schemas.XPath/Collations/Uca/Ducet.bin` is derived from `allkeys.txt` (Default Unicode Collation Element Table,
Unicode 18.0.0, https://www.unicode.org/Public/UCA/18.0.0/allkeys.txt).

Copyright © 2026 Unicode, Inc. Unicode and the Unicode Logo are registered trademarks of Unicode, Inc. in the U.S. and other
countries. The data is provided under the Unicode License v3, the full text of which is at https://www.unicode.org/license.txt.

The script groups of the `reorder` parameter (`src/NetEvolve.Schemas.XPath/Collations/Uca/UcaReorder.cs`, seven ranges of primary weights) are
derived from the same `allkeys.txt` and from `UnicodeData.txt` and `Scripts.txt` of the Unicode Character Database 18.0.0
(https://www.unicode.org/Public/18.0.0/ucd/), under the same Unicode License v3. No Unicode CLDR data is included.

## HTML named character references

`src/NetEvolve.Schemas.XPath/Functions/Strings/Html5CharacterReferences.generated.cs` holds the names and replacement text of the named character
references of the HTML Living Standard, section 13.5 (https://html.spec.whatwg.org/multipage/named-characters.html), for `fn:char`. The data was
taken from `html.entities.html5` of the Python standard library, which is generated from the same table.

Copyright © WHATWG (Apple, Google, Mozilla, Microsoft). The HTML Standard is licensed under a Creative Commons Attribution 4.0 International
License (https://creativecommons.org/licenses/by/4.0/); the data is used without change.

## fdlibm (sine, cosine, tangent)

`src/NetEvolve.Schemas.XPath/Functions/Math/FdLibm.cs` is a managed port of the argument reduction (`__ieee754_rem_pio2`,
`__kernel_rem_pio2`) and the `__kernel_sin`, `__kernel_cos` and `__kernel_tan` kernels of the Sun fdlibm library, in the form of the
FreeBSD msun library (https://www.netlib.org/fdlibm/, https://cgit.freebsd.org/src/tree/lib/msun/src). It gives `math:sin`,
`math:cos` and `math:tan` the same result on every target framework and host.

Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.

Developed at SunSoft, a Sun Microsystems, Inc. business. Permission to use, copy, modify, and distribute this software is freely
granted, provided that this notice is preserved.

## Schema for the XML representation of JSON

`src/NetEvolve.Schemas.XPath/Functions/Json/schema-for-json.xsd` is the schema for the XML representation of JSON from XPath and XQuery
Functions and Operators 4.0 (qt4cg/qtspecs, commit `f0c99407a0db5b0f23fe892f2c6a66602aaece49`, `specifications/xpath-functions-40/src/schema-for-json.xsd`).
It is embedded unchanged and validates the result of `fn:json-to-xml` under the option `validate`. As stated in the file, it is made
available under the terms of the W3C software notice and license (https://www.w3.org/Consortium/Legal/copyright-software-19980720).
