using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.Common.Exceptions;
using Comments.Application.Security.Xhtml;

namespace Comments.UnitTests.Application.Security;

public sealed class XhtmlValidatorTests
{
    [Theory]
    [InlineData("Hello world")]
    [InlineData("First line\nSecond line")]
    [InlineData("<strong>Hello</strong>")]
    [InlineData("<i>Hello</i>")]
    [InlineData("<code>var x = 10;</code>")]
    [InlineData("<i><strong>Hello</strong></i>")]
    [InlineData("Hello <strong>world</strong>!")]
    [InlineData("<a href=\"https://example.com\">Link</a>")]
    [InlineData("<a href=\"http://example.com\" title=\"Example\">Link</a>")]
    [InlineData("<a href=\"https://example.com?a=1&amp;b=2\">Link</a>")]
    [InlineData("Tom &amp; Jerry")]
    [InlineData("5 &lt; 10")]
    [InlineData("10 > 5")]
    [InlineData("<code>List&lt;string&gt;</code>")]
    [InlineData("&lt;script&gt;alert(1)&lt;/script&gt;")]
    [InlineData("&#65;&#66;&#67;")]
    [InlineData("<strong>First</strong><i>Second</i>")]
    [InlineData("<a href=\"HTTPS://example.com\">Link</a>")]
    public void GetValidationError_ValidXhtml_ReturnsNull(
        string text)
    {
        var error = XhtmlValidator.GetValidationError(text);

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<strong></strong>")]
    [InlineData("<i> </i>")]
    [InlineData("<strong>Hello")]
    [InlineData("<i><strong>Hello</i></strong>")]
    [InlineData("<STRONG>Hello</STRONG>")]
    [InlineData("<b>Hello</b>")]
    [InlineData("<div>Hello</div>")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=\"x\" onerror=\"alert(1)\" />")]
    [InlineData("<iframe src=\"https://example.com\" />")]
    [InlineData("<svg><script>alert(1)</script></svg>")]
    [InlineData("<strong onclick=\"alert(1)\">Text</strong>")]
    [InlineData("<i style=\"color:red\">Text</i>")]
    [InlineData("<code class=\"test\">Text</code>")]
    [InlineData("<a>Link</a>")]
    [InlineData("<a href=\"\">Link</a>")]
    [InlineData("<a href=\"javascript:alert(1)\">Link</a>")]
    [InlineData("<a href=\"JaVaScRiPt:alert(1)\">Link</a>")]
    [InlineData("<a href=\"java&#x73;cript:alert(1)\">Link</a>")]
    [InlineData("<a href=\"java&#x09;script:alert(1)\">Link</a>")]
    [InlineData("<a href=\"data:text/html,test\">Link</a>")]
    [InlineData("<a href=\"file:///etc/passwd\">Link</a>")]
    [InlineData("<a href=\"//example.com\">Link</a>")]
    [InlineData("<a href=\"/relative\">Link</a>")]
    [InlineData("<a href=\"https://user@example.com\">Link</a>")]
    [InlineData("<a href=\"https://example.com\" target=\"_blank\">Link</a>")]
    [InlineData("<a href=\"https://example.com\" onclick=\"alert(1)\">Link</a>")]
    [InlineData("<a href=\"https://example.com\" href=\"https://other.com\">Link</a>")]
    [InlineData("<strong xmlns=\"urn:test\">Text</strong>")]
    [InlineData("<strong xmlns=\"\">Text</strong>")]
    [InlineData("<x:strong xmlns:x=\"urn:test\">Text</x:strong>")]
    [InlineData("<a xmlns:x=\"urn:test\" x:href=\"https://example.com\">Link</a>")]
    [InlineData("<a href=\"https://example.com\"><a href=\"https://other.com\">Link</a></a>")]
    [InlineData("<!-- hidden -->Text")]
    [InlineData("<![CDATA[Text]]>")]
    [InlineData("<?test value?>Text")]
    [InlineData("<!DOCTYPE root>Text")]
    [InlineData("<!DOCTYPE root [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]>&xxe;")]
    [InlineData("</root><root>Text")]
    [InlineData("Tom & Jerry")]
    [InlineData("5 < 10")]
    [InlineData("&nbsp;")]
    [InlineData("&#0;")]
    public void GetValidationError_InvalidXhtml_ReturnsError(
        string? text)
    {
        var error = XhtmlValidator.GetValidationError(text);

        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void GetValidationError_MaximumDepth_ReturnsNull()
    {
        var text = CreateNestedText(XhtmlValidator.MaxDepth);

        Assert.Null(XhtmlValidator.GetValidationError(text));
    }

    [Fact]
    public void GetValidationError_ExcessiveDepth_ReturnsError()
    {
        var text = CreateNestedText(XhtmlValidator.MaxDepth + 1);

        Assert.NotNull(XhtmlValidator.GetValidationError(text));
    }

    [Fact]
    public void GetValidationError_MaximumLength_ReturnsNull()
    {
        var text = new string('a', XhtmlValidator.MaxTextLength);

        Assert.Null(XhtmlValidator.GetValidationError(text));
    }

    [Fact]
    public void GetValidationError_ExcessiveLength_ReturnsError()
    {
        var text = new string('a', XhtmlValidator.MaxTextLength + 1);

        Assert.NotNull(XhtmlValidator.GetValidationError(text));
    }

    [Fact]
    public void GetValidationError_ExcessiveUrlLength_ReturnsError()
    {
        var url = "https://example.com/" +
                  new string('a', XhtmlValidator.MaxUrlLength);

        var text = $"<a href=\"{url}\">Link</a>";

        Assert.NotNull(XhtmlValidator.GetValidationError(text));
    }

    [Fact]
    public void CreateCommentValidator_InvalidXhtml_RejectsCommand()
    {
        var validator = new CreateCommentValidator();

        var command = new CreateCommentCommand(
            "TestUser",
            "test@example.com",
            null,
            "<script>alert(1)</script>");

        var exception = Assert.Throws<ValidationException>(
            () => validator.Validate(command));

        Assert.True(exception.Errors.ContainsKey("text"));
    }

    [Fact]
    public void CreateCommentValidator_ValidXhtml_AcceptsCommand()
    {
        var validator = new CreateCommentValidator();

        var command = new CreateCommentCommand(
            "TestUser",
            "test@example.com",
            null,
            "<strong>Valid comment</strong>");

        validator.Validate(command);
    }

    private static string CreateNestedText(int depth)
    {
        return string.Concat(
                   Enumerable.Repeat("<strong>", depth)) +
               "Text" +
               string.Concat(
                   Enumerable.Repeat("</strong>", depth));
    }
}
