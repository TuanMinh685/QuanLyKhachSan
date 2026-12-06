using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml.Linq;

namespace Quản_Lý_Khách_Sạn
{
    /// <summary>
    /// Bộ đọc và vẽ biểu tượng vector SVG nhúng trong tài nguyên ứng dụng (Resources/Icons/*.svg).
    /// Hỗ trợ đổi màu linh hoạt theo trạng thái nút/nhãn, chống răng cưa ở mọi mức DPI và lưu đệm ảnh.
    /// </summary>
    public static class SvgIconHelper
    {
        private sealed class SvgShape
        {
            public GraphicsPath Path;
            public bool Fill;
            public bool Stroke;
            public PointF? DotCenter;
        }

        private sealed class SvgDoc
        {
            public float ViewWidth = 24f;
            public float ViewHeight = 24f;
            public float StrokeWidth = 2f;
            public List<SvgShape> Shapes = new List<SvgShape>();
        }

        private sealed class ControlIconState
        {
            public string IconName;
            public int IconSize;
            public Color? FixedColor;
            public Padding BasePadding;
            public bool Trailing;
            public bool Hooked;
        }

        private static readonly ConcurrentDictionary<string, SvgDoc> _svgCache = new ConcurrentDictionary<string, SvgDoc>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<(string Name, int Size, int Argb), Bitmap> _bmpCache = new ConcurrentDictionary<(string, int, int), Bitmap>();
        private static readonly ConditionalWeakTable<Control, ControlIconState> _controlStates = new ConditionalWeakTable<Control, ControlIconState>();
        private static readonly Dictionary<string, string> _resourceLookup = BuildResourceLookup();
        private static readonly Regex _tokenRegex = new Regex(@"[MmLlHhVvCcSsQqTtAaZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", RegexOptions.Compiled);

        private static Dictionary<string, string> BuildResourceLookup()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var asm = Assembly.GetExecutingAssembly();
            foreach (string resName in asm.GetManifestResourceNames())
            {
                if (!resName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;
                string withoutExt = resName.Substring(0, resName.Length - 4);
                int lastDot = withoutExt.LastIndexOf('.');
                string key = lastDot >= 0 ? withoutExt.Substring(lastDot + 1) : withoutExt;
                dict[key] = resName;
            }
            return dict;
        }

        public static IEnumerable<string> LayDanhSachTenIcon() => _resourceLookup.Keys;

        /// <summary>
        /// Tạo ảnh Bitmap từ file SVG nhúng với kích thước và màu sắc tùy chọn (có bộ nhớ đệm).
        /// </summary>
        public static Bitmap GetBitmap(string iconName, int sizePx, Color color)
        {
            if (string.IsNullOrWhiteSpace(iconName) || sizePx <= 0) return null;
            var cacheKey = (iconName.Trim().ToLowerInvariant(), sizePx, color.ToArgb());
            return _bmpCache.GetOrAdd(cacheKey, k =>
            {
                var bmp = new Bitmap(k.Size, k.Size);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    Draw(g, k.Name, new RectangleF(0, 0, k.Size, k.Size), Color.FromArgb(k.Argb));
                }
                return bmp;
            });
        }

