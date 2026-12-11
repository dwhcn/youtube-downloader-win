using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace YouTubeDownloader
{
    internal static class VideoDescription
    {
        internal static void Save(string path, string metadataJson)
        {
            if (File.Exists(path)) return;
            if (string.IsNullOrWhiteSpace(metadataJson)) throw new InvalidDataException("未收到视频的简介信息。");
            var fields = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(metadataJson);
            if (fields == null) throw new InvalidDataException("无法读取视频的简介信息。");

            string author = FirstValue(fields, "channel", "uploader", "uploader_id") ?? "未提供";
            string date = "未提供";
            foreach (string key in new[] { "upload_date", "release_date" })
            {
                DateTime day;
                if (DateTime.TryParseExact(FirstValue(fields, key), "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out day))
                {
                    date = day.ToString("yyyy年M月d日", CultureInfo.InvariantCulture);
                    break;
                }
            }

            string description;
            fields.TryGetValue("description", out description);
            description = (description ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
            string text = string.Join(Environment.NewLine, "原作者：", author, "发布时间：", date, "原视频简介：", description);

            string temporary = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporary, text, Encoding.UTF8);
                File.Move(temporary, path);
            }
            catch (IOException)
            {
                if (!File.Exists(path)) throw;
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private static string FirstValue(Dictionary<string, string> fields, params string[] keys)
        {
            foreach (string key in keys)
            {
                string value;
                if (fields.TryGetValue(key, out value) && !string.IsNullOrWhiteSpace(value)) return value;
            }
            return null;
        }
    }
}
