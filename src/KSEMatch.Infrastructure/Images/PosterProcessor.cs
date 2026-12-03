using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using SkiaSharp;

namespace KSEMatch.Infrastructure.Images;

public sealed class PosterProcessor : IPosterProcessor, IDisposable
{
    private readonly SemaphoreSlim decoding = new(1, 1);
    public async Task<PosterResult> ProcessAsync(Stream input, CancellationToken ct = default)
    {
        using var bytes = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (bytes.Length + read > IPosterProcessor.MaximumUploadBytes) return new(null, "Choose an image up to 5 MB.");
            await bytes.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        if (bytes.Length == 0) return new(null, "The image file is empty.");
        await decoding.WaitAsync(ct);
        try
        {
            bytes.Position = 0;
            using var codec = SKCodec.Create(bytes);
            if (codec is null) return new(null, "This image could not be read. Choose a valid JPEG, PNG or WebP image.");
            if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
                return new(null, "Use a JPEG, PNG or WebP announcement image.");
            var info = codec.Info;
            if (codec.FrameCount > 1 || info.Width is <= 0 or > 12000 || info.Height is <= 0 or > 12000 || (long)info.Width * info.Height > 12000000)
                return new(null, "Choose a static image up to 12 megapixels.");
            ct.ThrowIfCancellationRequested();
            // Explicit RGBA bounds the decoded allocation to 48 MB. Only one decode
            // runs at a time; the new pixel-only image does not copy EXIF/XMP data.
            using var decoded = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(decoded.Info, decoded.GetPixels()) != SKCodecResult.Success)
                return new(null, "This image is incomplete or damaged. Choose another image.");
            var rotated = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            var orientedWidth = rotated ? info.Height : info.Width;
            var orientedHeight = rotated ? info.Width : info.Height;
            var scale = Math.Min(1d, 2400d / Math.Max(orientedWidth, orientedHeight));
            var width = Math.Max(1, (int)Math.Round(orientedWidth * scale));
            var height = Math.Max(1, (int)Math.Round(orientedHeight * scale));
            using var output = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(output))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Scale((float)width / orientedWidth, (float)height / orientedHeight);
                canvas.Concat(Orientation(codec.EncodedOrigin, info.Width, info.Height));
                using var raster = SKImage.FromBitmap(decoded);
                canvas.DrawImage(raster, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
            }
            ct.ThrowIfCancellationRequested();
            using var image = SKImage.FromBitmap(output);
            using var encoded = image.Encode(SKEncodedImageFormat.Webp, 85);
            if (encoded is null) return new(null, "This poster could not be processed. Choose another image.");
            if (encoded.Size > IPosterProcessor.MaximumStoredBytes) return new(null, "This poster is too detailed. Choose a smaller image.");
            return new(new(encoded.ToArray(), "image/webp", width, height));
        }
        finally { decoding.Release(); }
    }
    private static SKMatrix Orientation(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new(0, -1, height, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new(0, -1, height, -1, 0, width, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, width, 0, 0, 1),
        _ => SKMatrix.Identity
    };
    public void Dispose() => decoding.Dispose();
}
