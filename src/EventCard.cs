using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Jugendhaus {
    internal sealed class EventCard : UserControl {
        private readonly PillButton action;
        private readonly Timer animation = new Timer { Interval = 16 };
        private readonly Stopwatch animationClock = new Stopwatch();
        private float hover, hoverFrom, hoverTarget;
        private Bitmap content;
        private readonly Bitmap logo;
        private readonly CardFont regular = new CardFont("Poppins-Regular.ttf", FontStyle.Regular);
        private readonly CardFont medium = new CardFont("Poppins-SemiBold.ttf", FontStyle.Bold);
        private readonly CardFont heavy = new CardFont("Poppins-ExtraBold.ttf", FontStyle.Bold);
        private Bitmap photo;
        private string imageData, title = "Veranstaltungen werden geladen …", detail = "", notice = "";
        private Event item;
        internal event EventHandler ActionClicked;

        public EventCard() {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(41, 37, 51);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("jugendhaus.png"))
            using (var image = Image.FromStream(stream)) logo = new Bitmap(image);
            action = new PillButton(this) { Visible = false, Cursor = Cursors.Hand };
            action.Click += (_, __) => ActionClicked?.Invoke(this, EventArgs.Empty);
            action.MouseEnter += (_, __) => UpdateHover();
            action.MouseLeave += (_, __) => UpdateHover();
            MouseEnter += (_, __) => UpdateHover();
            MouseLeave += (_, __) => UpdateHover();
            animation.Tick += (_, __) => {
                UpdateHover();
                if (hover == hoverTarget) {
                    if (hover == 0) animation.Stop();
                    return;
                }
                float t = Math.Min(1f, (float)animationClock.Elapsed.TotalMilliseconds / 300f);
                hover = hoverFrom + (hoverTarget - hoverFrom) * t * t * (3 - 2 * t);
                PositionButton();
                Invalidate(true);
                if (t >= 1) {
                    hover = hoverTarget;
                    if (hover == 0) animation.Stop();
                    else animation.Interval = 80;
                }
            };
            Controls.Add(action);
            AccessibleRole = AccessibleRole.Pane;
            AccessibleName = title;
        }

        public void Present(Event value, string heading, string body, string status, string button) {
            item = value;
            title = value?.Title ?? heading;
            detail = value?.Description ?? body;
            notice = status;
            AccessibleName = title;
            AccessibleDescription = value == null ? detail : value.DateLabel() + ", " + value.TimeLabel() + ". " + detail;
            if (value?.Image != imageData) {
                imageData = value?.Image;
                photo?.Dispose();
                photo = null;
                const string prefix = "data:image/jpeg;base64,";
                if (imageData != null && imageData.StartsWith(prefix, StringComparison.Ordinal)) {
                    try {
                        using (var s = new MemoryStream(Convert.FromBase64String(imageData.Substring(prefix.Length))))
                        using (var img = Image.FromStream(s)) photo = new Bitmap(img);
                    } catch (Exception ex) when (ex is FormatException || ex is ArgumentException || ex is OutOfMemoryException) {
                        // An unreadable cached thumbnail uses the logo.
                    }
                }
            }
            ClearContent();
            action.Text = button;
            action.Visible = !string.IsNullOrEmpty(button);
            Invalidate();
        }

        private void UpdateHover() {
            if (IsDisposed || Disposing) return;
            float target = ClientRectangle.Contains(PointToClient(Cursor.Position)) ? 1f : 0f;
            if (target == hoverTarget) return;
            hoverFrom = hover;
            hoverTarget = target;
            animation.Interval = 16;
            animationClock.Restart();
            animation.Start();
        }

        private void ClearContent() {
            content?.Dispose();
            content = null;
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            ClearContent();
            PositionButton();
            Invalidate();
        }

        private void PositionButton() {
            if (action == null || Width < 10 || Height < 10) return;
            float scale = Width / 424f;
            int side = (int)Math.Round(26 * scale);
            action.SetBounds(side, Height - (int)Math.Round((59 + 2 * hover) * scale),
                Width - 2 * side, (int)Math.Round(38 * scale));
        }

        internal static GraphicsPath Rounded(float x, float y, float w, float h, float diameter) {
            var p = new GraphicsPath();
            float d = Math.Min(diameter, Math.Min(w, h));
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x+w-d, y, d, d, 270, 90);
            p.AddArc(x+w-d, y+h-d, d, d, 0, 90);
            p.AddArc(x, y+h-d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g = e.Graphics;
            var state = g.Save();
            try {
                g.ScaleTransform(Width / 424f, Height / 390f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (photo != null) {
                    float scale = Math.Max(424f / photo.Width, 390f / photo.Height);
                    var w = photo.Width * scale; var h = photo.Height * scale;
                    g.DrawImage(photo, (424-w)/2, (390-h)/2, w, h);
                } else g.DrawImage(logo, new Rectangle(192, 46, 216, 109));
                using (var shade = new LinearGradientBrush(new Rectangle(0,0,424,390),
                    Color.FromArgb(110,25,17,29), Color.FromArgb(233,28,25,42), 90f))
                    g.FillRectangle(shade, 0, 0, 424, 390);
                using (var outline = Rounded(1,1,422,388,38))
                using (var pen = new Pen(Color.FromArgb(213,171,54), 2)) {
                    if (hover > 0) {
                        using (var light = new SolidBrush(Color.FromArgb((int)(16 * hover), Color.White)))
                            g.FillPath(light, outline);
                    }
                    g.DrawPath(pen,outline);
                }
            } finally { g.Restore(state); }

            if (content == null) content = Rasterize(ClientSize, layer => {
                layer.ScaleTransform(Width / 424f, Height / 390f);
                DrawContent(layer);
            });
            g.DrawImageUnscaled(content, 0, -(int)Math.Round(2 * hover * Height / 390f));
        }

        // Render glyph edges at twice the actual monitor resolution and resolve once per
        // content or size change. Hover animation reuses the resulting transparent layer.
        private static Bitmap Rasterize(Size size, Action<Graphics> draw) {
            using (var large = new Bitmap(size.Width * 2, size.Height * 2, PixelFormat.Format32bppPArgb)) {
                using (var g = Graphics.FromImage(large)) {
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.ScaleTransform(2, 2);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    draw(g);
                }
                var result = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(result)) {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(large, new Rectangle(Point.Empty, size), 0, 0, large.Width, large.Height, GraphicsUnit.Pixel);
                }
                return result;
            }
        }

        private void DrawContent(Graphics g) {
            using (var bold = heavy.Font(29))
            using (var info = medium.Font(16))
            using (var body = regular.Font(15))
            using (var chip = medium.Font(12))
            using (var tag = heavy.Font(10)) {
                if (item?.Highlight == true) Badge(g, "★ HIGHLIGHT", tag, 26, 12, 118, Color.FromArgb(255,185,0), Color.Black);
                if (!string.IsNullOrWhiteSpace(item?.Target))
                    Badge(g, item.Target.ToUpperInvariant(), tag, 163, 3, 251, Color.FromArgb(189,40,58), Color.White);
                float y = 44;
                y += TextBlock(g, title, bold, 26, y, 372, 2, Color.White) + 10;
                if (item != null) {
                    float x = 26;
                    foreach (var name in (item.Persons ?? Array.Empty<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).Take(5)) {
                        if (x > 362) break;
                        x += Badge(g, name, chip, x, y, 398-x, Color.FromArgb(235,13,12,15), Color.White) + 6;
                    }
                    if (x > 26) y += 34;
                    using (var pen = new Pen(Color.WhiteSmoke, 1.5f)) {
                        g.DrawRectangle(pen, 28, y + 6, 14, 12);
                        g.DrawLine(pen, 28, y + 10, 42, y + 10);
                        g.DrawLine(pen, 31, y + 4, 31, y + 8);
                        g.DrawLine(pen, 39, y + 4, 39, y + 8);
                        g.DrawEllipse(pen, 28, y + 29, 14, 14);
                        g.DrawLines(pen, new[] { new PointF(35, y + 31), new PointF(35, y + 36), new PointF(39, y + 38) });
                    }
                    TextBlock(g, item.DateLabel(), info, 50, y, 348, 1, Color.White);
                    y += 25;
                    TextBlock(g, item.TimeLabel(), body, 50, y, 348, 1, Color.White);
                    y += 33;
                }
                int lines = Math.Max(1, Math.Min(item == null ? 5 : 3, (int)((318-y)/body.GetHeight(96))));
                TextBlock(g, detail, body, 26, y, 372, lines, Color.WhiteSmoke);
                if (notice.Length > 0) TextBlock(g, notice, chip, 26, 306, 372, 1, Color.WhiteSmoke);
            }
        }

        private sealed class PillButton : Button {
            private readonly EventCard card;
            private bool pressed;

            internal PillButton(EventCard card) {
                this.card = card;
                SetStyle(ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.Transparent;
                UseVisualStyleBackColor = false;
                FlatStyle = FlatStyle.Flat;
            }

            protected override void OnMouseDown(MouseEventArgs e) {
                base.OnMouseDown(e);
                pressed = e.Button == MouseButtons.Left;
                Invalidate();
            }

            protected override void OnMouseCaptureChanged(EventArgs e) {
                base.OnMouseCaptureChanged(e);
                pressed = false;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e) {
                if (Width < 4 || Height < 4) return;
                using (var layer = Rasterize(ClientSize, g => {
                    g.ScaleTransform(Width / 372f, Height / 38f);
                    // The stroke is centered on this inset path, including both end caps.
                    using (var shape = Rounded(1, 1, 370, 36, 36))
                    using (var fill = new SolidBrush(Color.FromArgb(pressed ? 88 : (int)(42 + 32 * card.hover), Color.White)))
                    using (var edge = new Pen(Color.FromArgb((int)(140 + 70 * card.hover), Color.White), 1.25f))
                    using (var font = card.medium.Font(15))
                    using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) {
                        g.FillPath(fill, shape);
                        if (card.hover > 0 && card.hover < 1) {
                            var band = new RectangleF(-150 + 525 * card.hover, 0, 144, 38);
                            using (var shine = new LinearGradientBrush(band, Color.Transparent, Color.Transparent, 0f)) {
                                shine.InterpolationColors = new ColorBlend {
                                    Colors = new[] { Color.Transparent, Color.FromArgb(50, Color.White), Color.Transparent },
                                    Positions = new[] { 0f, .5f, 1f }
                                };
                                g.SetClip(shape);
                                g.FillRectangle(shine, band);
                                g.ResetClip();
                            }
                        }
                        g.DrawPath(edge, shape);
                        if (Focused && ShowFocusCues) {
                            using (var focus = Rounded(4, 4, 364, 30, 30))
                            using (var pen = new Pen(Color.Gold)) g.DrawPath(pen, focus);
                        }
                        g.DrawString(Text, font, Brushes.White, new RectangleF(0, 0, 372, 38), fmt);
                    }
                })) e.Graphics.DrawImageUnscaled(layer, 0, 0);
            }
        }

        private static float TextBlock(Graphics g, string text, Font font, float x, float y, float w, int lines, Color color) {
            using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit })
            using (var brush = new SolidBrush(color)) {
                float h = (float)Math.Ceiling(font.GetHeight(96) * lines) + 1;
                var size = g.MeasureString(text ?? "", font, new SizeF(w,h), fmt);
                g.DrawString(text ?? "", font, brush, new RectangleF(x,y,w,h), fmt);
                return Math.Min(h,size.Height);
            }
        }

        private static float Badge(Graphics g, string text, Font font, float x, float y, float maxWidth, Color fill, Color color) {
            float w = Math.Min(maxWidth, g.MeasureString(text, font).Width + 18);
            using (var path = Rounded(x,y,w,24,24))
            using (var brush = new SolidBrush(fill))
            using (var ink = new SolidBrush(color))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter }) {
                g.FillPath(brush,path);
                g.DrawString(text,font,ink,new RectangleF(x+4,y,w-8,24),fmt);
            }
            return w;
        }

        protected override void Dispose(bool disposing) {
            if (disposing && !IsDisposed) { animation.Dispose(); ClearContent(); photo?.Dispose(); logo?.Dispose(); regular.Dispose(); medium.Dispose(); heavy.Dispose(); }
            base.Dispose(disposing);
        }

        private sealed class CardFont : IDisposable {
            private readonly PrivateFontCollection fonts = new PrivateFontCollection();
            private readonly IntPtr memory;
            private readonly FontFamily family;
            private readonly FontStyle style;
            internal CardFont(string resource, FontStyle fallbackStyle) {
                try {
                    using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                    using (var bytes = new MemoryStream()) {
                        stream.CopyTo(bytes);
                        byte[] data = bytes.ToArray();
                        memory = Marshal.AllocCoTaskMem(data.Length);
                        Marshal.Copy(data, 0, memory, data.Length);
                        fonts.AddMemoryFont(memory, data.Length);
                    }
                    family = fonts.Families.First();
                    style = family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : fallbackStyle;
                    using (var probe = Font(16)) probe.GetHeight(96);
                } catch (Exception ex) when (ex is ArgumentException || ex is ExternalException || ex is InvalidOperationException) {
                    family?.Dispose();
                    family = FontFamily.GenericSansSerif;
                    style = fallbackStyle;
                }
            }
            internal Font Font(float size) => new Font(family, size, style, GraphicsUnit.Pixel);
            public void Dispose() { family.Dispose(); fonts.Dispose(); Marshal.FreeCoTaskMem(memory); }
        }
    }
}
