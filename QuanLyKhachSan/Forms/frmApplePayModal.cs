using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmApplePayModal : Form
    {
        private readonly string _maDon;
        private readonly decimal _soTien;
        private readonly string _thongTin;

        public string MaThamChieuPOS => txtPosRef?.Text?.Trim() ?? "";

        public frmApplePayModal(string maDon, decimal soTien, string thongTin = null)
        {
            _maDon = string.IsNullOrWhiteSpace(maDon) ? "AP" + DateTime.Now.ToString("yyMMddHHmm") : maDon;
            _soTien = soTien;
            _thongTin = string.IsNullOrWhiteSpace(thongTin) ? "Thanh toán phòng khách sạn" : thongTin;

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
            ClientSize = new Size(500, 620);
            BackColor = Color.FromArgb(15, 23, 42);
            Font = new Font("Segoe UI", 9.5F);
            Text = "Thanh toán Apple Pay / Contactless NFC POS";
            DoubleBuffered = true;

            var bgDark = Color.FromArgb(15, 23, 42);
            var surfaceDark = Color.FromArgb(30, 41, 59);
            var borderDark = Color.FromArgb(51, 65, 85);
            var appleBlue = Color.FromArgb(10, 132, 255);
            var nfcGreen = Color.FromArgb(52, 211, 153);

            // 1. HEADER DARK LUXURY
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = Color.FromArgb(22, 30, 46)
            };
            pnlHeader.Paint += (s, e) =>
            {
                var rc = pnlHeader.ClientRectangle;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var accent = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, rc.Width), 4),
                    appleBlue, nfcGreen, LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(accent, 0, 0, rc.Width, 3);
                }
                using (var pen = new Pen(borderDark, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, rc.Height - 1, rc.Width, rc.Height - 1);
                }

                // Chip Pay Badge (vẽ sóng NFC + chữ Pay chuẩn Windows font)
                var badge = new Rectangle(22, 18, 66, 30);
                using (var path = UITheme.GetRoundedRectPath(badge, 8))
                using (var white = new SolidBrush(Color.White))
                {
                    e.Graphics.FillPath(white, path);
                }
                using (var wave = new Pen(Color.Black, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    e.Graphics.DrawArc(wave, 27, 28, 8, 10, -45, 90);
                    e.Graphics.DrawArc(wave, 28, 25, 13, 16, -45, 90);
                }
                using (var fPay = new Font("Segoe UI", 10F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(e.Graphics, "Pay", fPay, new Rectangle(42, 18, 42, 30), Color.Black,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }

                using var fTitle = new Font("Segoe UI", 12F, FontStyle.Bold);
                using var fSub = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                TextRenderer.DrawText(e.Graphics, "APPLE PAY & CONTACTLESS POS", fTitle,
                    new Rectangle(100, 18, rc.Width - 118, 26), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(e.Graphics, "Chạm iPhone, Apple Watch hoặc thẻ chip NFC vào đầu đọc POS tại quầy", fSub,
                    new Rectangle(22, 52, rc.Width - 44, 20), Color.FromArgb(148, 163, 184),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            };

            // 2. FOOTER NÚT HÀNH ĐỘNG
            pnlButtons = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                BackColor = Color.FromArgb(22, 30, 46),
                Padding = new Padding(22, 14, 22, 14)
            };
            pnlButtons.Paint += (s, e) =>
            {
                using var pen = new Pen(borderDark, 1f);
                e.Graphics.DrawLine(pen, 0, 0, pnlButtons.Width, 0);
            };

            btnHuy = new Button
            {
                Text = "Đóng",
                Location = new Point(22, 15),
                Size = new Size(108, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = surfaceDark,
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnHuy.FlatAppearance.BorderColor = borderDark;
            btnHuy.FlatAppearance.BorderSize = 1;
            SvgIconHelper.SetButton(btnHuy, "x", null, 15, Color.FromArgb(226, 232, 240));
            btnHuy.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            btnXacNhan = new Button
            {
                Text = "XÁC NHẬN CHẠM POS THÀNH CÔNG",
                Location = new Point(142, 15),
                Size = new Size(336, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = appleBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnXacNhan.FlatAppearance.BorderSize = 0;
            btnXacNhan.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 112, 224);
            SvgIconHelper.SetButton(btnXacNhan, "check", null, 16, Color.White);
            btnXacNhan.Click += (s, e) =>
            {
                MessageBox.Show(this,
                    $"Đã ghi nhận thanh toán Apple Pay / Contactless thành công!\nMã tham chiếu POS: {MaThamChieuPOS}\nSố tiền: {_soTien:N0} đ",
                    "Giao dịch POS thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            };
            pnlButtons.Controls.Add(btnHuy);
            pnlButtons.Controls.Add(btnXacNhan);

            // 3. THÂN CHÍNH: BIỂU TƯỢNG NFC + SỐ TIỀN + THẺ THIẾT BỊ POS
            pnlCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = bgDark
            };

            // Biểu tượng sóng NFC vẽ vector mượt
            var pnlNfcGraphic = new Panel
            {
                Location = new Point(185, 14),
                Size = new Size(130, 108),
                BackColor = Color.Transparent
            };
            pnlNfcGraphic.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int cx = pnlNfcGraphic.Width / 2;
                int cy = pnlNfcGraphic.Height / 2;
                using (var glow = new SolidBrush(Color.FromArgb(25, 10, 132, 255)))
                {
                    e.Graphics.FillEllipse(glow, cx - 50, cy - 50, 100, 100);
                }
                using (var ring = new Pen(Color.FromArgb(90, 52, 211, 153), 1.8f))
                {
                    e.Graphics.DrawEllipse(ring, cx - 42, cy - 42, 84, 84);
                }
                using (var core = new SolidBrush(surfaceDark))
                using (var coreBorder = new Pen(appleBlue, 2f))
                {
                    e.Graphics.FillEllipse(core, cx - 32, cy - 32, 64, 64);
                    e.Graphics.DrawEllipse(coreBorder, cx - 32, cy - 32, 64, 64);
                }
                // Vẽ 3 cung sóng Contactless
                using (var wavePen = new Pen(nfcGreen, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    e.Graphics.DrawArc(wavePen, cx - 14, cy - 10, 16, 20, -45, 90);
                    e.Graphics.DrawArc(wavePen, cx - 12, cy - 16, 26, 32, -45, 90);
                    e.Graphics.DrawArc(wavePen, cx - 10, cy - 22, 36, 44, -45, 90);
                }
                using (var dot = new SolidBrush(nfcGreen))
                {
                    e.Graphics.FillEllipse(dot, cx - 12, cy - 3, 6, 6);
                }
            };
            pnlCard.Controls.Add(pnlNfcGraphic);

            lblTienTitle = new Label
            {
                Text = "SỐ TIỀN CHỜ CHẠM THANH TOÁN POS",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(22, 124),
                Size = new Size(456, 18)
            };
            lblTienVal = new Label
            {
                Text = $"{_soTien:N0} đ",
                Font = new Font("Segoe UI", 21F, FontStyle.Bold),
                ForeColor = nfcGreen,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(22, 144),
                Size = new Size(456, 42)
            };
            pnlCard.Controls.Add(lblTienTitle);
            pnlCard.Controls.Add(lblTienVal);

            // Thẻ cấu hình POS
            pnlPosInfo = new Panel
            {
                Location = new Point(22, 198),
                Size = new Size(456, 246),
                BackColor = surfaceDark
            };
            pnlPosInfo.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, pnlPosInfo.Width - 1, pnlPosInfo.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 12);
                using var pen = new Pen(borderDark, 1.2f);
                e.Graphics.DrawPath(pen, path);
            };

            lblPosTitle = new Label
            {
                Text = "THIẾT BỊ ĐẦU ĐỌC KẾT NỐI",
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 14),
                AutoSize = true
            };
            lblPosDevice = new Label
            {
                Text = "●  SmartPOS Contactless NFC — Terminal #01 (Sẵn sàng)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = nfcGreen,
                Location = new Point(18, 34),
                Size = new Size(420, 22)
            };

            lblPosRefTitle = new Label
            {
                Text = "MÃ THAM CHIẾU GIAO DỊCH POS (APPROVAL / REF CODE)",
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 68),
                AutoSize = true
            };

            var pnlRefWrap = new Panel
            {
                Location = new Point(18, 90),
                Size = new Size(326, 36),
                BackColor = bgDark,
                Padding = new Padding(10, 7, 10, 5)
            };
            pnlRefWrap.Paint += (s, e) =>
            {
                using var pen = new Pen(borderDark, 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlRefWrap.Width - 1, pnlRefWrap.Height - 1);
            };
            txtPosRef = new TextBox
            {
                Text = "AP-" + DateTime.Now.ToString("yyMMdd") + "-" + Random.Shared.Next(1000, 9999),
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = bgDark,
                ForeColor = Color.White,
                Font = new Font("Consolas", 11F, FontStyle.Bold)
            };
            pnlRefWrap.Controls.Add(txtPosRef);

            var btnNewRef = new Button
            {
                Text = "Mã mới",
                Location = new Point(352, 90),
                Size = new Size(86, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNewRef.FlatAppearance.BorderSize = 0;
            btnNewRef.Click += (s, e) =>
            {
                txtPosRef.Text = "AP-" + DateTime.Now.ToString("yyMMdd") + "-" + Random.Shared.Next(1000, 9999);
            };

            lblGuide = new Label
            {
                Text = "Quy trình thao tác tại quầy lễ tân:\n" +
                       "1. Mời khách chạm iPhone / Apple Watch / thẻ Visa-Master vào máy POS.\n" +
                       "2. Khách xác thực Face ID / Touch ID trên thiết bị.\n" +
                       "3. Khi máy POS báo thành công & in biên lai, nhấn Xác nhận bên dưới.",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.6F),
                ForeColor = Color.FromArgb(203, 213, 225),
                Location = new Point(18, 140),
                Size = new Size(420, 92)
            };

            pnlPosInfo.Controls.AddRange(new Control[]
            {
                lblPosTitle, lblPosDevice,
                lblPosRefTitle, pnlRefWrap, btnNewRef,
                lblGuide
            });
            pnlCard.Controls.Add(pnlPosInfo);

            Controls.Add(pnlCard);
            Controls.Add(pnlButtons);
            Controls.Add(pnlHeader);
            pnlCard.BringToFront();

            AcceptButton = btnXacNhan;
            CancelButton = btnHuy;
            Shown += (_, __) => { txtPosRef.SelectionLength = 0; ActiveControl = btnXacNhan; };
            ResumeLayout(true);
        }
    }
}
