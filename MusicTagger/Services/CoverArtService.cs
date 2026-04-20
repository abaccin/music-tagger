using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MusicTagger.Services;

public class CoverArtService(TagService tagService)
{
    private const int MinimumSize = 500;
    private const int TargetSize = 500;
    private static readonly string[] CoverFileNames = ["folder.jpg", "cover.jpg", "album.jpg"];
    private static readonly string[] LocalArtPatterns = ["folder.*", "cover.*", "album.*", "front.*"];

    public int MinimumDimension { get; set; } = MinimumSize;

    public (byte[] data, string mimeType)? FindLocalCoverArt(string folderPath)
    {
        foreach (var pattern in LocalArtPatterns)
        {
            var files = Directory.GetFiles(folderPath, pattern);
            foreach (var file in files)
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is ".jpg" or ".jpeg" or ".png")
                {
                    var data = File.ReadAllBytes(file);
                    if (ValidateImageSize(data, out _, out _))
                    {
                        var mimeType = ext == ".png" ? "image/png" : "image/jpeg";
                        return (data, mimeType);
                    }
                }
            }
        }
        return null;
    }

    public bool ValidateImageSize(byte[] imageData, out int width, out int height)
    {
        try
        {
            using var ms = new MemoryStream(imageData);
            using var image = Image.FromStream(ms);
            width = image.Width;
            height = image.Height;
            return width >= MinimumDimension && height >= MinimumDimension;
        }
        catch
        {
            width = 0;
            height = 0;
            return false;
        }
    }

    public void EmbedArtInFolder(string folderPath, byte[] imageData, string mimeType, bool recursive = false)
    {
        var audioFiles = tagService.GetAudioFiles(folderPath, recursive);
        foreach (var file in audioFiles)
        {
            tagService.SetEmbeddedArt(file, imageData, mimeType);
        }
    }

    public void SaveCoverArtFiles(string folderPath, byte[] imageData)
    {
        foreach (var fileName in CoverFileNames)
        {
            var filePath = Path.Combine(folderPath, fileName);
            File.WriteAllBytes(filePath, imageData);
        }
    }

    public byte[]? ExtractCoverArt(string filePath, out string? mimeType)
    {
        return tagService.GetEmbeddedArt(filePath, out mimeType);
    }

    public void ProcessCoverArt(string folderPath, byte[] imageData, string mimeType, bool recursive = false)
    {
        if (!ValidateImageSize(imageData, out var width, out var height))
        {
            throw new InvalidOperationException(
                $"Image size {width}x{height} is below minimum {MinimumDimension}x{MinimumDimension}");
        }

        // Resize to target size (500px max) keeping aspect ratio, then convert to JPEG
        var jpegData = ResizeAndConvertToJpeg(imageData, TargetSize);

        // Embed in all audio files
        EmbedArtInFolder(folderPath, jpegData, "image/jpeg", recursive);

        // Save as folder.jpg, cover.jpg, album.jpg
        SaveCoverArtFiles(folderPath, jpegData);
    }

    private static byte[] ResizeAndConvertToJpeg(byte[] imageData, int maxSize)
    {
        using var inputStream = new MemoryStream(imageData);
        using var original = Image.FromStream(inputStream);

        // Calculate new dimensions keeping aspect ratio
        int newWidth, newHeight;
        if (original.Width > original.Height)
        {
            newWidth = maxSize;
            newHeight = (int)((float)original.Height / original.Width * maxSize);
        }
        else
        {
            newHeight = maxSize;
            newWidth = (int)((float)original.Width / original.Height * maxSize);
        }

        // If image is already smaller than target, just convert to JPEG
        if (original.Width <= maxSize && original.Height <= maxSize)
        {
            newWidth = original.Width;
            newHeight = original.Height;
        }

        using var resized = new Bitmap(newWidth, newHeight);
        using (var graphics = Graphics.FromImage(resized))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.DrawImage(original, 0, 0, newWidth, newHeight);
        }

        // Save as JPEG with good quality
        using var outputStream = new MemoryStream();
        var jpegEncoder = GetEncoder(ImageFormat.Jpeg);
        var encoderParams = new EncoderParameters(1);
        encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 90L);
        resized.Save(outputStream, jpegEncoder, encoderParams);
        return outputStream.ToArray();
    }

    private static ImageCodecInfo GetEncoder(ImageFormat format)
    {
        return ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == format.Guid);
    }
}