        /// <summary>
        /// Vẽ trực tiếp biểu tượng SVG lên bề mặt Graphics tại vùng chữ nhật chỉ định.
        /// </summary>
        public static void Draw(Graphics g, string iconName, Rectangle bounds, Color color)
            => Draw(g, iconName, new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), color);

        public static void Draw(Graphics g, string iconName, RectangleF bounds, Color color)
        {
            if (g == null || string.IsNullOrWhiteSpace(iconName) || bounds.Width <= 1 || bounds.Height <= 1)
                return;

            SvgDoc doc = LoadSvg(iconName);
            if (doc == null || doc.Shapes.Count == 0)
                return;

            var oldSmooth = g.SmoothingMode;
            var oldPixel = g.PixelOffsetMode;
            var oldTransform = g.Transform;

            try
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float scaleX = bounds.Width / doc.ViewWidth;
                float scaleY = bounds.Height / doc.ViewHeight;
                float scale = Math.Min(scaleX, scaleY);
                float offsetX = bounds.X + (bounds.Width - doc.ViewWidth * scale) / 2f;
                float offsetY = bounds.Y + (bounds.Height - doc.ViewHeight * scale) / 2f;

                g.TranslateTransform(offsetX, offsetY);
                g.ScaleTransform(scale, scale);

                using var pen = new Pen(color, doc.StrokeWidth)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
                using var brush = new SolidBrush(color);

                foreach (var shape in doc.Shapes)
                {
                    if (shape.DotCenter.HasValue)
                    {
                        float r = doc.StrokeWidth * 0.58f;
                        g.FillEllipse(brush, shape.DotCenter.Value.X - r, shape.DotCenter.Value.Y - r, r * 2f, r * 2f);
                        continue;
                    }
                    if (shape.Path == null) continue;
                    if (shape.Fill)
                        g.FillPath(brush, shape.Path);
                    if (shape.Stroke)
                        g.DrawPath(pen, shape.Path);
                }
            }
            finally
            {
                g.Transform = oldTransform;
                g.SmoothingMode = oldSmooth;
                g.PixelOffsetMode = oldPixel;
            }
        }

        /// <summary>
        /// Gắn biểu tượng SVG cho nút bấm (tự động căn giữa hoặc căn trái cùng chữ, đổi màu theo ForeColor).
        /// </summary>
        public static void SetButton(Button btn, string iconName, string text = null, int iconSize = 16, Color? iconColor = null)
        {
            if (btn == null) return;
            if (text != null) btn.Text = text;

            var state = _controlStates.GetOrCreateValue(btn);
            if (!state.Hooked)
            {
                state.BasePadding = btn.Padding;
                state.Hooked = true;
                btn.Paint += Button_PaintSvg;
                btn.TextChanged += (s, _) =>
                {
                    if (s is Button b && _controlStates.TryGetValue(b, out var st))
                        CapNhatPaddingButton(b, st);
                };
            }

            state.IconName = iconName;
            state.IconSize = iconSize;
            state.FixedColor = iconColor;
            CapNhatPaddingButton(btn, state);
            btn.Invalidate();
        }

        private static void CapNhatPaddingButton(Button btn, ControlIconState state)
        {
            if (string.IsNullOrWhiteSpace(state.IconName) || string.IsNullOrWhiteSpace(btn.Text))
            {
                btn.Padding = state.BasePadding;
                return;
            }

            bool isLeft = btn.TextAlign == ContentAlignment.TopLeft
                       || btn.TextAlign == ContentAlignment.MiddleLeft
                       || btn.TextAlign == ContentAlignment.BottomLeft;
            int gap = isLeft ? 8 : 6;
            var target = new Padding(
                state.BasePadding.Left + state.IconSize + gap,
                state.BasePadding.Top,
                state.BasePadding.Right,
                state.BasePadding.Bottom);

            if (btn.Padding != target)
                btn.Padding = target;
        }

        private static void Button_PaintSvg(object sender, PaintEventArgs e)
        {
            if (sender is not Button btn || !_controlStates.TryGetValue(btn, out var state) || string.IsNullOrWhiteSpace(state.IconName))
                return;

            Color col = state.FixedColor ?? (btn.Enabled ? btn.ForeColor : SystemColors.GrayText);
            int sz = state.IconSize;
            int h = btn.ClientSize.Height;
            int w = btn.ClientSize.Width;

            if (string.IsNullOrWhiteSpace(btn.Text))
            {
                Draw(e.Graphics, state.IconName, new Rectangle((w - sz) / 2, (h - sz) / 2, sz, sz), col);
                return;
            }

            bool isLeft = btn.TextAlign == ContentAlignment.TopLeft
                       || btn.TextAlign == ContentAlignment.MiddleLeft
                       || btn.TextAlign == ContentAlignment.BottomLeft;

            if (isLeft)
            {
                int iconX = Math.Max(4, state.BasePadding.Left + 2);
                Draw(e.Graphics, state.IconName, new Rectangle(iconX, (h - sz) / 2, sz, sz), col);
            }
            else
            {
                int gap = 6;
                int shift = sz + gap;
                int availLeft = state.BasePadding.Left + shift;
                int availRight = w - state.BasePadding.Right;
                int availW = Math.Max(0, availRight - availLeft);

                Size textSz = TextRenderer.MeasureText(
                    e.Graphics,
                    btn.Text,
                    btn.Font,
                    new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

                int textLeft = availLeft + Math.Max(0, (availW - textSz.Width) / 2);
                int iconX = Math.Max(4, textLeft - gap - sz);
                Draw(e.Graphics, state.IconName, new Rectangle(iconX, (h - sz) / 2, sz, sz), col);
            }
        }

        /// <summary>
        /// Gắn biểu tượng SVG cho nhãn Label (hỗ trợ nhãn chỉ có icon, nhãn AutoSize, Pill thống kê, nhãn căn phải).
        /// </summary>
        public static void SetLabel(Label lbl, string iconName, string text = null, int iconSize = 16, Color? iconColor = null, bool trailing = false)
        {
            if (lbl == null) return;
            if (text != null) lbl.Text = text;

            var state = _controlStates.GetOrCreateValue(lbl);
            if (!state.Hooked)
            {
                state.BasePadding = lbl.Padding;
                state.Hooked = true;
                lbl.Paint += Label_PaintSvg;
                lbl.TextChanged += (s, _) =>
                {
                    if (s is Label l && _controlStates.TryGetValue(l, out var st))
                    {
                        CapNhatPaddingLabel(l, st);
                        l.Invalidate();
                    }
                };
            }

            state.IconName = iconName;
            state.IconSize = iconSize;
            state.FixedColor = iconColor;
            state.Trailing = trailing;
            CapNhatPaddingLabel(lbl, state);
            lbl.Invalidate();
        }

        private static void CapNhatPaddingLabel(Label lbl, ControlIconState state)
        {
            if (string.IsNullOrWhiteSpace(state.IconName) || string.IsNullOrWhiteSpace(lbl.Text))
            {
                if (lbl.Padding != state.BasePadding) lbl.Padding = state.BasePadding;
                return;
            }

            bool isRight = lbl.TextAlign == ContentAlignment.TopRight
                        || lbl.TextAlign == ContentAlignment.MiddleRight
                        || lbl.TextAlign == ContentAlignment.BottomRight;

            if (isRight && !state.Trailing)
            {
                if (lbl.Padding != state.BasePadding) lbl.Padding = state.BasePadding;
                return;
            }

            if (!lbl.AutoSize && lbl.Text.Contains('\n') &&
                (lbl.TextAlign == ContentAlignment.MiddleCenter || lbl.TextAlign == ContentAlignment.TopCenter))
            {
                var topPad = new Padding(state.BasePadding.Left, state.BasePadding.Top + state.IconSize + 8, state.BasePadding.Right, state.BasePadding.Bottom);
                if (lbl.Padding != topPad) lbl.Padding = topPad;
                return;
            }

            int gap = 6;
            Padding target = state.Trailing
                ? new Padding(state.BasePadding.Left, state.BasePadding.Top, state.BasePadding.Right + state.IconSize + gap, state.BasePadding.Bottom)
                : new Padding(state.BasePadding.Left + state.IconSize + gap, state.BasePadding.Top, state.BasePadding.Right, state.BasePadding.Bottom);

            if (lbl.Padding != target)
                lbl.Padding = target;
        }

        private static void Label_PaintSvg(object sender, PaintEventArgs e)
        {
            if (sender is not Label lbl || !_controlStates.TryGetValue(lbl, out var state) || string.IsNullOrWhiteSpace(state.IconName))
                return;

            Color col = state.FixedColor ?? lbl.ForeColor;
            int sz = state.IconSize;
            int w = lbl.ClientSize.Width;
            int h = lbl.ClientSize.Height;

            if (string.IsNullOrWhiteSpace(lbl.Text))
            {
                Draw(e.Graphics, state.IconName, new Rectangle((w - sz) / 2, (h - sz) / 2, sz, sz), col);
                return;
            }

            int gap = 6;
            Size textSz = TextRenderer.MeasureText(
                e.Graphics,
                lbl.Text,
                lbl.Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            // Tính tung độ Y khớp với vị trí chữ thực tế của Label
            int iconY;
            bool isTopAlign = !lbl.AutoSize && (lbl.TextAlign == ContentAlignment.TopLeft
                                             || lbl.TextAlign == ContentAlignment.TopCenter
                                             || lbl.TextAlign == ContentAlignment.TopRight);
            if (isTopAlign)
                iconY = state.BasePadding.Top + Math.Max(0, (lbl.Font.Height - sz) / 2);
            else
                iconY = (h - sz) / 2;

            // Trường hợp nhãn nhiều dòng căn giữa (như khung chờ tải ảnh phòng)
            if (!lbl.AutoSize && lbl.Text.Contains('\n') &&
                (lbl.TextAlign == ContentAlignment.MiddleCenter || lbl.TextAlign == ContentAlignment.TopCenter))
            {
                Size multiSz = TextRenderer.MeasureText(e.Graphics, lbl.Text, lbl.Font, new Size(Math.Max(40, w - 16), int.MaxValue), TextFormatFlags.WordBreak);
                int totalBlockH = sz + 8 + multiSz.Height;
                int topY = Math.Max(4, (h - totalBlockH) / 2);
                Draw(e.Graphics, state.IconName, new Rectangle((w - sz) / 2, topY, sz, sz), col);
                return;
            }

            if (state.Trailing)
            {
                bool isCenter = !lbl.AutoSize && (lbl.TextAlign == ContentAlignment.MiddleCenter || lbl.TextAlign == ContentAlignment.TopCenter);
                int iconX;
                if (isCenter)
                {
                    int availW = Math.Max(0, w - lbl.Padding.Horizontal);
                    int textRight = state.BasePadding.Left + (availW + textSz.Width) / 2;
                    iconX = Math.Min(w - sz - 2, textRight + gap);
                }
                else
                {
                    iconX = Math.Min(w - sz - 2, state.BasePadding.Left + textSz.Width + gap);
                }
                Draw(e.Graphics, state.IconName, new Rectangle(Math.Max(2, iconX), iconY, sz, sz), col);
                return;
            }

            bool isRight = lbl.TextAlign == ContentAlignment.TopRight
                        || lbl.TextAlign == ContentAlignment.MiddleRight
                        || lbl.TextAlign == ContentAlignment.BottomRight;
            if (isRight)
            {
                int iconX = Math.Max(2, w - state.BasePadding.Right - textSz.Width - sz - gap);
                Draw(e.Graphics, state.IconName, new Rectangle(iconX, iconY, sz, sz), col);
                return;
            }

            bool isCenterHoriz = !lbl.AutoSize && (lbl.TextAlign == ContentAlignment.TopCenter
                                                || lbl.TextAlign == ContentAlignment.MiddleCenter
                                                || lbl.TextAlign == ContentAlignment.BottomCenter);
            if (isCenterHoriz)
            {
                int shift = sz + gap;
                int availLeft = state.BasePadding.Left + shift;
                int availW = Math.Max(0, w - state.BasePadding.Right - availLeft);
                int textLeft = availLeft + Math.Max(0, (availW - textSz.Width) / 2);
                int iconX = Math.Max(2, textLeft - gap - sz);
                Draw(e.Graphics, state.IconName, new Rectangle(iconX, iconY, sz, sz), col);
                return;
            }

            Draw(e.Graphics, state.IconName, new Rectangle(Math.Max(0, state.BasePadding.Left), iconY, sz, sz), col);
        }

        /// <summary>
        /// Gắn biểu tượng SVG cho mục menu chuột phải (ToolStripMenuItem).
        /// </summary>
        public static void SetMenuItem(ToolStripMenuItem item, string iconName, string text = null, int iconSize = 16, Color? iconColor = null)
        {
            if (item == null) return;
            if (text != null) item.Text = text;
            item.ImageScaling = ToolStripItemImageScaling.None;
            item.Image = GetBitmap(iconName, iconSize, iconColor ?? UITheme.DarkNavy);
        }

        /// <summary>
        /// Vẽ ô trạng thái kèm biểu tượng SVG trong DataGridView (dùng trong sự kiện CellPainting).
        /// </summary>
        public static void PaintGridIconCell(DataGridViewCellPaintingEventArgs e, string iconName, Color iconColor, string displayText = null, int iconSize = 15)
        {
            e.PaintBackground(e.ClipBounds, true);
            string text = displayText ?? e.FormattedValue?.ToString() ?? string.Empty;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color textColor = selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
            Font font = e.CellStyle.Font ?? UITheme.MainFont;

            int gap = 6;
            Size textSz = TextRenderer.MeasureText(e.Graphics, text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            bool center = e.CellStyle.Alignment == DataGridViewContentAlignment.MiddleCenter
                       || e.CellStyle.Alignment == DataGridViewContentAlignment.TopCenter
                       || e.CellStyle.Alignment == DataGridViewContentAlignment.BottomCenter;

            int startX;
            if (center)
            {
                int totalW = iconSize + gap + textSz.Width;
                startX = e.CellBounds.X + Math.Max(6, (e.CellBounds.Width - totalW) / 2);
            }
            else
            {
                int padL = Math.Max(10, e.CellStyle.Padding.Left);
                startX = e.CellBounds.X + padL;
            }

            int iconY = e.CellBounds.Y + (e.CellBounds.Height - iconSize) / 2;
            Draw(e.Graphics, iconName, new Rectangle(startX, iconY, iconSize, iconSize), iconColor);

            var textRect = new Rectangle(
                startX + iconSize + gap,
                e.CellBounds.Y,
                Math.Max(10, e.CellBounds.Right - (startX + iconSize + gap) - 4),
                e.CellBounds.Height);

            TextRenderer.DrawText(
                e.Graphics,
                text,
                font,
                textRect,
                textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            e.Handled = true;
        }

        // BỘ PHÂN TÍCH CÚ PHÁP XML & ĐƯỜNG CONG VECTOR SVG (W3C SVG 1.1)

        private static SvgDoc LoadSvg(string iconName)
        {
            return _svgCache.GetOrAdd(iconName.Trim(), key =>
            {
                if (!_resourceLookup.TryGetValue(key, out string resName))
                    return new SvgDoc();

                using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName);
                if (stream == null) return new SvgDoc();

                XDocument xdoc = XDocument.Load(stream);
                XElement root = xdoc.Root;
                if (root == null) return new SvgDoc();

                var doc = new SvgDoc();
                string vb = (string)root.Attribute("viewBox");
                if (!string.IsNullOrWhiteSpace(vb))
                {
                    var parts = vb.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 4)
                    {
                        doc.ViewWidth = ParseFloat(parts[2], 24f);
                        doc.ViewHeight = ParseFloat(parts[3], 24f);
                    }
                }
                doc.StrokeWidth = ParseFloat((string)root.Attribute("stroke-width"), 2f);

                foreach (XElement el in root.Descendants())
                {
                    string tag = el.Name.LocalName.ToLowerInvariant();
                    string fillAttr = ((string)el.Attribute("fill"))?.Trim();
                    string strokeAttr = ((string)el.Attribute("stroke"))?.Trim();

                    bool fill = !string.IsNullOrEmpty(fillAttr) && !fillAttr.Equals("none", StringComparison.OrdinalIgnoreCase);
                    bool stroke = string.IsNullOrEmpty(strokeAttr) || !strokeAttr.Equals("none", StringComparison.OrdinalIgnoreCase);
                    if (fill && string.IsNullOrEmpty(strokeAttr))
                    {
                        // Các phần tử đánh dấu fill="currentColor" (như chấm tròn nhỏ) vừa tô đặc vừa giữ viền mượt
                        stroke = false;
                    }

                    switch (tag)
                    {
                        case "path":
                        {
                            string d = (string)el.Attribute("d");
                            if (!string.IsNullOrWhiteSpace(d))
                            {
                                var gp = ParsePathData(d);
                                if (gp.PointCount > 0)
                                    doc.Shapes.Add(new SvgShape { Path = gp, Fill = fill, Stroke = stroke });
                            }
                            break;
                        }
                        case "rect":
                        {
                            float x = ParseFloat((string)el.Attribute("x"), 0f);
                            float y = ParseFloat((string)el.Attribute("y"), 0f);
                            float w = ParseFloat((string)el.Attribute("width"), 0f);
                            float h = ParseFloat((string)el.Attribute("height"), 0f);
                            float rx = ParseFloat((string)el.Attribute("rx"), 0f);
                            if (w > 0 && h > 0)
                            {
                                var gp = BuildRoundedRect(x, y, w, h, rx);
                                doc.Shapes.Add(new SvgShape { Path = gp, Fill = fill, Stroke = stroke });
                            }
                            break;
                        }
                        case "circle":
                        {
                            float cx = ParseFloat((string)el.Attribute("cx"), 0f);
                            float cy = ParseFloat((string)el.Attribute("cy"), 0f);
                            float r = ParseFloat((string)el.Attribute("r"), 0f);
                            if (r > 0)
                            {
                                var gp = new GraphicsPath();
                                gp.AddEllipse(cx - r, cy - r, r * 2f, r * 2f);
                                doc.Shapes.Add(new SvgShape { Path = gp, Fill = fill, Stroke = stroke });
                            }
                            break;
                        }
                        case "ellipse":
                        {
                            float cx = ParseFloat((string)el.Attribute("cx"), 0f);
                            float cy = ParseFloat((string)el.Attribute("cy"), 0f);
                            float rx = ParseFloat((string)el.Attribute("rx"), 0f);
                            float ry = ParseFloat((string)el.Attribute("ry"), 0f);
                            if (rx > 0 && ry > 0)
                            {
                                var gp = new GraphicsPath();
                                gp.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                                doc.Shapes.Add(new SvgShape { Path = gp, Fill = fill, Stroke = stroke });
                            }
                            break;
                        }
                        case "line":
                        {
                            float x1 = ParseFloat((string)el.Attribute("x1"), 0f);
                            float y1 = ParseFloat((string)el.Attribute("y1"), 0f);
                            float x2 = ParseFloat((string)el.Attribute("x2"), 0f);
                            float y2 = ParseFloat((string)el.Attribute("y2"), 0f);
                            float dx = x2 - x1, dy = y2 - y1;
                            if (Math.Sqrt(dx * dx + dy * dy) < 0.2f)
                            {
                                doc.Shapes.Add(new SvgShape { DotCenter = new PointF(x1, y1) });
                            }
                            else
                            {
                                var gp = new GraphicsPath();
                                gp.AddLine(x1, y1, x2, y2);
                                doc.Shapes.Add(new SvgShape { Path = gp, Fill = false, Stroke = true });
                            }
                            break;
                        }
                        case "polyline":
                        case "polygon":
                        {
                            var pts = ParsePoints((string)el.Attribute("points"));
                            if (pts.Length >= 2)
                            {
                                var gp = new GraphicsPath();
                                if (tag == "polygon")
                                    gp.AddPolygon(pts);
                                else
                                    gp.AddLines(pts);
                                doc.Shapes.Add(new SvgShape { Path = gp, Fill = fill, Stroke = stroke });
                            }
                            break;
                        }
                    }
                }

                return doc;
            });
        }

        private static float ParseFloat(string s, float fallback)
            => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        private static PointF[] ParsePoints(string pointsStr)
        {
            if (string.IsNullOrWhiteSpace(pointsStr)) return Array.Empty<PointF>();
            var matches = _tokenRegex.Matches(pointsStr);
            var list = new List<PointF>();
            for (int i = 0; i + 1 < matches.Count; i += 2)
            {
                list.Add(new PointF(ParseFloat(matches[i].Value, 0f), ParseFloat(matches[i + 1].Value, 0f)));
            }
            return list.ToArray();
        }

        private static GraphicsPath BuildRoundedRect(float x, float y, float w, float h, float r)
        {
            var gp = new GraphicsPath();
            if (r <= 0.05f)
            {
                gp.AddRectangle(new RectangleF(x, y, w, h));
                return gp;
            }
            float maxR = Math.Min(w, h) / 2f;
            if (r > maxR) r = maxR;
            float d = r * 2f;
            gp.AddArc(x, y, d, d, 180, 90);
            gp.AddArc(x + w - d, y, d, d, 270, 90);
            gp.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            gp.AddArc(x, y + h - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        private static GraphicsPath ParsePathData(string d)
        {
            var gp = new GraphicsPath();
            var tokens = _tokenRegex.Matches(d).Select(m => m.Value).ToList();
            int i = 0;

            float cx = 0f, cy = 0f;
            float startX = 0f, startY = 0f;
            float lastCtrlX = 0f, lastCtrlY = 0f;
            char prevCmd = '\0';

            char cmd = '\0';
            while (i < tokens.Count)
            {
                string tok = tokens[i];
                if (tok.Length == 1 && char.IsLetter(tok[0]))
                {
                    cmd = tok[0];
                    i++;
                }

                if (cmd == 'Z' || cmd == 'z')
                {
                    gp.CloseFigure();
                    cx = startX;
                    cy = startY;
                    prevCmd = cmd;
                    cmd = '\0';
                    continue;
                }

                bool rel = char.IsLower(cmd);
                switch (char.ToUpperInvariant(cmd))
                {
                    case 'M':
                    {
                        if (i + 1 >= tokens.Count) { i = tokens.Count; break; }
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        gp.StartFigure();
                        cx = startX = x;
                        cy = startY = y;
                        prevCmd = cmd;
                        cmd = rel ? 'l' : 'L';
                        break;
                    }
                    case 'L':
                    {
                        if (i + 1 >= tokens.Count) { i = tokens.Count; break; }
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        gp.AddLine(cx, cy, x, y);
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'H':
                    {
                        if (i >= tokens.Count) break;
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        gp.AddLine(cx, cy, x, cy);
                        cx = x;
                        prevCmd = cmd;
                        break;
                    }
                    case 'V':
                    {
                        if (i >= tokens.Count) break;
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        gp.AddLine(cx, cy, cx, y);
                        cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'C':
                    {
                        if (i + 5 >= tokens.Count) { i = tokens.Count; break; }
                        float x1 = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y1 = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        float x2 = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y2 = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        gp.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        lastCtrlX = x2; lastCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'S':
                    {
                        if (i + 3 >= tokens.Count) { i = tokens.Count; break; }
                        float x1 = (prevCmd is 'C' or 'c' or 'S' or 's') ? (2f * cx - lastCtrlX) : cx;
                        float y1 = (prevCmd is 'C' or 'c' or 'S' or 's') ? (2f * cy - lastCtrlY) : cy;
                        float x2 = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y2 = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        gp.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        lastCtrlX = x2; lastCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'Q':
                    {
                        if (i + 3 >= tokens.Count) { i = tokens.Count; break; }
                        float qx = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float qy = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        AddQuadraticBezier(gp, cx, cy, qx, qy, x, y);
                        lastCtrlX = qx; lastCtrlY = qy;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'T':
                    {
                        if (i + 1 >= tokens.Count) { i = tokens.Count; break; }
                        float qx = (prevCmd is 'Q' or 'q' or 'T' or 't') ? (2f * cx - lastCtrlX) : cx;
                        float qy = (prevCmd is 'Q' or 'q' or 'T' or 't') ? (2f * cy - lastCtrlY) : cy;
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        AddQuadraticBezier(gp, cx, cy, qx, qy, x, y);
                        lastCtrlX = qx; lastCtrlY = qy;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'A':
                    {
                        if (i + 6 >= tokens.Count) { i = tokens.Count; break; }
                        float rx = ParseFloat(tokens[i++], 0f);
                        float ry = ParseFloat(tokens[i++], 0f);
                        float rot = ParseFloat(tokens[i++], 0f);
                        bool largeArc = ParseFloat(tokens[i++], 0f) != 0f;
                        bool sweep = ParseFloat(tokens[i++], 0f) != 0f;
                        float x = ParseFloat(tokens[i++], 0f) + (rel ? cx : 0f);
                        float y = ParseFloat(tokens[i++], 0f) + (rel ? cy : 0f);
                        AddSvgArc(gp, cx, cy, rx, ry, rot, largeArc, sweep, x, y);
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    default:
                        i++;
                        break;
                }
            }

            return gp;
        }

        private static void AddQuadraticBezier(GraphicsPath gp, float x0, float y0, float qx, float qy, float x, float y)
        {
            float c1x = x0 + (2f / 3f) * (qx - x0);
            float c1y = y0 + (2f / 3f) * (qy - y0);
            float c2x = x + (2f / 3f) * (qx - x);
            float c2y = y + (2f / 3f) * (qy - y);
            gp.AddBezier(x0, y0, c1x, c1y, c2x, c2y, x, y);
        }

        private static void AddSvgArc(GraphicsPath gp, double x0, double y0, double rx, double ry, double angleDeg, bool largeArc, bool sweep, double x, double y)
        {
            if (Math.Abs(x0 - x) < 1e-5 && Math.Abs(y0 - y) < 1e-5) return;
            rx = Math.Abs(rx);
            ry = Math.Abs(ry);
            if (rx < 1e-5 || ry < 1e-5)
            {
                gp.AddLine((float)x0, (float)y0, (float)x, (float)y);
                return;
            }

            double phi = angleDeg * Math.PI / 180.0;
            double cosPhi = Math.Cos(phi);
            double sinPhi = Math.Sin(phi);

            double dx2 = (x0 - x) / 2.0;
            double dy2 = (y0 - y) / 2.0;
            double x1p = cosPhi * dx2 + sinPhi * dy2;
            double y1p = -sinPhi * dx2 + cosPhi * dy2;

            double lambda = (x1p * x1p) / (rx * rx) + (y1p * y1p) / (ry * ry);
            if (lambda > 1.0)
            {
                double sqrtL = Math.Sqrt(lambda);
                rx *= sqrtL;
                ry *= sqrtL;
            }

            double rx2 = rx * rx;
            double ry2 = ry * ry;
            double x1p2 = x1p * x1p;
            double y1p2 = y1p * y1p;

            double num = Math.Max(0.0, rx2 * ry2 - rx2 * y1p2 - ry2 * x1p2);
            double den = rx2 * y1p2 + ry2 * x1p2;
            double coef = (largeArc == sweep ? -1.0 : 1.0) * (den > 1e-9 ? Math.Sqrt(num / den) : 0.0);

            double cxp = coef * (rx * y1p / ry);
            double cyp = coef * (-ry * x1p / rx);

            double cx = cosPhi * cxp - sinPhi * cyp + (x0 + x) / 2.0;
            double cy = sinPhi * cxp + cosPhi * cyp + (y0 + y) / 2.0;

            double theta1 = VectorAngle(1.0, 0.0, (x1p - cxp) / rx, (y1p - cyp) / ry);
            double dTheta = VectorAngle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);

            if (!sweep && dTheta > 0) dTheta -= 2.0 * Math.PI;
            else if (sweep && dTheta < 0) dTheta += 2.0 * Math.PI;

            int segs = Math.Max(1, (int)Math.Ceiling(Math.Abs(dTheta) / (Math.PI / 2.0)));
            double delta = dTheta / segs;
            double alpha = (4.0 / 3.0) * Math.Tan(delta / 4.0);

            double curTheta = theta1;
            for (int s = 0; s < segs; s++)
            {
                double nextTheta = curTheta + delta;
                double cos1 = Math.Cos(curTheta), sin1 = Math.Sin(curTheta);
                double cos2 = Math.Cos(nextTheta), sin2 = Math.Sin(nextTheta);

                double e1x = cos1 - alpha * sin1;
                double e1y = sin1 + alpha * cos1;
                double e2x = cos2 + alpha * sin2;
                double e2y = sin2 - alpha * cos2;

                PointF p0 = MapEllipsePoint(cx, cy, rx, ry, cosPhi, sinPhi, cos1, sin1);
                PointF p1 = MapEllipsePoint(cx, cy, rx, ry, cosPhi, sinPhi, e1x, e1y);
                PointF p2 = MapEllipsePoint(cx, cy, rx, ry, cosPhi, sinPhi, e2x, e2y);
                PointF p3 = MapEllipsePoint(cx, cy, rx, ry, cosPhi, sinPhi, cos2, sin2);

                gp.AddBezier(p0, p1, p2, p3);
                curTheta = nextTheta;
            }
        }

        private static PointF MapEllipsePoint(double cx, double cy, double rx, double ry, double cosPhi, double sinPhi, double ux, double uy)
        {
            double px = cx + cosPhi * rx * ux - sinPhi * ry * uy;
            double py = cy + sinPhi * rx * ux + cosPhi * ry * uy;
            return new PointF((float)px, (float)py);
        }

        private static double VectorAngle(double ux, double uy, double vx, double vy)
        {
            double dot = ux * vx + uy * vy;
            double len = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
            if (len < 1e-12) return 0.0;
            double cos = Math.Clamp(dot / len, -1.0, 1.0);
            double angle = Math.Acos(cos);
            return (ux * vy - uy * vx < 0) ? -angle : angle;
        }
    }
}
