namespace NetEvolve.Schemas.Xml.Reader.Core;

internal partial struct XmlTokenizer
{
    /// <summary>Sets the XML version whose rules scan the text from here on: the tokenizer of an entity takes the version of that entity (section 4.3.4), not the one of the document.</summary>
    /// <param name="xml11"><see langword="true"/> for the XML 1.1 rules.</param>
    internal void SetEntityVersion(bool xml11) => _xml11 = xml11;
}
