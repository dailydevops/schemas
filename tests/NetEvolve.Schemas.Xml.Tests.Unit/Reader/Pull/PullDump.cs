namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Pull;

using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>Drains a pull reader into the line format of <see cref="PushDumpSink"/>.</summary>
internal static class PullDump
{
    internal static string Sync(XmlPullReader reader)
    {
        var lines = new StringBuilder();
        while (reader.Read())
        {
            Append(lines, reader);
        }

        return lines.ToString();
    }

    internal static async Task<string> AsyncDump(XmlPullReader reader, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var lines = new StringBuilder();
        while (await reader.ReadAsync(cancellationToken))
        {
            Append(lines, reader);
        }

        return lines.ToString();
    }

    private static void Append(StringBuilder lines, XmlPullReader r)
    {
        var name = $"{r.Prefix}:{r.LocalName}{{{r.NamespaceUri}}}";
        _ = r.EventKind switch
        {
            XmlEventKind.StartDocument => lines
                .Append("SD ")
                .Append(r.Value)
                .Append('|')
                .Append(r.Encoding)
                .Append('|')
                .Append(r.Standalone?.ToString() ?? "-")
                .Append('\n'),
            XmlEventKind.EndDocument => lines.Append("ED\n"),
            XmlEventKind.StartElement => lines
                .Append("SE ")
                .Append(name)
                .Append(" @")
                .Append(r.ElementPosition)
                .Append('\n'),
            XmlEventKind.NamespaceDeclaration => lines
                .Append("NS ")
                .Append(r.Prefix)
                .Append('=')
                .Append(r.NamespaceUri)
                .Append('\n'),
            XmlEventKind.Attribute => lines.Append("AT ").Append(name).Append('=').Append(r.Value).Append('\n'),
            XmlEventKind.EndAttributes => lines.Append("EA\n"),
            XmlEventKind.EndElement => lines.Append("EE ").Append(name).Append('\n'),
            XmlEventKind.Text => lines.Append("T ").Append(r.ValueSpan).Append('\n'),
            XmlEventKind.Comment => lines.Append("C ").Append(r.Value).Append('\n'),
            XmlEventKind.ProcessingInstruction => lines
                .Append("PI ")
                .Append(r.LocalName)
                .Append('=')
                .Append(r.Value)
                .Append('\n'),
            XmlEventKind.Doctype => lines.Append("DT ").Append(r.Value).Append('\n'),
            _ => lines,
        };
    }
}
