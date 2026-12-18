using System.Xml;

namespace Comments.Application.Security.Xhtml;

public static class XhtmlValidator
{
    public const int MaxTextLength = 10_000;
    public const int MaxDepth = 32;
    public const int MaxUrlLength = 2048;

    private static readonly HashSet<string> AllowedElements =
        new(StringComparer.Ordinal)
        {
            "a",
            "code",
            "i",
            "strong"
        };

    public static string? GetValidationError(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Comment text is required.";
        }

        if (text.Length > MaxTextLength)
        {
            return $"Comment text must not exceed {MaxTextLength} characters.";
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            ConformanceLevel = ConformanceLevel.Document,
            MaxCharactersInDocument = MaxTextLength + 100,
            MaxCharactersFromEntities = MaxTextLength,
            CheckCharacters = true,
            IgnoreComments = false,
            IgnoreProcessingInstructions = false,
            IgnoreWhitespace = false
        };

        var document = $"<root>{text}</root>";

        try
        {
            using var input = new StringReader(document);
            using var reader = XmlReader.Create(input, settings);

            var anchorDepth = -1;
            var hasVisibleText = false;

            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                    {
                        if (reader.Depth == 0)
                        {
                            if (reader.Name != "root" ||
                                reader.HasAttributes)
                            {
                                return "Invalid XHTML fragment.";
                            }

                            break;
                        }

                        if (reader.Depth > MaxDepth)
                        {
                            return $"XHTML nesting must not exceed {MaxDepth} levels.";
                        }

                        if (reader.NamespaceURI.Length != 0 ||
                            reader.Prefix.Length != 0 ||
                            !AllowedElements.Contains(reader.Name))
                        {
                            return $"XHTML element '{reader.Name}' is not allowed.";
                        }

                        var elementName = reader.Name;
                        var isEmptyElement = reader.IsEmptyElement;
                        var hasHref = false;

                        if (elementName == "a" && anchorDepth >= 0)
                        {
                            return "Nested hyperlinks are not allowed.";
                        }

                        if (reader.MoveToFirstAttribute())
                        {
                            do
                            {
                                if (reader.NamespaceURI.Length != 0 ||
                                    reader.Prefix.Length != 0 ||
                                    elementName != "a" ||
                                    reader.Name is not ("href" or "title"))
                                {
                                    return $"XHTML attribute '{reader.Name}' is not allowed.";
                                }

                                if (reader.Name == "href")
                                {
                                    hasHref = true;

                                    if (!IsSafeUrl(reader.Value))
                                    {
                                        return "Hyperlinks must contain a valid HTTP or HTTPS URL.";
                                    }
                                }
                            }
                            while (reader.MoveToNextAttribute());

                            reader.MoveToElement();
                        }

                        if (elementName == "a")
                        {
                            if (!hasHref)
                            {
                                return "Hyperlinks must contain an href attribute.";
                            }

                            if (!isEmptyElement)
                            {
                                anchorDepth = reader.Depth;
                            }
                        }

                        break;
                    }

                    case XmlNodeType.EndElement:
                        if (reader.Name == "a" &&
                            reader.Depth == anchorDepth)
                        {
                            anchorDepth = -1;
                        }

                        break;

                    case XmlNodeType.Text:
                        if (!string.IsNullOrWhiteSpace(reader.Value))
                        {
                            hasVisibleText = true;
                        }

                        break;

                    case XmlNodeType.Whitespace:
                    case XmlNodeType.SignificantWhitespace:
                        break;

                    default:
                        return "Unsupported XHTML content.";
                }
            }

            if (!hasVisibleText)
            {
                return "Comment must contain visible text.";
            }

            return null;
        }
        catch (XmlException)
        {
            return "Comment contains invalid XHTML. Check tags and escaped characters.";
        }
    }

    private static bool IsSafeUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > MaxUrlLength ||
            value.Any(character =>
                char.IsControl(character) ||
                char.IsWhiteSpace(character) ||
                character == '\\'))
        {
            return false;
        }

        if (!value.StartsWith(
                "https://",
                StringComparison.OrdinalIgnoreCase) &&
            !value.StartsWith(
                "http://",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Uri.TryCreate(
                   value,
                   UriKind.Absolute,
                   out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp ||
                uri.Scheme == Uri.UriSchemeHttps) &&
               !string.IsNullOrWhiteSpace(uri.Host) &&
               string.IsNullOrEmpty(uri.UserInfo);
    }
}
