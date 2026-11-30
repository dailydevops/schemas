namespace NetEvolve.Schemas.Xml.Contracts;

/// <summary>The origin of a <see cref="IXmlSink.Text"/> event; consecutive text events of any kind form one text node.</summary>
public enum XmlTextKind
{
    /// <summary>Character data.</summary>
    Text = 0,

    /// <summary>The content of a CDATA section; kept so a writer can re-emit the section.</summary>
    CData = 1,

    /// <summary>A resolved character or predefined entity reference, including a character reference to a line feed.</summary>
    Reference = 2,

    /// <summary>A line break of the input (CR, LF, or CRLF), normalized to one line feed; literal white space.</summary>
    LineBreak = 3,
}
