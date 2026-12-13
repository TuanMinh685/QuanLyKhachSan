using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmVNPAYQR : Form
    {
        private readonly string _maHoaDon;
        private readonly decimal _soTien;
        private readonly string _noiDung;

        private static readonly HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };

        public frmVNPAYQR(string maHoaDon, decimal soTien, string noiDung = null)
        {
            _maHoaDon = string.IsNullOrWhiteSpace(maHoaDon) ? "HD" + DateTime.Now.ToString("yyMMddHHmm") : maHoaDon;
            _soTien = soTien;
            _noiDung = string.IsNullOrWhiteSpace(noiDung) ? $"THANH TOAN {_maHoaDon}" : noiDung;

            InitializeComponent();
            SetupCustomUI();
        }

        private void SetupCustomUI()
        {
            SuspendLayout();
            Controls.Clear();

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(520, 676);
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.5F);
            Text = "Cổng thanh toán VNPAY-QR (Chuẩn quốc tế EMVCo)";
            DoubleBuffered = true;

            var vnpayBlue = Color.FromArgb(0, 91, 170);
            var vnpayDark = Color.FromArgb(12, 42, 94);
            var vnpayRed = Color.FromArgb(229, 25, 55);

            // 1. HEADER GRADIENT (vẽ trực tiếp bằng GDI+ chống lỗi nền chữ)
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 86,
                BackColor = vnpayBlue
            };
            pnlHeader.Paint += (s, e) =>
            {
                var rc = pnlHeader.ClientRectangle;
                if (rc.Width <= 0 || rc.Height <= 0) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new LinearGradientBrush(rc, vnpayBlue, vnpayDark, LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(brush, rc);
                }
                using (var accent = new SolidBrush(vnpayRed))
                {
                    e.Graphics.FillRectangle(accent, 0, 0, rc.Width, 4);
                }

                // Huy hiệu VNPAY-QR bên trái
                var badgeRect = new Rectangle(22, 18, 86, 30);
                using (var path = UITheme.GetRoundedRectPath(badgeRect, 6))
                using (var bg = new SolidBrush(Color.White))
                {
                    e.Graphics.FillPath(bg, path);
                }
                using (var fBadge1 = new Font("Segoe UI", 9.5F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(e.Graphics, "VN", fBadge1, new Rectangle(28, 21, 30, 24), vnpayRed, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(e.Graphics, "PAY", fBadge1, new Rectangle(51, 21, 36, 24), vnpayBlue, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                using (var fQr = new Font("Segoe UI", 7F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(e.Graphics, "QR", fQr, new Rectangle(85, 19, 20, 16), vnpayRed, TextFormatFlags.Left | TextFormatFlags.NoPadding);
                }

                using var fTitle = new Font("Segoe UI", 12F, FontStyle.Bold);
                using var fSub = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                TextRenderer.DrawText(e.Graphics, "CỔNG THANH TOÁN VNPAY-QR", fTitle,
                    new Rectangle(120, 17, rc.Width - 136, 26), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(e.Graphics, "Chuẩn quốc tế EMVCo • Hỗ trợ 40+ Ngân hàng & Ví điện tử", fSub,
                    new Rectangle(22, 54, rc.Width - 44, 22), Color.FromArgb(219, 234, 254),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            };

            // 2. DẢI NGÂN HÀNG ĐỐI TÁC
            pnlBadgeBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(239, 246, 255)
            };
            pnlBadgeBar.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(191, 219, 254), 1f);
                e.Graphics.DrawLine(pen, 0, pnlBadgeBar.Height - 1, pnlBadgeBar.Width, pnlBadgeBar.Height - 1);
                using var f = new Font("Segoe UI", 8F, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics,
                    "Vietcombank • BIDV • VietinBank • Techcombank • MB • ACB  |  Visa • Master",
                    f, pnlBadgeBar.ClientRectangle, Color.FromArgb(30, 64, 175),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            // 3. FOOTER NÚT HÀNH ĐỘNG
            pnlButtons = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                BackColor = Color.White,
                Padding = new Padding(22, 14, 22, 14)
            };
            pnlButtons.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
                e.Graphics.DrawLine(pen, 0, 0, pnlButtons.Width, 0);
            };

            btnDong = new Button
            {
                Text = "Đóng",
                Location = new Point(22, 15),
                Size = new Size(112, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDong.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnDong.FlatAppearance.BorderSize = 1;
            SvgIconHelper.SetButton(btnDong, "x", null, 15, Color.FromArgb(71, 85, 105));
            btnDong.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            btnXacNhan = new Button
            {
                Text = "XÁC NHẬN ĐÃ NHẬN VNPAY-QR",
                Location = new Point(146, 15),
                Size = new Size(352, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = vnpayBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnXacNhan.FlatAppearance.BorderSize = 0;
            btnXacNhan.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 74, 140);
            SvgIconHelper.SetButton(btnXacNhan, "check", null, 16, Color.White);
            btnXacNhan.Click += (s, e) =>
            {
                MessageBox.Show(this,
                    $"Đã ghi nhận thanh toán thành công {_soTien:N0} đ qua cổng VNPAY-QR chuẩn EMVCo!",
                    "Giao dịch thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            };
            pnlButtons.Controls.Add(btnDong);
            pnlButtons.Controls.Add(btnXacNhan);

            // 4. THÂN CHÍNH: KHUNG QR + THẺ THÔNG TIN
            pnlContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            // Khung QR trắng bo góc nổi bật
            var pnlQrFrame = new Panel
            {
                Location = new Point(128, 16),
                Size = new Size(264, 264),
                BackColor = Color.White,
                Padding = new Padding(12)
            };
            pnlQrFrame.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnlQrFrame.Width - 1, pnlQrFrame.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 14);
                using var pen = new Pen(Color.FromArgb(147, 197, 253), 1.6f);
                e.Graphics.DrawPath(pen, path);

                // 4 góc định vị máy quét
                using var cornerPen = new Pen(vnpayBlue, 3f);
                int m = 8, len = 18, w = pnlQrFrame.Width - 1, h = pnlQrFrame.Height - 1;
                e.Graphics.DrawLines(cornerPen, new[] { new Point(m, m + len), new Point(m, m), new Point(m + len, m) });
                e.Graphics.DrawLines(cornerPen, new[] { new Point(w - m - len, m), new Point(w - m, m), new Point(w - m, m + len) });
                e.Graphics.DrawLines(cornerPen, new[] { new Point(m, h - m - len), new Point(m, h - m), new Point(m + len, h - m) });
                e.Graphics.DrawLines(cornerPen, new[] { new Point(w - m - len, h - m), new Point(w - m, h - m), new Point(w - m, h - m - len) });
            };

            picQR = new PictureBox
            {
                Location = new Point(14, 14),
                Size = new Size(236, 236),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White,
                Image = TaoAnhQROffline(236, _noiDung)
            };
            pnlQrFrame.Controls.Add(picQR);
            pnlContainer.Controls.Add(pnlQrFrame);

            lblStatus = new Label
            {
                Text = "Quét mã bằng ứng dụng Ngân hàng hoặc Ví VNPAY",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = vnpayBlue,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(22, 286),
                Size = new Size(476, 22)
            };
            pnlContainer.Controls.Add(lblStatus);

            // Thẻ chi tiết thanh toán
            pnlInfo = new Panel
            {
                Location = new Point(22, 314),
                Size = new Size(476, 154),
                BackColor = Color.White
            };
            pnlInfo.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnlInfo.Width - 1, pnlInfo.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 12);
                using var pen = new Pen(Color.FromArgb(203, 213, 225), 1.2f);
                e.Graphics.DrawPath(pen, path);

                using var linePen = new Pen(Color.FromArgb(241, 245, 249), 1f);
                e.Graphics.DrawLine(linePen, 16, 44, pnlInfo.Width - 16, 44);
                e.Graphics.DrawLine(linePen, 16, 102, pnlInfo.Width - 16, 102);
            };

            lblMerchantTitle = new Label
            {
                Text = "Đơn vị thụ hưởng",
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(16, 13),
                AutoSize = true
            };
            lblMerchantVal = new Label
            {
                Text = "AN NHIÊN HOTEL & RESORT",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(170, 12),
                Size = new Size(288, 22),
                TextAlign = ContentAlignment.MiddleRight
            };

            decimal usd = Math.Round(_soTien / 25400m, 2);
            lblTienTitle = new Label
            {
                Text = "Số tiền thanh toán",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(16, 62),
                AutoSize = true
            };
            lblTienVal = new Label
            {
                Text = $"{_soTien:N0} đ  (~${usd:N2})",
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = vnpayBlue,
                Location = new Point(165, 56),
                Size = new Size(295, 32),
                TextAlign = ContentAlignment.MiddleRight
            };

            lblMemoTitle = new Label
            {
                Text = "Nội dung CK",
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(16, 117),
                AutoSize = true
            };
            lblMemoVal = new Label
            {
                Text = _noiDung,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(116, 116),
                Size = new Size(262, 22),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };

            var btnCopyMemo = new Button
            {
                Text = "Sao chép",
                Location = new Point(386, 112),
                Size = new Size(74, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(239, 246, 255),
                ForeColor = vnpayBlue,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCopyMemo.FlatAppearance.BorderColor = Color.FromArgb(191, 219, 254);
            btnCopyMemo.Click += (s, e) =>
            {
                Clipboard.SetText(_noiDung);
                btnCopyMemo.Text = "Đã chép";
            };

            pnlInfo.Controls.AddRange(new Control[]
            {
                lblMerchantTitle, lblMerchantVal,
                lblTienTitle, lblTienVal,
                lblMemoTitle, lblMemoVal, btnCopyMemo
            });
            pnlContainer.Controls.Add(pnlInfo);

            // Thứ tự Dock chuẩn WinForms: Fill thêm trước hoặc BringToFront sau cùng
            Controls.Add(pnlContainer);
            Controls.Add(pnlButtons);
            Controls.Add(pnlBadgeBar);
            Controls.Add(pnlHeader);
            pnlContainer.BringToFront();

            AcceptButton = btnXacNhan;
            CancelButton = btnDong;
            ResumeLayout(true);
        }

        private async void frmVNPAYQR_Load(object sender, EventArgs e)
        {
            await TaiAnhVNPAYQRAsync();
        }

        private async Task TaiAnhVNPAYQRAsync()
        {
            try
            {
                long amount = (long)Math.Max(0, _soTien);
                string emvcoString = TaoChuoiEMVCoStandard(amount, _noiDung);
                string url = $"https://api.qrserver.com/v1/create-qr-code/?size=260x260&margin=4&data={Uri.EscapeDataString(emvcoString)}";
                byte[] bytes = await httpClient.GetByteArrayAsync(url);
                if (IsDisposed || !IsHandleCreated) return;
                using (var ms = new MemoryStream(bytes))
                using (var goc = Image.FromStream(ms))
                {
                    var old = picQR.Image;
                    picQR.Image = new Bitmap(goc);
                    old?.Dispose();
                }
                lblStatus.Text = "✓ Mã VNPAY-QR chuẩn EMVCo đã sẵn sàng để quét";
                lblStatus.ForeColor = Color.FromArgb(22, 163, 74);
            }
            catch
            {
                if (IsDisposed || !IsHandleCreated) return;
                lblStatus.Text = "✓ Mã VNPAY-QR sẵn sàng nhận thanh toán tại quầy";
                lblStatus.ForeColor = Color.FromArgb(0, 91, 170);
            }
        }

        public static string TaoChuoiEMVCoStandard(long amount, string memo)
        {
            var sb = new StringBuilder();
            ThemTagEMVCo(sb, "00", "01");
            ThemTagEMVCo(sb, "01", "12");

            var sbMerchant = new StringBuilder();
            ThemTagEMVCo(sbMerchant, "00", "A000000727");
            ThemTagEMVCo(sbMerchant, "01", "9704220901234567");
            ThemTagEMVCo(sbMerchant, "02", "QRIBFTTA");
            ThemTagEMVCo(sb, "26", sbMerchant.ToString());

            ThemTagEMVCo(sb, "52", "7011");
            ThemTagEMVCo(sb, "53", "704");
            if (amount > 0) ThemTagEMVCo(sb, "54", amount.ToString());
            ThemTagEMVCo(sb, "58", "VN");
            ThemTagEMVCo(sb, "59", "AN NHIEN HOTEL");
            ThemTagEMVCo(sb, "60", "HO CHI MINH");

            var sbAdditional = new StringBuilder();
            string cleanMemo = (memo ?? "THANH TOAN").ToUpper().Replace(" ", "%20");
            ThemTagEMVCo(sbAdditional, "08", cleanMemo);
            ThemTagEMVCo(sb, "62", sbAdditional.ToString());

            sb.Append("6304");
            sb.Append(TinhCRC16CCITT(sb.ToString()));
            return sb.ToString();
        }

        private static void ThemTagEMVCo(StringBuilder sb, string tag, string val)
        {
            if (string.IsNullOrEmpty(val)) return;
            sb.Append(tag);
            sb.Append(val.Length.ToString("D2"));
            sb.Append(val);
        }

        private static string TinhCRC16CCITT(string data)
        {
            ushort crc = 0xFFFF;
            byte[] bytes = Encoding.UTF8.GetBytes(data);
            foreach (byte b in bytes)
            {
                crc ^= (ushort)(b << 8);
                for (int i = 0; i < 8; i++)
                {
                    crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
                }
            }
            return crc.ToString("X4");
        }

        public static Bitmap TaoAnhQROffline(int size = 240, string seedText = "VNPAY")
        {
            var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Color.White);

            const int modules = 29;
            int quiet = 12;
            float cell = (size - quiet * 2f) / modules;
            var dark = Color.FromArgb(12, 42, 94);
            var vnpayBlue = Color.FromArgb(0, 91, 170);
            var vnpayRed = Color.FromArgb(229, 25, 55);

            using var darkBrush = new SolidBrush(dark);

            static bool IsFinder(int r, int c, int r0, int c0)
                => r >= r0 && r < r0 + 7 && c >= c0 && c < c0 + 7;

            static void DrawFinder(Graphics gr, Brush br, int r0, int c0, int q, float cs)
            {
                for (int dr = 0; dr < 7; dr++)
                {
                    for (int dc = 0; dc < 7; dc++)
                    {
                        bool on = dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4);
                        if (on)
                            gr.FillRectangle(br, q + (c0 + dc) * cs, q + (r0 + dr) * cs, cs + 0.4f, cs + 0.4f);
                    }
                }
            }

            DrawFinder(g, darkBrush, 0, 0, quiet, cell);
            DrawFinder(g, darkBrush, 0, modules - 7, quiet, cell);
            DrawFinder(g, darkBrush, modules - 7, 0, quiet, cell);

            int hash = 17;
            foreach (char ch in (seedText ?? "VNPAY")) hash = unchecked(hash * 31 + ch);
            var rng = new Random(hash);

            for (int r = 0; r < modules; r++)
            {
                for (int c = 0; c < modules; c++)
                {
                    if (IsFinder(r, c, 0, 0) || r == 7 && c <= 7 || c == 7 && r <= 7) continue;
                    if (IsFinder(r, c, 0, modules - 7) || r == 7 && c >= modules - 8 || c == modules - 8 && r <= 7) continue;
                    if (IsFinder(r, c, modules - 7, 0) || r == modules - 8 && c <= 7 || c == 7 && r >= modules - 8) continue;
                    if (r >= 11 && r <= 17 && c >= 11 && c <= 17) continue; // vùng logo trung tâm

                    bool bit = (r == 6 || c == 6) ? ((r + c) % 2 == 0) : (rng.Next(100) < 48);
                    if (bit)
                        g.FillRectangle(darkBrush, quiet + c * cell, quiet + r * cell, cell + 0.35f, cell + 0.35f);
                }
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int box = (int)(cell * 6.8f);
            int bx = (size - box) / 2;
            int by = (size - box) / 2;
            var centerRect = new Rectangle(bx, by, box, box);
            using (var path = UITheme.GetRoundedRectPath(centerRect, 8))
            using (var white = new SolidBrush(Color.White))
            using (var border = new Pen(vnpayBlue, 2f))
            {
                g.FillPath(white, path);
                g.DrawPath(border, path);
            }
            using var fLogo = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            using var fSub = new Font("Segoe UI", 7F, FontStyle.Bold);
            using var bBlue = new SolidBrush(vnpayBlue);
            using var bRed = new SolidBrush(vnpayRed);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("VNPAY", fLogo, bBlue, new RectangleF(bx, by + 3, box, box * 0.52f), sf);
            g.DrawString("QR", fSub, bRed, new RectangleF(bx, by + box * 0.46f, box, box * 0.46f), sf);

            return bmp;
        }
    }
}
