# Third-party notices

## Unicode Collation Algorithm data

`src/NetEvolve.Schemas.XPath/Collations/Uca/Ducet.bin` is derived from `allkeys.txt` (Default Unicode Collation Element Table,
Unicode 18.0.0, https://www.unicode.org/Public/UCA/18.0.0/allkeys.txt).

Copyright © 2026 Unicode, Inc. Unicode and the Unicode Logo are registered trademarks of Unicode, Inc. in the U.S. and other
countries. The data is provided under the Unicode License v3, the full text of which is at https://www.unicode.org/license.txt.

## fdlibm (sine, cosine, tangent)

`src/NetEvolve.Schemas.XPath/Functions/Math/FdLibm.cs` is a managed port of the argument reduction (`__ieee754_rem_pio2`,
`__kernel_rem_pio2`) and the `__kernel_sin`, `__kernel_cos` and `__kernel_tan` kernels of the Sun fdlibm library, in the form of the
FreeBSD msun library (https://www.netlib.org/fdlibm/, https://cgit.freebsd.org/src/tree/lib/msun/src). It gives `math:sin`,
`math:cos` and `math:tan` the same result on every target framework and host.

Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.

Developed at SunSoft, a Sun Microsystems, Inc. business. Permission to use, copy, modify, and distribute this software is freely
granted, provided that this notice is preserved.
