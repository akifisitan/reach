using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Reach.Module.SoapSearch.Extraction;

// XML Tools v2's text-based layout: indent elements, keep text inline and split
// subsequent xmlns attributes. Never serialize an XML DOM back over the payload.
internal interface ISoapEnvelopeFormatter
{
    string Format(
        string xml,
        bool requireSoapEnvelope = false,
        SoapExtractionLimits? limits = null
    );
}

internal sealed partial class SoapEnvelopeFormatter : ISoapEnvelopeFormatter
{
    public string Format(
        string xml,
        bool requireSoapEnvelope = false,
        SoapExtractionLimits? limits = null
    )
    {
        var bounds = limits ?? SoapExtractionLimits.Default;
        if (xml.Length > bounds.EnvelopeCharacters)
        {
            throw new XmlException("Envelope character limit exceeded.");
        }

        var preservedElements = Validate(xml, requireSoapEnvelope, bounds.XmlDepth);
        var roots = new List<Node>();
        var stack = new Stack<Node>();
        var elementIndex = 0;
        foreach (var token in Tokens().Matches(xml).Cast<Match>())
        {
            var text = token.ValueSpan;
            if (text.StartsWith("</", StringComparison.Ordinal))
            {
                var node = stack.Pop();
                node.CloseStart = token.Index;
                node.End = token.Index + token.Length;
                continue;
            }

            var element = text[0] == '<' && text[1] is not ('!' or '?');
            var child = new Node(token.Index, token.Index + token.Length, element);
            (stack.TryPeek(out var parent) ? parent.Children : roots).Add(child);
            if (element)
            {
                child.Preserve = preservedElements[elementIndex++];
                if (!text.EndsWith("/>", StringComparison.Ordinal))
                {
                    stack.Push(child);
                }
            }
        }

        var output = new FormattedEnvelope(bounds.FormattedCharacters);
        var newline = xml.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        foreach (var root in roots)
        {
            if (IsWhitespace(xml.AsSpan(root.Start, root.End - root.Start)))
            {
                continue;
            }

            if (output.Length > 0)
            {
                output.Append(newline);
            }

            Write(root, xml, output, 0, newline);
        }

        return output.ToString();
    }

    private static List<bool> Validate(string xml, bool requireSoapEnvelope, int maxDepth)
    {
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(
            input,
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }
        );
        var elements = new List<bool>();
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.Depth >= maxDepth)
            {
                throw new XmlException("XML depth limit exceeded.");
            }

            if (
                elements.Count == 0
                && requireSoapEnvelope
                && (
                    reader.LocalName != "Envelope"
                    || reader.NamespaceURI
                        is not (
                            "http://schemas.xmlsoap.org/soap/envelope/"
                            or "http://www.w3.org/2003/05/soap-envelope"
                        )
                )
            )
            {
                throw new XmlException("The log event does not contain a SOAP envelope.");
            }

            elements.Add(reader.XmlSpace == XmlSpace.Preserve);
        }

        return elements;
    }

    private static void Write(
        Node node,
        string xml,
        FormattedEnvelope output,
        int depth,
        string newline
    )
    {
        var hasElements = node.Children.Any(x => x.IsElement);
        var hasText = node.Children.Any(x =>
            !x.IsElement
            && (
                xml.AsSpan(x.Start).StartsWith("<![CDATA[", StringComparison.Ordinal)
                || (xml[x.Start] != '<' && !IsWhitespace(xml.AsSpan(x.Start, x.End - x.Start)))
            )
        );

        if (!node.IsElement || node.Preserve || (hasElements && hasText))
        {
            output.Append(xml.AsSpan(node.Start, node.End - node.Start));
            return;
        }

        var opening = xml[node.Start..node.OpenEnd];
        var position = 0;
        foreach (Match match in Attributes().Matches(opening))
        {
            output.Append(opening.AsSpan(position, match.Index - position));
            var name = match.Groups["name"].ValueSpan;
            if (
                position > 0
                && (
                    name.SequenceEqual("xmlns")
                    || name.StartsWith("xmlns:", StringComparison.Ordinal)
                )
            )
            {
                output.Append(newline);
                output.Indent((depth + 1) * 4);
            }
            else
            {
                output.Indent(1);
            }

            output.Append(match.Groups["attribute"].ValueSpan);
            position = match.Index + match.Length;
        }

        output.Append(opening.AsSpan(position));

        if (node.CloseStart == node.OpenEnd && node.End == node.OpenEnd)
        {
            return;
        }

        if (!hasElements || hasText)
        {
            output.Append(xml.AsSpan(node.OpenEnd, node.End - node.OpenEnd));
            return;
        }

        foreach (var child in node.Children)
        {
            if (!child.IsElement && IsWhitespace(xml.AsSpan(child.Start, child.End - child.Start)))
            {
                continue;
            }

            output.Append(newline);
            output.Indent((depth + 1) * 4);
            Write(child, xml, output, depth + 1, newline);
        }

        output.Append(newline);
        output.Indent(depth * 4);
        output.Append(xml.AsSpan(node.CloseStart, node.End - node.CloseStart));
    }

    private sealed class FormattedEnvelope
    {
        private readonly StringBuilder _text = new();
        private readonly int _limit;

        public FormattedEnvelope(int limit)
        {
            _limit = limit;
        }

        public int Length => _text.Length;

        public void Append(ReadOnlySpan<char> value)
        {
            CheckLength(value.Length);
            _text.Append(value);
        }

        public void Indent(int count)
        {
            CheckLength(count);
            _text.Append(' ', count);
        }

        private void CheckLength(int length)
        {
            if (length > _limit - _text.Length)
            {
                throw new XmlException("Formatted envelope character limit exceeded.");
            }
        }

        public override string ToString() => _text.ToString();
    }

    private static bool IsWhitespace(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (character is not (' ' or '\t' or '\r' or '\n'))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class Node
    {
        public Node(int start, int openEnd, bool isElement)
        {
            Start = start;
            OpenEnd = openEnd;
            CloseStart = openEnd;
            End = openEnd;
            IsElement = isElement;
        }

        public int Start { get; }
        public int OpenEnd { get; }
        public int CloseStart { get; set; }
        public int End { get; set; }
        public bool IsElement { get; }
        public bool Preserve { get; set; }
        public List<Node> Children { get; } = [];
    }

    [GeneratedRegex(
        "<!--[\\s\\S]*?-->|<!\\[CDATA\\[[\\s\\S]*?\\]\\]>|<\\?[\\s\\S]*?\\?>|<(?:[^<>\"']|\"[^\"]*\"|'[^']*')*>|[^<]+"
    )]
    private static partial Regex Tokens();

    [GeneratedRegex("\\s+(?<attribute>(?<name>[^\\s=]+)\\s*=\\s*(?:\"[^\"]*\"|'[^']*'))")]
    private static partial Regex Attributes();
}
