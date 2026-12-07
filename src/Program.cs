using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Net.Http;
using Newtonsoft.Json;

namespace Jugendhaus {
    internal static class Program {
        [STAThread]
        static void Main() {
            using (var mutex = new Mutex(true, @"Local\JugendhausHochstaett.EventWidget", out bool first)) {
                if (!first) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Widget());
            }
        }
    }

    internal sealed class Settings {
        public int? X, Y;
        public bool Locked = true;
        public bool SetBackground;
    }

    internal sealed class Widget : Form {
        private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JugendhausHochstaett", "EventWidget");
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "Jugendhaus Hochstaett Events";
        private readonly Settings settings;
        private readonly EventCard card = new EventCard();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip cardMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        private readonly Icon calendarIcon;
        private readonly DesktopVisibility desktopVisibility;
        private string feedError = "";
        private bool exitRequested;
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly System.Windows.Forms.Timer rotate = new System.Windows.Forms.Timer { Interval = 15000 };
        private readonly System.Windows.Forms.Timer reload = new System.Windows.Forms.Timer { Interval = 1800000 };
        private List<Event> events = new List<Event>();
        private Event current;
        private bool loading, offline, hasSnapshot;
        private Size cardSize;

        public Widget() {
            settings = Read<Settings>("position.json") ?? new Settings();
            Text = "Jugendhaus-Events · Zum Verschieben hier ziehen";
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            ControlBox = MaximizeBox = MinimizeBox = false;
            BackColor = Color.FromArgb(41, 37, 51);
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) cardSize = SizeForDpi(g.DpiX);
            SetFrame();
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(settings.X ?? area.Right - Width - 20, settings.Y ?? area.Bottom - Height - 20);
            FitToScreen();
            Controls.Add(card);
            card.LiftChanged += (_, __) => PositionCard();
            card.ActionClicked += async (_, __) => {
                if (current == null) await RefreshFeed();
                else if (current.End > Calendar.Now && Feed.Allowed(current.Url, "/event/")) {
                    try { Process.Start(new ProcessStartInfo(current.Url) { UseShellExecute = true }); }
                    catch (System.ComponentModel.Win32Exception ex) { MessageBox.Show(this, ex.Message, "Veranstaltung öffnen"); }
                }
            };
            ConfigureMenu(cardMenu, false);
            card.ContextMenuStrip = cardMenu;
            ConfigureMenu(trayMenu, true);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("kalender.ico"))
            using (var source = new Icon(stream)) calendarIcon = (Icon)source.Clone();
            Icon = calendarIcon;
            tray.Icon = calendarIcon;
            tray.Text = "Jugendhaus-Events";
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += (_, __) => ShowCard();
            tray.Visible = true;
            desktopVisibility = new DesktopVisibility(this);
            Shown += async (_, __) => await Start();
            rotate.Tick += (_, __) => Render(true);
            reload.Tick += async (_, __) => await RefreshFeed();
            Move += (_, __) => { if (!settings.Locked && Visible) { settings.X = Left; settings.Y = Top; } };
            ResizeEnd += (_, __) => SavePosition();
            FormClosing += (_, args) => {
                if (args.CloseReason == CloseReason.UserClosing && !exitRequested) {
                    args.Cancel = true;
                    return;
                }
                stop.Cancel();
                rotate.Stop();
                reload.Stop();
                SavePosition();
            };
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams {
            get {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x80; // WS_EX_TOOLWINDOW
                return parameters;
            }
        }

        private static Size SizeForDpi(float dpi) =>
            new Size((int)Math.Round(424 * dpi / 96d), (int)Math.Round(390 * dpi / 96d));

        protected override void WndProc(ref Message message) {
            const int WM_DPICHANGED = 0x02E0;
            base.WndProc(ref message);
            if (message.Msg == WM_DPICHANGED && settings != null) {
                cardSize = SizeForDpi((int)(message.WParam.ToInt64() & 0xffff));
                SetFrame();
            }
        }

        private void FitToScreen() {
            var a = Screen.FromRectangle(Bounds).WorkingArea;
            Left = Math.Max(a.Left, Math.Min(Left, a.Right - Width));
            Top = Math.Max(a.Top, Math.Min(Top, a.Bottom - Height));
        }

        private void SetFrame() {
            FormBorderStyle = settings.Locked ? FormBorderStyle.None : FormBorderStyle.FixedToolWindow;
            ClientSize = new Size(cardSize.Width, cardSize.Height + (int)Math.Round(5 * cardSize.Height / 390f));
            card.Size = cardSize;
            PositionCard();
        }

        private void PositionCard() {
            card.Top = ClientSize.Height - card.Height - card.Lift;
            var oldRegion = Region;
            if (settings.Locked) {
                using (var path = EventCard.Rounded(0, card.Top, card.Width, card.Height, 40f * card.Width / 424))
                    Region = new Region(path);
            } else Region = null;
            oldRegion?.Dispose();
        }

        private static T Read<T>(string name) where T : class {
            try { return JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(Folder, name))); }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException) { return null; }
        }

        private static void Save(string name, object value) {
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, name);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(value));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private void SavePosition() {
            settings.X = Left; settings.Y = Top;
            try { Save("position.json", settings); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private async Task Start() {
            if (!File.Exists(Path.Combine(Folder, "position.json"))) {
                try {
                    using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                        key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                } catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException) {
                    MessageBox.Show(this, "Windows erlaubt für dieses Konto keinen Autostarteintrag. Die Kachel kann manuell gestartet werden.", "Jugendhaus-Events");
                }
                SavePosition();
            }
            var cached = Read<List<Event>>("kalender.json");
            if (cached != null) { events = cached.Where(e => e != null).ToList(); hasSnapshot = true; }
            Render(false);
            rotate.Start();
            reload.Start();
            if (settings.SetBackground) ApplyBackground();
            await RefreshFeed();
        }

        private async Task RefreshFeed() {
            if (loading || stop.IsCancellationRequested) return;
            loading = true;
            Render(false);
            try {
                var updated = await Feed.Load(events, stop.Token);
                if (stop.IsCancellationRequested) return;
                events = updated; offline = false; hasSnapshot = true; feedError = "";
                try { Save("kalender.json", events); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            } catch (Exception ex) when (!stop.IsCancellationRequested) {
                offline = true;
                feedError = ex is OperationCanceledException ? "Die Website hat nicht rechtzeitig geantwortet." :
                    ex is HttpRequestException ? "Beim Abrufen von hochstaett.majo.de ist ein Verbindungsfehler aufgetreten. " + ex.GetBaseException().Message :
                    ex.GetBaseException().Message;
            }
            catch (Exception) when (stop.IsCancellationRequested) { return; }
            finally { loading = false; }
            if (!stop.IsCancellationRequested) Render(false);
        }

        private void Render(bool next) {
            var available = events.Where(e => e.End > Calendar.Now).ToList();
            int previousIndex = current == null ? -1 : available.FindIndex(e => e.Url == current.Url && e.Start == current.Start);
            int index = previousIndex < 0 ? 0 : (previousIndex + (next ? 1 : 0)) % available.Count;
            current = available.Count > 0 ? available[index] : null;
            string heading = loading ? "Kalender wird geladen …" : offline ? "Kalender gerade nicht erreichbar" :
                hasSnapshot ? "Keine Veranstaltungen angekündigt" : "Veranstaltungen werden geladen …";
            string body = loading ? "Termine vom Jugendhaus Hochstätt werden abgerufen." :
                offline ? "Der Abruf ist fehlgeschlagen. Du kannst es erneut versuchen. Technische Details stehen im Rechtsklickmenü." : hasSnapshot ? "Neue Termine erscheinen hier automatisch." : "";
            string button = current != null ? (Feed.Allowed(current.Url, "/event/") ? "→  Mehr erfahren" : "") :
                offline && !loading ? "Erneut versuchen" : "";
            card.Present(current, heading, body, offline && current != null ? "Offline · Gespeicherter Termin" : "", button);
        }

        private void ShowCard() {
            Show();
            WindowState = FormWindowState.Normal;
            FitToScreen();
            Activate();
            BringToFront();
        }

        private bool Autostart() {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key?.GetValue(RunName) as string == "\"" + Application.ExecutablePath + "\"";
        }

        private void ApplyBackground() {
            try { DesktopBackground.Ensure(Folder); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.Runtime.InteropServices.COMException || ex is System.Security.SecurityException) {
                tray.ShowBalloonTip(5000, "Hintergrund konnte nicht gesetzt werden", ex.Message, ToolTipIcon.Warning);
            }
        }

        private void ToggleBackground() {
            settings.SetBackground = !settings.SetBackground;
            try { Save("position.json", settings); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) {
                settings.SetBackground = !settings.SetBackground;
                MessageBox.Show(this, ex.Message, "Hintergrundeinstellung konnte nicht gespeichert werden");
                return;
            }
            if (settings.SetBackground) ApplyBackground();
        }

        private void ConfigureMenu(ContextMenuStrip menu, bool forTray) {
            if (forTray) menu.Items.Add("Kachel anzeigen", null, (_, __) => ShowCard());
            var fix = new ToolStripMenuItem("Position fixieren") { Checked = settings.Locked };
            fix.Click += (_, __) => { settings.Locked = !settings.Locked; SetFrame(); FitToScreen(); SavePosition(); };
            menu.Items.Add(fix);
            var startup = new ToolStripMenuItem("Bei Anmeldung starten");
            startup.Click += (_, __) => {
                try {
                    using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) {
                        if (startup.Checked) key.DeleteValue(RunName, false);
                        else key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                    }
                } catch (Exception ex) { MessageBox.Show("Autostart konnte nicht geändert werden.\n" + ex.Message, "Jugendhaus-Events"); }
            };
            menu.Items.Add(startup);
            var background = new ToolStripMenuItem("Setze Hintergrund");
            background.Click += (_, __) => ToggleBackground();
            menu.Items.Add(background);
            var update = menu.Items.Add("Jetzt aktualisieren", null, async (_, __) => await RefreshFeed());
            var details = menu.Items.Add("Fehlerdetails anzeigen", null, (_, __) => MessageBox.Show(this, feedError, "Kalenderabruf"));
            if (forTray) {
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Beenden", null, (_, __) => { exitRequested = true; Close(); });
            }
            menu.Opening += (_, __) => {
                fix.Checked = settings.Locked;
                background.Checked = settings.SetBackground;
                try { startup.Checked = Autostart(); startup.Enabled = true; }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException) {
                    startup.Enabled = false;
                }
                update.Enabled = !loading;
                details.Visible = offline;
            };
        }

        protected override void Dispose(bool disposing) {
            if (disposing && !IsDisposed) {
                desktopVisibility?.Dispose();
                tray.Visible = false;
                tray.Dispose();
                trayMenu.Dispose();
                cardMenu.Dispose();
                reload.Dispose();
                rotate.Dispose();
                calendarIcon?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
