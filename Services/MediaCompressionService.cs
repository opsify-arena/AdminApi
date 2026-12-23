using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using System.Threading;

namespace AdminApi.Services;

public class MediaCompressionService
{
    public async Task<byte[]> CompressImageAsync(
        byte[] originalBytes,
        string extension,
        int quality,
        CancellationToken cancellationToken = default)
    {
        // JPEG optimization
        if (extension is ".jpg" or ".jpeg")
        {
            //using var image = await Image.LoadAsync(
            //    originalBytes, cancellationToken);

            await using var inputStream =
    new MemoryStream(originalBytes, writable: false);

            using var image = await Image.LoadAsync(
                                inputStream,
                                CancellationToken.None);

            using var output = new MemoryStream();

            await image.SaveAsJpegAsync(
                output,
                new JpegEncoder
                {
                    Quality = Math.Clamp(quality, 70, 100)
                },
                cancellationToken);

            var compressed = output.ToArray();

            // Do not replace with a larger file.
            return compressed.Length < originalBytes.Length
                ? compressed
                : originalBytes;
        }

        // Preserve other formats until a format-specific,
        // animation-safe encoder is configured.
        return originalBytes;
    }

    public static double GetCompressionPercentage(
        long original,
        long compressed)
    {
        if (original <= 0)
            return 0;

        return Math.Round(
            (original - compressed) * 100.0 / original,
            2);
    }
}