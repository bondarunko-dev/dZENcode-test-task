using System.Security.Cryptography;
using Comments.Application.Abstractions.Security;
using SkiaSharp;

namespace Comments.Infrastructure.Security.Captcha;

public sealed class CaptchaImageGenerator
    : ICaptchaImageGenerator
{
    private const int Width = 240;
    private const int Height = 80;

    public byte[] Generate(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        using var bitmap = new SKBitmap(Width, Height);
        using var canvas = new SKCanvas(bitmap);

        canvas.Clear(new SKColor(245, 247, 250));

        DrawBackgroundNoise(canvas);

        var fontPath = OperatingSystem.IsWindows()
            ? Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.Fonts),
                "arialbd.ttf")
            : "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf";

        using var typeface = SKTypeface.FromFile(fontPath)
            ?? throw new InvalidOperationException(
                "CAPTCHA font could not be loaded.");

        using var font = new SKFont(typeface, 36);

        using var textPaint = new SKPaint
        {
            IsAntialias = true
        };

        for (var index = 0; index < code.Length; index++)
        {
            var x = 14f + index * 36f;
            var y = RandomNumberGenerator.GetInt32(49, 62);
            var rotation = RandomNumberGenerator.GetInt32(-18, 19);

            textPaint.Color = new SKColor(
                (byte)RandomNumberGenerator.GetInt32(20, 100),
                (byte)RandomNumberGenerator.GetInt32(20, 100),
                (byte)RandomNumberGenerator.GetInt32(20, 100));

            canvas.Save();
            canvas.Translate(x, y);
            canvas.RotateDegrees(rotation);

            canvas.DrawText(
                code[index].ToString(),
                0,
                0,
                SKTextAlign.Left,
                font,
                textPaint);

            canvas.Restore();
        }

        DrawForegroundNoise(canvas);

        canvas.Flush();

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(
            SKEncodedImageFormat.Png,
            100);

        return data.ToArray();
    }

    private static void DrawBackgroundNoise(SKCanvas canvas)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        for (var index = 0; index < 160; index++)
        {
            paint.Color = new SKColor(
                (byte)RandomNumberGenerator.GetInt32(140, 230),
                (byte)RandomNumberGenerator.GetInt32(140, 230),
                (byte)RandomNumberGenerator.GetInt32(140, 230));

            canvas.DrawCircle(
                RandomNumberGenerator.GetInt32(Width),
                RandomNumberGenerator.GetInt32(Height),
                RandomNumberGenerator.GetInt32(1, 3),
                paint);
        }
    }

    private static void DrawForegroundNoise(SKCanvas canvas)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = new SKColor(90, 110, 130, 100)
        };

        for (var index = 0; index < 5; index++)
        {
            canvas.DrawLine(
                0,
                RandomNumberGenerator.GetInt32(Height),
                Width,
                RandomNumberGenerator.GetInt32(Height),
                paint);
        }
    }
}
