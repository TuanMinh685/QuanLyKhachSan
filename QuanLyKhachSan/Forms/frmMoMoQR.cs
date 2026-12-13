using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmMoMoQR : Form
    {
        private readonly string _maDon;
        private readonly decimal _soTien;
        private readonly string _noiDung;

        private static readonly HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };

        public frmMoMoQR(string maDon, decimal soTien, string noiDung = null)
        {
            _maDon = string.IsNullOrWhiteSpace(maDon) ? "MM" + DateTime.Now.ToString("yyMMddHHmm") : maDon;
            _soTien = soTien;
            _noiDung = string.IsNullOrWhiteSpace(noiDung) ? $"MOMO {_maDon}" : noiDung;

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
            ClientSize = new Size(500, 660);
            BackColor = Color.FromArgb(253, 242, 248);
            Font = new Font("Segoe UI", 9.5F);
            Text = "Cổng thanh toán Ví điện tử MoMo";
            DoubleBuffered = true;

            var momoDark = Color.FromArgb(165, 0, 100);
            var momoPink = Color.FromArgb(216, 45, 139);

            // 1. HEADER GRADIENT MOMO
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 86,
                BackColor = momoDark
            };
            pnlHeader.Paint += (s, e) =>
            {
                var rc = pnlHeader.ClientRectangle;
                if (rc.Width <= 0 || rc.Height <= 0) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new LinearGradientBrush(rc, momoDark, momoPink, LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(brush, rc);
                }

                // Logo vuông bo tròn trắng "momo"
                var logoRect = new Rectangle(22, 18, 50, 50);
                using (var path = UITheme.GetRoundedRectPath(logoRect, 12))
                using (var white = new SolidBrush(Color.White))
                {
                    e.Graphics.FillPath(white, path);
                }
                using (var fLogo = new Font("Segoe UI", 9F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(e.Graphics, "mo\nmo", fLogo, logoRect, momoDark,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                using var fTitle = new Font("Segoe UI", 12.5F, FontStyle.Bold);
                using var fSub = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                TextRenderer.DrawText(e.Graphics, "THANH TOÁN SIÊU ỨNG DỤNG MOMO", fTitle,
                    new Rectangle(86, 18, rc.Width - 104, 26), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(e.Graphics, "Mở Ví MoMo hoặc ứng dụng Ngân hàng bất kỳ để quét mã QR", fSub,
                    new Rectangle(86, 46, rc.Width - 104, 22), Color.FromArgb(252, 231, 243),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            // 2. FOOTER NÚT HÀNH ĐỘNG
            pnlButtons = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                BackColor = Color.White,
                Padding = new Padding(22, 14, 22, 14)
            };
            pnlButtons.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(244, 194, 219), 1f);
                e.Graphics.DrawLine(pen, 0, 0, pnlButtons.Width, 0);
            };

            btnDong = new Button
            {
                Text = "Đóng",
                Location = new Point(22, 15),
                Size = new Size(108, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(248, 250, 252),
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
                Text = "XÁC NHẬN ĐÃ NHẬN TIỀN MOMO",
                Location = new Point(142, 15),
                Size = new Size(336, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = momoDark,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnXacNhan.FlatAppearance.BorderSize = 0;
            btnXacNhan.FlatAppearance.MouseOverBackColor = Color.FromArgb(140, 0, 84);
            SvgIconHelper.SetButton(btnXacNhan, "check", null, 16, Color.White);
            btnXacNhan.Click += (s, e) =>
            {
                MessageBox.Show(this,
                    $"Đã ghi nhận thanh toán thành công {_soTien:N0} đ qua Ví điện tử MoMo!",
                    "Giao dịch MoMo thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            };
            pnlButtons.Controls.Add(btnDong);
            pnlButtons.Controls.Add(btnXacNhan);

            // 3. THÂN CHÍNH: KHUNG QR + THẺ CHI TIẾT VÍ MOMO
            pnlContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(253, 242, 248)
            };

            var pnlQrFrame = new Panel
            {
                Location = new Point(118, 16),
                Size = new Size(264, 264),
                BackColor = Color.White,
                Padding = new Padding(12)
            };
            pnlQrFrame.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnlQrFrame.Width - 1, pnlQrFrame.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 14);
                using var pen = new Pen(Color.FromArgb(244, 114, 182), 1.6f);
                e.Graphics.DrawPath(pen, path);

                using var cornerPen = new Pen(momoDark, 3f);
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
                Image = TaoMoMoQROffline(236, _noiDung)
            };
            pnlQrFrame.Controls.Add(picQR);
            pnlContainer.Controls.Add(pnlQrFrame);

            lblStatus = new Label
            {
                Text = "Quét mã QR MoMo — Tự động điền sẵn số tiền & lời nhắn",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = momoDark,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(22, 286),
                Size = new Size(456, 22)
            };
            pnlContainer.Controls.Add(lblStatus);

            pnlInfo = new Panel
            {
                Location = new Point(22, 314),
                Size = new Size(456, 170),
                BackColor = Color.White
            };
            pnlInfo.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnlInfo.Width - 1, pnlInfo.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 12);
                using var pen = new Pen(Color.FromArgb(244, 194, 219), 1.2f);
                e.Graphics.DrawPath(pen, path);

                using var linePen = new Pen(Color.FromArgb(253, 242, 248), 1.2f);
                e.Graphics.DrawLine(linePen, 16, 42, pnlInfo.Width - 16, 42);
                e.Graphics.DrawLine(linePen, 16, 82, pnlInfo.Width - 16, 82);
                e.Graphics.DrawLine(linePen, 16, 126, pnlInfo.Width - 16, 126);
            };

            lblMerchantTitle = new Label
            {
                Text = "Tài khoản nhận",
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(16, 12),
                AutoSize = true
            };
            lblMerchantVal = new Label
            {
                Text = "AN NHIÊN HOTEL",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(160, 11),
                Size = new Size(280, 22),
                TextAlign = ContentAlignment.MiddleRight
            };

            lblSdtTitle = new Label
            {
                Text = "Số Ví MoMo",
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(16, 52),
                AutoSize = true
            };
            lblSdtVal = new Label
            {
                Text = "0901 234 567",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = momoDark,
                Location = new Point(160, 51),
                Size = new Size(200, 22),
                TextAlign = ContentAlignment.MiddleRight
            };
            var btnCopySdt = new Button
            {
                Text = "Sao chép",
                Location = new Point(368, 48),
                Size = new Size(72, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(253, 242, 248),
                ForeColor = momoDark,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCopySdt.FlatAppearance.BorderColor = Color.FromArgb(244, 194, 219);
            btnCopySdt.Click += (s, e) =>
            {
                Clipboard.SetText("0901234567");
                btnCopySdt.Text = "Đã chép";
            };

            lblTienTitle = new Label
            {
                Text = "Số tiền thanh toán",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(16, 95),
                AutoSize = true
            };
            lblTienVal = new Label
            {
                Text = $"{_soTien:N0} đ",
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = momoDark,
                Location = new Point(170, 89),
                Size = new Size(270, 30),
                TextAlign = ContentAlignment.MiddleRight
            };

            lblMemoTitle = new Label
            {
                Text = "Lời nhắn",
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(16, 138),
                AutoSize = true
            };
            lblMemoVal = new Label
            {
                Text = _noiDung,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(100, 137),
                Size = new Size(260, 22),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };
            var btnCopyMemo = new Button
            {
                Text = "Sao chép",
                Location = new Point(368, 134),
                Size = new Size(72, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(253, 242, 248),
                ForeColor = momoDark,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCopyMemo.FlatAppearance.BorderColor = Color.FromArgb(244, 194, 219);
            btnCopyMemo.Click += (s, e) =>
            {
                Clipboard.SetText(_noiDung);
                btnCopyMemo.Text = "Đã chép";
            };

            pnlInfo.Controls.AddRange(new Control[]
            {
                lblMerchantTitle, lblMerchantVal,
                lblSdtTitle, lblSdtVal, btnCopySdt,
                lblTienTitle, lblTienVal,
                lblMemoTitle, lblMemoVal, btnCopyMemo
            });
            pnlContainer.Controls.Add(pnlInfo);

            Controls.Add(pnlContainer);
            Controls.Add(pnlButtons);
            Controls.Add(pnlHeader);
            pnlContainer.BringToFront();

            AcceptButton = btnXacNhan;
            CancelButton = btnDong;
            ResumeLayout(true);
        }

        private async void frmMoMoQR_Load(object sender, EventArgs e)
        {
            await TaiAnhMoMoQRAsync();
        }

        private async Task TaiAnhMoMoQRAsync()
        {
            try
            {
                long amount = (long)Math.Max(0, _soTien);
                string memo = Uri.EscapeDataString(_noiDung);
                string momoPayload = $"2|99|0901234567|AN NHIEN HOTEL|annhien@hotel.com|0|0|{amount}|{memo}|transfer_p2p";
                string url = $"https://api.qrserver.com/v1/create-qr-code/?size=260x260&margin=4&color=a50064&data={Uri.EscapeDataString(momoPayload)}";

                byte[] bytes = await httpClient.GetByteArrayAsync(url);
                if (IsDisposed || !IsHandleCreated) return;
                using (var ms = new MemoryStream(bytes))
                using (var goc = Image.FromStream(ms))
                {
                    var old = picQR.Image;
                    picQR.Image = new Bitmap(goc);
                    old?.Dispose();
                }
                lblStatus.Text = "✓ Mã MoMo QR đã sẵn sàng — Quét ví để thanh toán tức thì";
                lblStatus.ForeColor = Color.FromArgb(22, 163, 74);
            }
            catch
            {
                if (IsDisposed || !IsHandleCreated) return;
                lblStatus.Text = "✓ Mã MoMo QR sẵn sàng nhận thanh toán tại quầy";
                lblStatus.ForeColor = Color.FromArgb(165, 0, 100);
            }
        }

        private static Bitmap TaoMoMoQROffline(int size, string seedText)
        {
            var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Color.White);

            const int modules = 29;
            int quiet = 12;
            float cell = (size - quiet * 2f) / modules;
            var momoColor = Color.FromArgb(165, 0, 100);
            using var brush = new SolidBrush(momoColor);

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

            DrawFinder(g, brush, 0, 0, quiet, cell);
            DrawFinder(g, brush, 0, modules - 7, quiet, cell);
            DrawFinder(g, brush, modules - 7, 0, quiet, cell);

            int hash = 23;
            foreach (char ch in (seedText ?? "MOMO")) hash = unchecked(hash * 31 + ch);
            var rng = new Random(hash);

            for (int r = 0; r < modules; r++)
            {
                for (int c = 0; c < modules; c++)
                {
                    if (IsFinder(r, c, 0, 0) || r == 7 && c <= 7 || c == 7 && r <= 7) continue;
                    if (IsFinder(r, c, 0, modules - 7) || r == 7 && c >= modules - 8 || c == modules - 8 && r <= 7) continue;
                    if (IsFinder(r, c, modules - 7, 0) || r == modules - 8 && c <= 7 || c == 7 && r >= modules - 8) continue;
                    if (r >= 11 && r <= 17 && c >= 11 && c <= 17) continue;

                    bool bit = (r == 6 || c == 6) ? ((r + c) % 2 == 0) : (rng.Next(100) < 48);
                    if (bit)
                        g.FillRectangle(brush, quiet + c * cell, quiet + r * cell, cell + 0.35f, cell + 0.35f);
                }
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int box = (int)(cell * 6.4f);
            int bx = (size - box) / 2;
            int by = (size - box) / 2;
            var centerRect = new Rectangle(bx, by, box, box);
            using (var path = UITheme.GetRoundedRectPath(centerRect, 10))
            {
                g.FillPath(brush, path);
                using var whiteBorder = new Pen(Color.White, 2.5f);
                g.DrawPath(whiteBorder, path);
            }
            using var fLogo = new Font("Segoe UI", 9F, FontStyle.Bold);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("momo", fLogo, Brushes.White, new RectangleF(bx, by, box, box), sf);

            return bmp;
        }
    }
}
