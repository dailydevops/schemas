namespace NetEvolve.Schemas.XPath.Xdm.Values;

using System.Collections;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The items of a lazy sequence that was made while the years are numbered by XML Schema 1.1 (XPath 4.0): every step of the enumeration runs
/// with that numbering, because the items are read after the evaluation that made them has returned (#3566).
/// </summary>
internal sealed class YearNumberedItems(IEnumerable<XdmItem> source) : IEnumerable<XdmItem>
{
    /// <inheritdoc />
    public IEnumerator<XdmItem> GetEnumerator() => new Enumerator(source.GetEnumerator());

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Enumerator(IEnumerator<XdmItem> inner) : IEnumerator<XdmItem>
    {
        public XdmItem Current => inner.Current;

        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            var outer = YearNumbering.Enter(true);
            try
            {
                return inner.MoveNext();
            }
            finally
            {
                YearNumbering.Leave(outer);
            }
        }

        public void Reset() => inner.Reset();

        public void Dispose() => inner.Dispose();
    }
}
