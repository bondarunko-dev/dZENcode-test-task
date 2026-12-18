namespace Comments.Application.Abstractions.Security;

public interface ICaptchaImageGenerator
{
    byte[] Generate(string code);
}
