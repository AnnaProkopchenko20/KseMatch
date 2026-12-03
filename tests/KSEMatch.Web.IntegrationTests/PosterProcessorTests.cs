using KSEMatch.Application.Services;
using KSEMatch.Infrastructure.Images;
using SkiaSharp;

namespace KSEMatch.Web.IntegrationTests;

public sealed class PosterProcessorTests
{
    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task SupportedContentIsReencodedAndResized(SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(2500, 100);
        using var image = SKImage.FromBitmap(bitmap);
        using var source = image.Encode(format, 90);
        using var input = new MemoryStream(source.ToArray());
        using var processor = new PosterProcessor();
        var result = await processor.ProcessAsync(input);
        Assert.Null(result.Error); var poster = Assert.IsType<KSEMatch.Application.Models.ProcessedPoster>(result.Poster);
        Assert.Equal("image/webp", poster.ContentType); Assert.Equal(2400, poster.Width);
        Assert.True(poster.Content.Length <= IPosterProcessor.MaximumStoredBytes);
        using var decoded = SKBitmap.Decode(poster.Content);
        Assert.Equal(2400, decoded.Width); Assert.Equal(96, decoded.Height);
    }

    [Fact]
    public async Task OversizedEmptyAndCorruptFilesAreRejected()
    {
        using var processor = new PosterProcessor();
        foreach (var data in new byte[][] { [], [1, 2, 3], new byte[IPosterProcessor.MaximumUploadBytes + 1] })
        {
            using var stream = new MemoryStream(data);
            Assert.Null((await processor.ProcessAsync(stream)).Poster);
        }
    }

    [Fact]
    public async Task HugeDimensionsAndGifAreRejectedBeforeFullDecoding()
    {
        using var processor = new PosterProcessor();
        using var bitmap = new SKBitmap(4000, 3001); using var image = SKImage.FromBitmap(bitmap);
        using var source = image.Encode(SKEncodedImageFormat.Png, 100);
        using var input = new MemoryStream(source.ToArray());
        Assert.Contains("12 megapixels", (await processor.ProcessAsync(input)).Error!);
        using var gif = new MemoryStream(Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7"));
        Assert.Null((await processor.ProcessAsync(gif)).Poster);
    }

    [Fact]
    public async Task ExifRotationIsAppliedAndPrivateMetadataIsNotCopied()
    {
        using var bitmap = new SKBitmap(40, 20);
        bitmap.Erase(SKColors.Blue);
        using var image = SKImage.FromBitmap(bitmap); using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        using var exif = new MemoryStream();
        using (var writer = new BinaryWriter(exif, System.Text.Encoding.ASCII, true))
        {
            writer.Write("Exif\0\0"u8); writer.Write("II"u8); writer.Write((ushort)42); writer.Write(8u); writer.Write((ushort)2);
            writer.Write((ushort)0x112); writer.Write((ushort)3); writer.Write(1u); writer.Write((ushort)6); writer.Write((ushort)0);
            var name = "Private identity\0"u8.ToArray();
            writer.Write((ushort)0x13b); writer.Write((ushort)2); writer.Write((uint)name.Length); writer.Write(38u);
            writer.Write(0u); writer.Write(name);
        }
        using var input = new MemoryStream();
        var data = jpeg.ToArray(); input.Write(data, 0, 2);
        input.WriteByte(0xff); input.WriteByte(0xe1); var size = (int)exif.Length + 2;
        input.WriteByte((byte)(size >> 8)); input.WriteByte((byte)size); input.Write(exif.ToArray()); input.Write(data, 2, data.Length - 2);
        input.Position = 0; using var processor = new PosterProcessor();
        var poster = (await processor.ProcessAsync(input)).Poster!;
        Assert.NotNull(poster); Assert.Equal(20, poster.Width); Assert.Equal(40, poster.Height);
        var chunks = new List<string>();
        for (var i = 12; i + 8 <= poster.Content.Length;)
        {
            chunks.Add(System.Text.Encoding.ASCII.GetString(poster.Content, i, 4));
            var length = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(poster.Content.AsSpan(i + 4, 4));
            i += 8 + length + (length % 2);
        }
        Assert.DoesNotContain("EXIF", chunks); Assert.DoesNotContain("XMP ", chunks);
    }
}
