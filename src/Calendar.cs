using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Jugendhaus {
    internal sealed class Event {
        public int Id;
        public string Title, Description, Url, Image, Target;
        public string[] Persons;
        public string[] PersonColors;
        public DateTime Start, End; // Wall-clock times in Europe/Berlin; End is exclusive.
        public bool AllDay, Highlight;

        public string DateLabel() {
            var last = AllDay ? End.AddTicks(-1) : End;
            var culture = CultureInfo.GetCultureInfo("de-DE");
            return Start.ToString("d. MMMM yyyy", culture) +
                (Start.Date == last.Date ? "" : " – " + last.ToString("d. MMMM yyyy", culture));
        }

        public string TimeLabel() => AllDay ? "Ganztägig" :
            "von " + Start.ToString("HH:mm") + " bis " + End.ToString("HH:mm") + " Uhr";
    }

    internal static class Calendar {
        internal static readonly TimeZoneInfo Berlin = FindBerlin();
        private static TimeZoneInfo FindBerlin() {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time"); }
        }

        internal static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Berlin);

        private static DateTime ReadDate(string value, bool allDay) {
            var utc = value.EndsWith("Z", StringComparison.Ordinal);
            var parsed = DateTime.ParseExact(value.TrimEnd('Z'), allDay ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss",
                CultureInfo.InvariantCulture, DateTimeStyles.None);
            return utc ? TimeZoneInfo.ConvertTimeFromUtc(parsed, Berlin) : parsed;
        }

        private static string Plain(string value) {
            var clean = new StringBuilder();
            for (int i = 0; i < value.Length; ++i) {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length) {
                    c = value[++i];
                    if (c == 'n' || c == 'N') c = '\n';
                }
                clean.Append(c);
            }
            return clean.ToString().Trim();
        }

        public static List<Event> Parse(string source, DateTime now) {
            var lines = Regex.Replace(source.Replace("\r\n", "\n"), "\n[ \\t]", "").Trim().Split('\n');
            if (lines.First() != "BEGIN:VCALENDAR" || lines.Last() != "END:VCALENDAR")
                throw new FormatException("Der Kalender ist unvollständig.");
            var events = new List<Event>();
            Dictionary<string, string> fields = null;
            bool allDay = false;
            foreach (var line in lines) {
                if (line == "BEGIN:VEVENT") {
                    fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    allDay = false;
                } else if (line == "END:VEVENT" && fields != null) {
                    string Get(string key) => fields.TryGetValue(key, out var value) ? value : "";
                    if (Get("STATUS") != "CANCELLED" && Get("SUMMARY").Length > 0) {
                        var start = ReadDate(Get("DTSTART"), allDay);
                        var end = Get("DTEND").Length == 0 ? (allDay ? start.AddDays(1) : start) : ReadDate(Get("DTEND"), allDay);
                        if (end > now) {
                            var id = Regex.Match(Get("UID"), @"^event-(\d+)@hochstaett\.majo\.de$");
                            int.TryParse(id.Groups[1].Value, out var numericId);
                            string url = Get("URL");
                            string desc = Plain(Get("DESCRIPTION"));
                            if (url.Length > 0 && desc.EndsWith(url, StringComparison.Ordinal))
                                desc = desc.Substring(0, desc.Length - url.Length);
                            events.Add(new Event { Id = numericId, Title = Plain(Get("SUMMARY")), Url = url,
                                Description = Regex.Replace(desc.Trim(), @"\s+", " "), AllDay = allDay, Start = start, End = end });
                        }
                    }
                    fields = null;
                } else if (fields != null) {
                    var i = line.IndexOf(':');
                    if (i <= 0) continue;
                    var field = line.Substring(0, i);
                    var name = field.Split(';')[0];
                    fields[name] = line.Substring(i + 1);
                    if (name == "DTSTART") allDay = field.Contains("VALUE=DATE;") || field.EndsWith("VALUE=DATE");
                }
            }
            return events.OrderBy(e => e.Start).ToList();
        }
    }
}
