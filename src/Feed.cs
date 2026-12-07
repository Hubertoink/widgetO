using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Jugendhaus {
    internal static class Feed {
        private const string Origin = "https://hochstaett.majo.de";
        private const string Api = Origin + "/wp-json/okja-events/v1/";
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        });

        internal static bool Allowed(string value, string path) =>
            Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host == "hochstaett.majo.de"
            && u.IsDefaultPort && u.UserInfo.Length == 0 && u.AbsolutePath.StartsWith(path, StringComparison.Ordinal);

        private static async Task<byte[]> Download(string url, int limit, CancellationToken token) {
            if (!Allowed(url, "/")) throw new InvalidDataException("Unzulässige Adresse.");
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                deadline.CancelAfter(TimeSpan.FromSeconds(15));
                using (var r = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false)) {
                    r.EnsureSuccessStatusCode();
                    if (r.Content.Headers.ContentLength > limit) throw new InvalidDataException("Datei zu groß.");
                    using (var input = await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var output = new MemoryStream()) {
                        var buffer = new byte[16384];
                        int n;
                        while ((n = await input.ReadAsync(buffer, 0, buffer.Length, deadline.Token).ConfigureAwait(false)) > 0) {
                            if (output.Length + n > limit) throw new InvalidDataException("Datei zu groß.");
                            output.Write(buffer, 0, n);
                        }
                        return output.ToArray();
                    }
                }
            }
        }

        private static async Task<JObject> Json(string url, CancellationToken token) =>
            JObject.Parse(Encoding.UTF8.GetString(await Download(url, 1024 * 1024, token).ConfigureAwait(false)));

        private static string Thumbnail(byte[] data) {
            // Use GDI+ only for JPEG/PNG. Read the dimensions before allocating the scaled bitmap.
            bool jpeg = data.Length >= 3 && data[0] == 255 && data[1] == 216 && data[2] == 255;
            bool png = data.Length >= 8 && data.Take(8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10});
            if (!jpeg && !png) return null;
            using (var input = new MemoryStream(data))
            using (var img = Image.FromStream(input, false, false)) {
                if ((long)img.Width * img.Height > 16000000 || img.Width > 8192 || img.Height > 8192) return null;
                double ratio = Math.Min(1, 800d / Math.Max(img.Width, img.Height));
                using (var bmp = new Bitmap(Math.Max(1, (int)(img.Width * ratio)), Math.Max(1, (int)(img.Height * ratio))))
                using (var g = Graphics.FromImage(bmp))
                using (var output = new MemoryStream()) {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, 0, 0, bmp.Width, bmp.Height);
                    bmp.Save(output, ImageFormat.Jpeg);
                    return "data:image/jpeg;base64," + Convert.ToBase64String(output.ToArray());
                }
            }
        }

        public static async Task<List<Event>> Load(List<Event> previous, CancellationToken token) {
            var bytes = await Download(Origin + "/okja-events.ics/", 2 * 1024 * 1024, token).ConfigureAwait(false);
            var events = Calendar.Parse(Encoding.UTF8.GetString(bytes), Calendar.Now);
            foreach (var e in events) {
                var old = previous.FirstOrDefault(x => x.Url == e.Url && x.Id == e.Id);
                if (old == null) continue;
                e.Image = old.Image; e.Target = old.Target; e.Persons = old.Persons; e.Highlight = old.Highlight;
                e.PersonColors = old.PersonColors;
            }
            foreach (var month in events.Where(e => e.Id > 0).GroupBy(e => new { e.Start.Year, e.Start.Month })) {
                try {
                    var data = await Json(Api + "calendar-events?year=" + month.Key.Year + "&month=" + month.Key.Month, token).ConfigureAwait(false);
                    var flags = (data["events"] as JArray)?.Where(x => (string)x["postType"] == "event")
                        .ToLookup(x => (int?)x["id"]);
                    if (flags != null)
                        foreach (var e in month) e.Highlight = (bool?)flags[e.Id].FirstOrDefault()?["highlighted"] ?? false;
                } catch (Exception) when (!token.IsCancellationRequested) { /* optional card details */ }
            }
            foreach (var e in events.Where(x => x.Id > 0)) {
                token.ThrowIfCancellationRequested();
                try {
                    var detail = await Json(Api + "calendar-event-details?postType=event&id=" + e.Id, token).ConfigureAwait(false);
                    var people = (detail["persons"] as JArray)?.Where(p => !string.IsNullOrWhiteSpace((string)p["name"])).ToArray();
                    e.Persons = people?.Select(p => (string)p["name"]).ToArray();
                    e.PersonColors = people?.Select(p => (string)p["color"]).ToArray();
                    e.Target = (string)detail["target"];
                    string excerpt = WebUtility.HtmlDecode((string)detail["excerpt"]);
                    if (!string.IsNullOrWhiteSpace(excerpt)) e.Description = excerpt;
                    string imageUrl = (string)detail["image"];
                    e.Image = Allowed(imageUrl, "/wp-content/uploads/") ?
                        Thumbnail(await Download(imageUrl, 4 * 1024 * 1024, token).ConfigureAwait(false)) : null;
                } catch (Exception) when (!token.IsCancellationRequested) { /* retain cached image if unavailable */ }
            }
            return events;
        }
    }
}
