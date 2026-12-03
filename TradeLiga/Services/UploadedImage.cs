using SkiaSharp;

namespace TradeLiga.Services;

public sealed class UploadedImage : IDisposable
{
    public const int MaxBytes = 5 * 1024 * 1024;
    private readonly SKBitmap source;
    private readonly SKEncodedOrigin origin;

    private UploadedImage(SKBitmap source, SKEncodedOrigin origin)
    {
        this.source = source;
        this.origin = origin;
    }

    public static UploadedImage Read(IFormFile file)
    {
        if (file.Length is 0 or > MaxBytes)
            throw new InvalidDataException("Выберите непустые файлы размером до 5 МБ каждый.");
        using var stream = file.OpenReadStream();
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            throw new InvalidDataException("Допустимы только изображения JPEG, PNG и WebP.");
        var info = codec.Info;
        if (info.Width < 1 || info.Height < 1 || info.Width > 10000 || info.Height > 10000 ||
            (long)info.Width * info.Height > 20000000)
            throw new InvalidDataException("Изображение слишком большое: до 20 мегапикселей и до 10 000 пикселей по стороне.");

        var raster = new SKBitmap(info.Width, info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            if (codec.GetPixels(raster.Info, raster.GetPixels()) != SKCodecResult.Success)
                throw new InvalidDataException("Изображение повреждено. Выберите другой файл.");
            return new UploadedImage(raster, codec.EncodedOrigin);
        }
        catch
        {
            raster.Dispose();
            throw;
        }
    }

    public void Dispose() => source.Dispose();

    public byte[] EncodeJpeg(int maxSide)
    {
        bool rotated = (int)origin >= 5;
        int w = rotated ? source.Height : source.Width, h = rotated ? source.Width : source.Height;
        var scale = Math.Min(1d, (double)maxSide / Math.Max(w, h));
        using var bitmap = new SKBitmap(Math.Max(1, (int)Math.Round(w * scale)), Math.Max(1, (int)Math.Round(h * scale)));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.Translate(bitmap.Width / 2f, bitmap.Height / 2f);
        canvas.Scale((float)scale);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.RotateDegrees(-90); break;
        }
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, -source.Width / 2f, -source.Height / 2f, new SKSamplingOptions(SKFilterMode.Linear));
        using var output = bitmap.Encode(SKEncodedImageFormat.Jpeg, 85);
        return output.ToArray();
    }
}
