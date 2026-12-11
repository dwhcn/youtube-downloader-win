using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace YouTubeDownloader
{
    internal static class CoverImage
    {
        internal static string Save(string mediaPath, string sourcePath, string ffmpeg)
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
            {
                var existing = new[] { ".png", ".jpg" }.Select(ext => Path.ChangeExtension(mediaPath, ext)).FirstOrDefault(File.Exists);
                if (existing != null) Validate(existing, Path.GetExtension(existing));
                return existing;
            }

            mediaPath = Path.GetFullPath(mediaPath);
            sourcePath = Path.GetFullPath(sourcePath);
            if (string.Equals(sourcePath, mediaPath, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(sourcePath, Path.ChangeExtension(mediaPath, Path.GetExtension(sourcePath)), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("封面与媒体的文件名不匹配。");
            string extension = NativeExtension(sourcePath);
            string targetExtension = extension ?? ".png";
            string target = Path.ChangeExtension(mediaPath, targetExtension);
            bool samePath = string.Equals(sourcePath, target, StringComparison.OrdinalIgnoreCase);

            string temporary = null;
            try
            {
                if (!File.Exists(target) || (samePath && extension == null))
                {
                    string candidate = sourcePath;
                    if (extension == null)
                    {
                        temporary = Path.Combine(Path.GetDirectoryName(target), Guid.NewGuid().ToString("N") + ".png");
                        ConvertToPng(ffmpeg, sourcePath, temporary);
                        candidate = temporary;
                    }
                    Validate(candidate, targetExtension);
                    if (samePath)
                        File.Replace(candidate, target, null);
                    else
                    {
                        try
                        {
                            File.Move(candidate, target);
                            if (candidate == sourcePath) return target;
                        }
                        catch (IOException) { if (!File.Exists(target)) throw; }
                    }
                }

                Validate(target, targetExtension);
                if (!samePath) File.Delete(sourcePath);
                return target;
            }
            finally
            {
                if (temporary != null) File.Delete(temporary);
            }
        }

        // YouTube may serve WebP bytes from a URL ending in .jpg.
        private static string NativeExtension(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var reader = new BinaryReader(stream))
            {
                byte[] header = reader.ReadBytes(8);
                if (header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return ".png";
                if (header.Length >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255) return ".jpg";
                return null;
            }
        }

        private static void Validate(string path, string extension)
        {
            using (var stream = File.OpenRead(path))
            using (var image = Image.FromStream(stream, false, true))
            {
                var format = extension == ".png" ? ImageFormat.Png : ImageFormat.Jpeg;
                if (image.RawFormat.Guid != format.Guid)
                    throw new InvalidDataException("封面的文件内容与扩展名不符。");
            }
        }

        private static void ConvertToPng(string ffmpeg, string source, string output)
        {
            var args = new[] { "-nostdin", "-v", "error", "-xerror", "-n", "-i", source,
                "-map", "0:v:0", "-frames:v", "1", "-c:v", "png", "-f", "image2", "-update", "1", output };
            var info = new ProcessStartInfo {
                FileName = ffmpeg, Arguments = string.Join(" ", args.Select(Downloader.QuoteArgument)),
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
            };
            using (var process = Process.Start(info))
            {
                var errors = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(30000))
                {
                    process.Kill();
                    process.WaitForExit();
                    throw new IOException("封面转换超时。");
                }
                string error = errors.GetAwaiter().GetResult().Trim();
                if (process.ExitCode != 0) throw new InvalidDataException("封面转换失败。 " + error);
            }
        }
    }
}
