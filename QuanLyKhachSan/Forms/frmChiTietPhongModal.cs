using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmChiTietPhongModal : Form
    {
        private int _maPhong;
        private DataRow _phongData;
        private static readonly HttpClient httpClient = CreateConfiguredHttpClient();
        private static readonly ConcurrentDictionary<string, byte[]> ImageBytesCache = new(StringComparer.OrdinalIgnoreCase);

        private static HttpClient CreateConfiguredHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124.0 Safari/537.36");
            client.DefaultRequestHeaders.Accept.ParseAdd("image/jpeg,image/png,image/bmp,*/*;q=0.5");
            return client;
        }

        private Panel pnlThumbStrip;
        private Button btnThemAnhAdmin;
        private Button btnGoAnhAdmin;
        private readonly List<(Bitmap Raw, string Caption, string Source, bool IsCustom)> _galleryItems = new();
        private readonly List<PictureBox> _thumbBoxes = new();
        private int _selectedPhotoIndex = 0;
        private int _loadGeneration = 0;

        public frmChiTietPhongModal(int maPhong)
        {
            _maPhong = maPhong;
            InitializeComponent();
            InitializeComponentCustom();
            UITheme.ApplyTheme(this);
            TaiThongTinPhong();
        }

        private void InitializeComponentCustom()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "Thông tin chi tiết buồng phòng & Bộ sưu tập hình ảnh";
            ClientSize = new Size(960, 628);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = UITheme.MainFont;
            KeyPreview = true;
            KeyDown += (_, e) =>
            {
                if (_galleryItems.Count <= 1) return;
                if (e.KeyCode == Keys.Left) { ChonAnhGallery((_selectedPhotoIndex - 1 + _galleryItems.Count) % _galleryItems.Count); e.Handled = true; }
                else if (e.KeyCode == Keys.Right) { ChonAnhGallery((_selectedPhotoIndex + 1) % _galleryItems.Count); e.Handled = true; }
            };
            FormClosed += (_, __) => ClearGalleryBitmaps();

            // 1. Tiêu đề
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 74,
                BackColor = Color.White,
                Padding = new Padding(24, 14, 24, 8)
            };
            pnlHeader.Paint += (s, e) =>
            {
                if (pnlHeader.Width <= 0) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var topBrush = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(1, pnlHeader.Width), 4),
                    UITheme.PrimaryOrange, UITheme.DarkNavy, LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(topBrush, 0, 0, pnlHeader.Width, 3);
                }
            };

            lblTitle = new Label
            {
                Text = "CHI TIẾT BUỒNG PHÒNG & HÌNH ẢNH TIỆN NGHI",
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(38, 14),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblTitle, "hotel", null, 18, UITheme.PrimaryOrange);

            lblSubtitle = new Label
            {
                Text = "Hình ảnh thực tế, tiện nghi buồng phòng, thông số diện tích và bảng giá niêm yết",
                Font = new Font("Segoe UI", 9F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(38, 42),
                AutoSize = true
            };

            pnlDivider = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.BorderColor
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(pnlDivider);
            Controls.Add(pnlHeader);

            // 2. Chân trang
            pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(24, 12, 24, 12)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(UITheme.BorderColor, 1F);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnSua = new Button
            {
                Text = Session.LaAdmin ? "Chỉnh sửa phòng" : "Đổi trạng thái",
                Size = new Size(176, 40),
                Location = new Point(ClientSize.Width - 310, 12),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSua.FlatAppearance.BorderSize = 0;
            SvgIconHelper.SetButton(btnSua, Session.LaAdmin ? "edit" : "refresh", null, 16, Color.White);
            btnSua.Click += (_, __) =>
            {
                using var modal = new frmPhongModal(_maPhong, !Session.LaAdmin);
                if (modal.ShowDialog(this) == DialogResult.OK)
                {
                    TaiThongTinPhong();
                    DialogResult = DialogResult.OK;
                }
            };

            btnDong = new Button
            {
                Text = "Đóng",
                Size = new Size(100, 40),
                Location = new Point(ClientSize.Width - 124, 12),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = UITheme.TextMuted,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDong.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnDong.Click += (_, __) => Close();
            SvgIconHelper.SetButton(btnDong, "x", null, 15, UITheme.TextMuted);

            if (Session.LaAdmin)
            {
                btnThemAnhAdmin = new Button
                {
                    Text = "Thêm ảnh phòng",
                    Size = new Size(194, 40),
                    Location = new Point(24, 12),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = UITheme.PrimaryOrange,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9.2F, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnThemAnhAdmin.FlatAppearance.BorderSize = 0;
                SvgIconHelper.SetButton(btnThemAnhAdmin, "plus", null, 15, Color.White);
                btnThemAnhAdmin.Click += (_, __) => MoHopThoaiThemAnhAdmin();
                pnlFooter.Controls.Add(btnThemAnhAdmin);

                btnGoAnhAdmin = new Button
                {
                    Text = "Gỡ ảnh này",
                    Size = new Size(140, 40),
                    Location = new Point(226, 12),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(254, 242, 242),
                    ForeColor = Color.FromArgb(220, 38, 38),
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Cursor = Cursors.Hand,
                    Enabled = false
                };
                btnGoAnhAdmin.FlatAppearance.BorderColor = Color.FromArgb(254, 202, 202);
                SvgIconHelper.SetButton(btnGoAnhAdmin, "trash", null, 14, Color.FromArgb(220, 38, 38));
                btnGoAnhAdmin.Click += (_, __) => GoAnhTuyChinhDangXem();
                pnlFooter.Controls.Add(btnGoAnhAdmin);
            }

            pnlFooter.Controls.Add(btnSua);
            pnlFooter.Controls.Add(btnDong);
            Controls.Add(pnlFooter);

            // 3. Thân form chia 2 cột: trái hiển thị bộ sưu tập ảnh (1 ảnh lớn + dải 4 ảnh nhỏ) & ghi chú, phải hiển thị thông số & tiện nghi
            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = false,
                Padding = new Padding(24, 16, 24, 16),
                BackColor = Color.White
            };

            const int leftW = 448;

            // Khung ảnh lớn (Hero Photo) kèm nút chuyển Trái / Phải
            Panel pnlImageCard = new Panel
            {
                Location = new Point(24, 16),
                Size = new Size(leftW, 272),
                BackColor = Color.FromArgb(241, 245, 249)
            };
            pnlImageCard.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, pnlImageCard.Width - 1, pnlImageCard.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 12);
                using var pen = new Pen(UITheme.BorderColor, 1.2F);
                e.Graphics.DrawPath(pen, path);
            };

            picHinhAnh = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            picHinhAnh.Click += (_, __) =>
            {
                if (_galleryItems.Count > 1)
                    ChonAnhGallery((_selectedPhotoIndex + 1) % _galleryItems.Count);
            };

            lblLoadingHinhAnh = new Label
            {
                Text = "Đang tải bộ sưu tập hình ảnh phòng...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                ForeColor = UITheme.TextMuted
            };
            SvgIconHelper.SetLabel(lblLoadingHinhAnh, "image", null, 20, UITheme.TextMuted);

            pnlImageCard.Controls.Add(lblLoadingHinhAnh);
            pnlImageCard.Controls.Add(picHinhAnh);
            lblLoadingHinhAnh.Visible = false;
            pnlBody.Controls.Add(pnlImageCard);

            // Dải 4 ảnh thu nhỏ (Thumbnails: 4 * 106 + 3 * 8 = 448px chuẩn từng pixel)
            pnlThumbStrip = new Panel
            {
                Location = new Point(24, 296),
                Size = new Size(leftW, 68),
                BackColor = Color.Transparent
            };
            pnlBody.Controls.Add(pnlThumbStrip);

            // Thẻ quy cách giường và ghi chú phòng phía dưới dải ảnh nhỏ
            Panel pnlNoteCard = new Panel
            {
                Location = new Point(24, 374),
                Size = new Size(leftW, 100),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            pnlNoteCard.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, pnlNoteCard.Width - 1, pnlNoteCard.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 10);
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1F);
                e.Graphics.DrawPath(pen, path);
            };

            lblMoTaTieuDe = new Label
            {
                Text = "QUY CÁCH GIƯỜNG & GHI CHÚ BUỒNG PHÒNG:",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(14, 10),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblMoTaTieuDe, "bed", null, 15, UITheme.PrimaryOrange);
            pnlNoteCard.Controls.Add(lblMoTaTieuDe);

            lblMoTaGiuong = new Label
            {
                Text = "• Quy cách giường: Đang cập nhật",
                Font = new Font("Segoe UI", 9.25F, FontStyle.Bold),
                ForeColor = UITheme.TextMain,
                Location = new Point(14, 34),
                AutoSize = true
            };
            pnlNoteCard.Controls.Add(lblMoTaGiuong);

            lblGhiChu = new Label
            {
                Text = "• Ghi chú: Không có",
                Font = new Font("Segoe UI", 8.75F, FontStyle.Italic),
                ForeColor = UITheme.TextMuted,
                Location = new Point(14, 57),
                Size = new Size(420, 38),
                AutoEllipsis = true
            };
            pnlNoteCard.Controls.Add(lblGhiChu);
            pnlBody.Controls.Add(pnlNoteCard);

            // Cột phải: tên phòng, giá, 4 ô thông số 2x2 và tiện nghi
            int infoX = 496;
            int infoW = 440;

            lblTenPhong = new Label
            {
                Text = "PHÒNG P---",
                Font = new Font("Segoe UI", 15.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(infoX, 14),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblTenPhong);

            lblGiaPhong = new Label
            {
                Text = "0 đ / đêm",
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = UITheme.PrimaryOrange,
                Location = new Point(infoX, 46),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblGiaPhong);

            // Khung 4 thẻ thông số dạng lưới 2x2
            pnlBadges = new Panel
            {
                Location = new Point(infoX, 86),
                Size = new Size(infoW, 136),
                BackColor = Color.Transparent
            };
            pnlBody.Controls.Add(pnlBadges);

            // Mục Tiện nghi phòng
            lblTienNghiTieuDe = new Label
            {
                Text = "TIỆN NGHI BUỒNG PHÒNG TIÊU CHUẨN:",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(infoX, 238),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblTienNghiTieuDe, "bell", null, 15, UITheme.PrimaryOrange);
            pnlBody.Controls.Add(lblTienNghiTieuDe);

            pnlTienNghiChips = new FlowLayoutPanel
            {
                Location = new Point(infoX, 264),
                Size = new Size(infoW, 210),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = false,
                BackColor = Color.Transparent
            };
            pnlBody.Controls.Add(pnlTienNghiChips);

            Controls.Add(pnlBody);
            pnlBody.BringToFront();
        }

        private void TaiThongTinPhong()
        {
            try
            {
                string sql = @"
                    SELECT 
                        p.MaPhong,
                        p.SoPhong,
                        p.Tang,
                        p.MoTaGiuong,
                        p.DienTich,
                        p.TinhTrang,
                        p.HinhAnh,
                        p.TienNghi,
                        p.GhiChu,
                        l.TenLoai,
                        l.GiaMotDem,
                        l.SoNguoiToiDa
                    FROM Phong p
                    JOIN LoaiPhong l ON p.MaLoai = l.MaLoai
                    WHERE p.MaPhong = @id";

                DataTable dt = DatabaseHelper.ExecuteQuery(sql, new[] { new SqlParameter("@id", _maPhong) });
                if (dt.Rows.Count == 0) return;

                _phongData = dt.Rows[0];

                string soPhong = _phongData["SoPhong"].ToString();
                string tenLoai = _phongData["TenLoai"].ToString();
                decimal gia = Convert.ToDecimal(_phongData["GiaMotDem"]);
                int tang = Convert.ToInt32(_phongData["Tang"]);
                int soNguoi = Convert.ToInt32(_phongData["SoNguoiToiDa"]);
                string dienTich = _phongData["DienTich"] == DBNull.Value ? "—" : Convert.ToDecimal(_phongData["DienTich"]).ToString("0.##");
                string moTaGiuong = _phongData["MoTaGiuong"] == DBNull.Value ? "Chưa có thông tin" : _phongData["MoTaGiuong"].ToString();
                string tinhTrang = _phongData["TinhTrang"].ToString();
                string hinhAnh = _phongData["HinhAnh"] == DBNull.Value ? null : _phongData["HinhAnh"].ToString();
                string tienNghi = _phongData["TienNghi"] == DBNull.Value ? null : _phongData["TienNghi"].ToString();
                string ghiChu = _phongData["GhiChu"] == DBNull.Value ? null : _phongData["GhiChu"].ToString();

                lblTenPhong.Text = $"PHÒNG {soPhong} • {tenLoai.ToUpper()}";
                lblGiaPhong.Text = $"{gia:N0} đ / đêm";

                // Đổ 4 thẻ thông số vào lưới 2x2
                pnlBadges.Controls.Clear();
                var gridSpecs = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 2,
                    RowCount = 2,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty,
                    BackColor = Color.Transparent
                };
                gridSpecs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                gridSpecs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                gridSpecs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
                gridSpecs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

                bool hoatDong = string.Equals(tinhTrang, "Hoạt động", StringComparison.OrdinalIgnoreCase);
                Color statusColor = hoatDong ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
                string statusIconName = hoatDong ? "check-circle" : "x-circle";

                gridSpecs.Controls.Add(TaoTheThongSo("layers", "TẦNG VỊ TRÍ", $"Tầng {tang} ({tang}F)", UITheme.DarkNavy, new Padding(0, 0, 6, 6)), 0, 0);
                gridSpecs.Controls.Add(TaoTheThongSo("maximize", "DIỆN TÍCH PHÒNG", $"{dienTich} m²", UITheme.DarkNavy, new Padding(6, 0, 0, 6)), 1, 0);
                gridSpecs.Controls.Add(TaoTheThongSo("users", "SỨC CHỨA TỐI ĐA", $"Tối đa {soNguoi} khách", UITheme.DarkNavy, new Padding(0, 6, 6, 0)), 0, 1);
                gridSpecs.Controls.Add(TaoTheThongSo(statusIconName, "TRẠNG THÁI HIỆN TẠI", tinhTrang, statusColor, new Padding(6, 6, 0, 0)), 1, 1);
                pnlBadges.Controls.Add(gridSpecs);

                lblMoTaGiuong.Text = $"• Quy cách giường: {moTaGiuong}";
                lblGhiChu.Text = string.IsNullOrWhiteSpace(ghiChu)
                    ? "• Ghi chú: Phòng luôn được khử khuẩn sạch sẽ trước khi đón khách."
                    : $"• Ghi chú: {ghiChu}";

                // Tiện nghi chips (tự động điền tiện nghi tiêu chuẩn theo hạng phòng nếu cột TienNghi chưa nhập)
                pnlTienNghiChips.Controls.Clear();
                string effectiveTienNghi = string.IsNullOrWhiteSpace(tienNghi)
                    ? LayTienNghiMacDinhTheoLoai(tenLoai)
                    : tienNghi;
                string[] chips = effectiveTienNghi.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string chip in chips)
                {
                    pnlTienNghiChips.Controls.Add(TaoChipTiTienNghi(chip.Trim()));
                }

                // Tải hình ảnh
                LoadHinhAnhPhong(hinhAnh, tenLoai);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tải thông tin phòng: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static Panel TaoTheThongSo(string iconName, string caption, string value, Color valueColor, Padding margin)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = margin,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 8);
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1F);
                e.Graphics.DrawPath(pen, path);
            };

            var lblCaption = new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = UITheme.TextMuted,
                Location = new Point(12, 8),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblCaption, iconName, null, 13, valueColor == UITheme.DarkNavy ? UITheme.PrimaryBlue : valueColor);

            var lblValue = new Label
            {
                Text = value,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = valueColor,
                Location = new Point(12, 28),
                AutoSize = true
            };

            card.Controls.Add(lblCaption);
            card.Controls.Add(lblValue);
            return card;
        }

        private static Label TaoChipTiTienNghi(string text)
        {
            var lbl = new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61),
                BackColor = Color.FromArgb(220, 252, 231),
                AutoSize = true,
                Padding = new Padding(10, 6, 10, 6),
                Margin = new Padding(0, 0, 8, 8)
            };
            SvgIconHelper.SetLabel(lbl, "check", null, 13, Color.FromArgb(21, 128, 61));
            lbl.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 6);
                using var pen = new Pen(Color.FromArgb(187, 247, 208), 1F);
                e.Graphics.DrawPath(pen, path);
            };
            return lbl;
        }

        private static Bitmap TaoAnhCoverBoGoc(Image src, int targetW, int targetH, int radius,
            string overlayBadge = null, bool isSelectedThumb = false, bool isThumb = false)
        {
            var bmp = new Bitmap(targetW, targetH);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            var rect = new Rectangle(0, 0, targetW - 1, targetH - 1);
            using var clipPath = UITheme.GetRoundedRectPath(rect, radius);
            g.SetClip(clipPath);

            double scaleX = (double)targetW / src.Width;
            double scaleY = (double)targetH / src.Height;
            double scale = Math.Max(scaleX, scaleY);

            int drawW = (int)Math.Ceiling(src.Width * scale);
            int drawH = (int)Math.Ceiling(src.Height * scale);
            int drawX = (targetW - drawW) / 2;
            int drawY = (targetH - drawH) / 2;

            g.DrawImage(src, new Rectangle(drawX, drawY, drawW, drawH));

            if (!string.IsNullOrWhiteSpace(overlayBadge))
            {
                // Phủ lớp mờ nhẹ đáy ảnh chính để hiển thị số thứ tự & tên góc chụp
                int barH = 38;
                var gradRect = new Rectangle(0, targetH - barH - 12, targetW, barH + 13);
                using (var grad = new LinearGradientBrush(gradRect,
                    Color.FromArgb(0, 15, 23, 42),
                    Color.FromArgb(195, 15, 23, 42),
                    LinearGradientMode.Vertical))
                {
                    g.FillRectangle(grad, gradRect);
                }
                using var fCap = new Font("Segoe UI", 8.8F, FontStyle.Bold);
                using var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
                using var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                g.DrawString(overlayBadge, fCap, Brushes.White,
                    new RectangleF(14, targetH - 32, targetW - 110, 26), sfLeft);
                using var fHint = new Font("Segoe UI", 7.8F, FontStyle.Regular);
                using var hintBrush = new SolidBrush(Color.FromArgb(226, 232, 240));
                g.DrawString("Bấm để xem góc khác ›", fHint, hintBrush,
                    new RectangleF(targetW - 145, targetH - 32, 132, 26), sfRight);
            }
            else if (isThumb && !isSelectedThumb)
            {
                using var dim = new SolidBrush(Color.FromArgb(42, 15, 23, 42));
                g.FillRectangle(dim, 0, 0, targetW, targetH);
            }

            g.ResetClip();

            Color borderCol = isSelectedThumb ? UITheme.PrimaryOrange : UITheme.BorderColor;
            float borderW = isSelectedThumb ? 2.6F : 1.2F;
            var borderRect = isSelectedThumb
                ? new Rectangle(1, 1, targetW - 3, targetH - 3)
                : rect;
            using var borderPath = UITheme.GetRoundedRectPath(borderRect, radius);
            using var borderPen = new Pen(borderCol, borderW);
            g.DrawPath(borderPen, borderPath);
            return bmp;
        }

        private void ClearGalleryBitmaps()
        {
            picHinhAnh.Image?.Dispose();
            picHinhAnh.Image = null;
            foreach (var pb in _thumbBoxes)
            {
                pb.Image?.Dispose();
                pb.Image = null;
            }
            _thumbBoxes.Clear();
            pnlThumbStrip?.Controls.Clear();
            foreach (var item in _galleryItems)
            {
                item.Raw?.Dispose();
            }
            _galleryItems.Clear();
        }

        private static readonly ConcurrentDictionary<string, Bitmap> ListThumbCache = new(StringComparer.OrdinalIgnoreCase);

        public static void InvalidateThumbnailCache()
        {
            foreach (var kv in ListThumbCache)
            {
                if (ListThumbCache.TryRemove(kv.Key, out var bmp))
                {
                    try { bmp?.Dispose(); } catch { }
                }
            }
        }

        public static string LayTienNghiMacDinhTheoLoai(string tenLoai)
        {
            string l = (tenLoai ?? "").ToLowerInvariant();
            if (l.Contains("president") || l.Contains("penthouse") || l.Contains("vip"))
                return "Hồ bơi vô cực riêng, Phòng khách Panorama, Bồn tắm Jacuzzi, Smart TV 75 inch, Quầy Bar & Bếp riêng, Quản gia 24/7";
            if (l.Contains("ocean") || l.Contains("executive"))
                return "Phòng khách view biển toàn cảnh, Sofa cao cấp, Bồn tắm đá cẩm thạch, Smart TV 65 inch, Máy pha Espresso, Minibar";
            if (l.Contains("suite"))
                return "Phòng khách riêng biệt, Giường King cao cấp, Smart TV 65 inch, Máy pha cà phê, Phòng tắm vách kính, Két sắt an toàn";
            if (l.Contains("deluxe") || l.Contains("family") || l.Contains("gia đình"))
                return "Wifi 6 tốc độ cao, Smart TV 55 inch, Ghế sofa thư giãn, Minibar, Phòng tắm đá Marble, Điều hòa 2 chiều";
            return "Wifi 6 tốc độ cao, Smart TV 43 inch, Điều hòa 2 chiều, Bàn làm việc, Tủ lạnh mini, Bình đun siêu tốc";
        }

        public static string[] LayBoAnhChuanTheoLoai(string tenLoai)
        {
            string loaiLower = (tenLoai ?? "").ToLowerInvariant();
            if (loaiLower.Contains("president") || loaiLower.Contains("penthouse") || loaiLower.Contains("vip"))
            {
                return new[]
                {
                    @"RoomImages\room_penthouse_vip.jpg",
                    @"RoomImages\room_ocean_lounge.jpg",
                    @"RoomImages\room_suite.jpg",
                    @"RoomImages\room_bathroom.jpg"
                };
            }
            if (loaiLower.Contains("ocean") || loaiLower.Contains("executive"))
            {
                return new[]
                {
                    @"RoomImages\room_ocean_lounge.jpg",
                    @"RoomImages\room_suite.jpg",
                    @"RoomImages\room_bathroom.jpg",
                    @"RoomImages\room_desk_minibar.jpg"
                };
            }
            if (loaiLower.Contains("suite"))
            {
                return new[]
                {
                    @"RoomImages\room_suite.jpg",
                    @"RoomImages\room_ocean_lounge.jpg",
                    @"RoomImages\room_bathroom.jpg",
                    @"RoomImages\room_desk_minibar.jpg"
                };
            }
            if (loaiLower.Contains("deluxe") || loaiLower.Contains("family") || loaiLower.Contains("gia đình"))
            {
                return new[]
                {
                    @"RoomImages\room_deluxe.jpg",
                    @"RoomImages\room_bathroom.jpg",
                    @"RoomImages\room_desk_minibar.jpg",
                    @"RoomImages\room_ocean_lounge.jpg"
                };
            }
            return new[]
            {
                @"RoomImages\room_standard.jpg",
                @"RoomImages\room_bathroom.jpg",
                @"RoomImages\room_desk_minibar.jpg",
                @"RoomImages\room_deluxe.jpg"
            };
        }

        public static Bitmap GetRoomListThumbnail(string rawHinhAnh, string tenLoai, int width = 68, int height = 42)
        {
            string key = $"{rawHinhAnh ?? ""}|{tenLoai ?? ""}|{width}x{height}";
            if (ListThumbCache.TryGetValue(key, out Bitmap cached) && cached != null)
                return cached;

            var sources = BuildGallerySources(rawHinhAnh, tenLoai);
            Bitmap rawBmp = null;
            foreach (var s in sources)
            {
                if (TryLoadImmediateBitmap(s.Source, out rawBmp) && rawBmp != null)
                    break;
            }
            if (rawBmp == null)
            {
                string fallbackBuiltIn = LayBoAnhChuanTheoLoai(tenLoai)[0];
                if (!TryLoadImmediateBitmap(fallbackBuiltIn, out rawBmp))
                    rawBmp = TaoAnhMinhHoaOffline(0, tenLoai);
            }

            Bitmap thumb = TaoAnhCoverBoGoc(rawBmp, width, height, 6);
            rawBmp.Dispose();
            ListThumbCache[key] = thumb;
            return thumb;
        }

        private static List<(string Source, string Caption, bool IsCustom)> BuildGallerySources(string rawHinhAnh, string tenLoai)
        {
            string[] builtInPhotos = LayBoAnhChuanTheoLoai(tenLoai);

            string[] captions =
            {
                "Không gian phòng ngủ & nội thất chính",
                "Phòng tắm đá cẩm thạch & tiện nghi",
                "Khu bàn làm việc, TV & Minibar",
                "Không gian thư giãn & ánh sáng tự nhiên"
            };

            var builtInSet = new HashSet<string>(
                builtInPhotos.Select(Path.GetFileName),
                StringComparer.OrdinalIgnoreCase);

            var list = new List<(string Source, string Caption, bool IsCustom)>();
            if (!string.IsNullOrWhiteSpace(rawHinhAnh))
            {
                var customParts = ParseCustomPhotoList(rawHinhAnh);
                for (int i = 0; i < customParts.Count && list.Count < 6; i++)
                {
                    string part = customParts[i];
                    // Bỏ qua link mẫu Unsplash mặc định cũ để ưu tiên bộ ảnh thực tế HD nhúng sẵn tải tức thì 0ms
                    if (part.Contains("images.unsplash.com", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string fn = Path.GetFileName(part);
                    bool isUserCustom = string.IsNullOrEmpty(fn) || !builtInSet.Contains(fn);
                    string cap = isUserCustom
                        ? $"Ảnh thực tế phòng (Góc {list.Count + 1})"
                        : captions[list.Count % captions.Length];
                    list.Add((part, cap, isUserCustom));
                }
            }

            foreach (string photo in builtInPhotos)
            {
                if (list.Count >= 4) break;
                string fn = Path.GetFileName(photo);
                if (list.Any(x => string.Equals(Path.GetFileName(x.Source), fn, StringComparison.OrdinalIgnoreCase)))
                    continue;
                list.Add((photo, captions[list.Count % captions.Length], false));
            }

            return list;
        }

        private static List<string> ParseCustomPhotoList(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new List<string>();
            return raw
                .Split(new[] { ';', '|', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string CopyRoomPhotoToLocalLibrary(string sourceFilePath)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
                return sourceFilePath;
            try
            {
                string ext = Path.GetExtension(sourceFilePath);
                string fileName = $"room_{DateTime.Now:yyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}{ext}";

                string runtimeDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RoomImages");
                Directory.CreateDirectory(runtimeDir);
                string destRuntime = Path.Combine(runtimeDir, fileName);
                File.Copy(sourceFilePath, destRuntime, overwrite: true);

                // Đồng bộ thêm vào thư mục RoomImages cấp dự án (nếu đang chạy trong bin/Debug hoặc bin/Release) để giữ ảnh lâu dài qua các lần Clean/Rebuild
                try
                {
                    var parent = Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
                    for (int depth = 0; depth < 4 && parent != null; depth++, parent = parent.Parent)
                    {
                        if (File.Exists(Path.Combine(parent.FullName, "QuanLyKhachSan.csproj")))
                        {
                            string projImgDir = Path.Combine(parent.FullName, "RoomImages");
                            Directory.CreateDirectory(projImgDir);
                            File.Copy(sourceFilePath, Path.Combine(projImgDir, fileName), overwrite: true);
                            break;
                        }
                    }
                }
                catch { }

                return Path.Combine("RoomImages", fileName);
            }
            catch
            {
                return sourceFilePath;
            }
        }

        private static string ResolveLocalPhotoPath(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return null;

            if (File.Exists(source)) return source;

            string relBase = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, source);
            if (File.Exists(relBase)) return relBase;

            string fileName = Path.GetFileName(source);
            if (!string.IsNullOrEmpty(fileName))
            {
                string inRuntime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RoomImages", fileName);
                if (File.Exists(inRuntime)) return inRuntime;

                var parent = Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
                for (int depth = 0; depth < 4 && parent != null; depth++, parent = parent.Parent)
                {
                    string candidate = Path.Combine(parent.FullName, "RoomImages", fileName);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return null;
        }

        private static bool TryDecodeBitmap(byte[] bytes, out Bitmap bmp)
        {
            bmp = null;
            if (bytes == null || bytes.Length < 16) return false;
            try
            {
                using var ms = new MemoryStream(bytes);
                using var goc = Image.FromStream(ms);
                bmp = new Bitmap(goc);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryLoadEmbeddedRoomBitmap(string source, out Bitmap bmp)
        {
            bmp = null;
            string fileName = Path.GetFileName(source ?? "");
            if (string.IsNullOrEmpty(fileName)) return false;

            string cacheKey = "embedded::" + fileName;
            if (ImageBytesCache.TryGetValue(cacheKey, out byte[] cachedBytes) && TryDecodeBitmap(cachedBytes, out bmp))
                return true;

            try
            {
                var asm = typeof(frmChiTietPhongModal).Assembly;
                string resName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(n, fileName, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(resName))
                {
                    using var stream = asm.GetManifestResourceStream(resName);
                    if (stream != null)
                    {
                        using var ms = new MemoryStream();
                        stream.CopyTo(ms);
                        byte[] bytes = ms.ToArray();
                        ImageBytesCache[cacheKey] = bytes;
                        return TryDecodeBitmap(bytes, out bmp);
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool TryLoadImmediateBitmap(string source, out Bitmap bmp)
        {
            bmp = null;
            if (string.IsNullOrWhiteSpace(source)) return false;

            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                string normalized = NormalizeImageUrl(source);
                if (ImageBytesCache.TryGetValue(normalized, out byte[] cached) && TryDecodeBitmap(cached, out bmp))
                    return true;
                if (ImageBytesCache.TryGetValue(source, out byte[] cachedRaw) && TryDecodeBitmap(cachedRaw, out bmp))
                    return true;
                return false;
            }

            if (TryLoadEmbeddedRoomBitmap(source, out bmp))
                return true;

            string localPath = ResolveLocalPhotoPath(source);
            if (localPath != null)
            {
                try
                {
                    byte[] fileBytes = File.ReadAllBytes(localPath);
                    return TryDecodeBitmap(fileBytes, out bmp);
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }

        private static string NormalizeImageUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return url;
            // Đảm bảo Unsplash luôn trả về JPEG chuẩn thay vì WebP để GDI+ giải mã 100% thành công
            if (url.Contains("images.unsplash.com", StringComparison.OrdinalIgnoreCase) &&
                url.Contains("auto=format", StringComparison.OrdinalIgnoreCase))
            {
                return url.Replace("auto=format", "fm=jpg", StringComparison.OrdinalIgnoreCase);
            }
            return url;
        }

        private static async Task<Bitmap> FetchRemoteBitmapOrNullAsync(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            if (!source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return null;

            try
            {
                string url = NormalizeImageUrl(source);
                if (!ImageBytesCache.TryGetValue(url, out byte[] bytes))
                {
                    bytes = await httpClient.GetByteArrayAsync(url);
                    ImageBytesCache[url] = bytes;
                }
                if (TryDecodeBitmap(bytes, out Bitmap decoded))
                    return decoded;
            }
            catch
            {
                // Giữ nguyên ảnh minh họa kiến trúc phòng đang hiển thị sẵn
            }
            return null;
        }

        private static Bitmap TaoAnhMinhHoaOffline(int angleIndex, string tenLoai = null)
        {
            const int W = 640, H = 420;
            var bmp = new Bitmap(W, H);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int mode = Math.Abs(angleIndex) % 4;
            Color[][] wallPalettes =
            {
                new[] { Color.FromArgb(245, 240, 232), Color.FromArgb(226, 216, 203) }, // Phòng ngủ ấm áp
                new[] { Color.FromArgb(236, 244, 246), Color.FromArgb(207, 224, 229) }, // Phòng tắm đá cẩm thạch
                new[] { Color.FromArgb(243, 237, 228), Color.FromArgb(219, 208, 194) }, // Góc sofa cửa sổ
                new[] { Color.FromArgb(238, 241, 246), Color.FromArgb(214, 221, 232) }  // Bàn làm việc & TV
            };
            var wp = wallPalettes[mode];
            using (var wallBr = new LinearGradientBrush(new Rectangle(0, 0, W, 290), wp[0], wp[1], 90f))
                g.FillRectangle(wallBr, 0, 0, W, 290);

            // Sàn gỗ / đá cao cấp
            Color floorTop = mode == 1 ? Color.FromArgb(203, 213, 225) : Color.FromArgb(168, 132, 98);
            Color floorBot = mode == 1 ? Color.FromArgb(148, 163, 184) : Color.FromArgb(120, 88, 60);
            using (var floorBr = new LinearGradientBrush(new Rectangle(0, 286, W, H - 286), floorTop, floorBot, 90f))
                g.FillRectangle(floorBr, 0, 286, W, H - 286);
            using (var baseboard = new SolidBrush(Color.FromArgb(250, 250, 249)))
                g.FillRectangle(baseboard, 0, 282, W, 7);

            if (mode == 0)
            {
                // Góc 1: Phòng ngủ chính (Khung tranh + Đầu giường bọc nệm + Giường đôi + 2 Đèn ngủ ấm)
                using (var artFrame = new Pen(Color.FromArgb(146, 108, 68), 4f))
                using (var artFill = new LinearGradientBrush(new Rectangle(245, 44, 150, 74), Color.FromArgb(251, 191, 36), Color.FromArgb(30, 58, 138), 35f))
                {
                    g.FillRectangle(artFill, 245, 44, 150, 74);
                    g.DrawRectangle(artFrame, 245, 44, 150, 74);
                }
                // Quầng sáng đèn ngủ 2 bên
                using (var lampGlow = new SolidBrush(Color.FromArgb(55, 251, 191, 36)))
                {
                    g.FillEllipse(lampGlow, 74, 130, 110, 110);
                    g.FillEllipse(lampGlow, 456, 130, 110, 110);
                }
                // Đầu giường gỗ & nệm
                using (var hb = new SolidBrush(Color.FromArgb(71, 51, 37)))
                    g.FillRectangle(hb, 165, 148, 310, 96);
                using (var hbPad = new SolidBrush(Color.FromArgb(108, 84, 66)))
                    g.FillRectangle(hbPad, 179, 160, 282, 74);
                // 2 Gối trắng
                using (var pillow = new SolidBrush(Color.White))
                {
                    g.FillRectangle(pillow, 198, 206, 108, 34);
                    g.FillRectangle(pillow, 334, 206, 108, 34);
                }
                // Đệm trắng & tấm phủ cam đất sang trọng
                using (var sheet = new SolidBrush(Color.FromArgb(252, 252, 250)))
                    g.FillRectangle(sheet, 150, 234, 340, 86);
                using (var runner = new SolidBrush(Color.FromArgb(217, 119, 6)))
                    g.FillRectangle(runner, 150, 276, 340, 34);
                using (var bedBase = new SolidBrush(Color.FromArgb(56, 40, 29)))
                    g.FillRectangle(bedBase, 144, 316, 352, 24);
                // 2 Tab đầu giường & chụp đèn
                using (var stand = new SolidBrush(Color.FromArgb(71, 51, 37)))
                using (var shade = new SolidBrush(Color.FromArgb(254, 243, 199)))
                {
                    g.FillRectangle(stand, 96, 252, 44, 62);
                    g.FillRectangle(stand, 500, 252, 44, 62);
                    g.FillPolygon(shade, new[] { new Point(104, 184), new Point(132, 184), new Point(140, 214), new Point(96, 214) });
                    g.FillPolygon(shade, new[] { new Point(508, 184), new Point(536, 184), new Point(544, 214), new Point(500, 214) });
                }
            }
            else if (mode == 1)
            {
                // Góc 2: Phòng tắm đá Marble & Gương LED tròn + Bồn tắm / Lavabo
                using (var glass = new SolidBrush(Color.FromArgb(65, 186, 230, 253)))
                    g.FillRectangle(glass, 390, 40, 200, 245);
                using (var glassPen = new Pen(Color.FromArgb(148, 163, 184), 2f))
                    g.DrawRectangle(glassPen, 390, 40, 200, 245);
                using (var shower = new Pen(Color.FromArgb(71, 85, 105), 4f))
                {
                    g.DrawLine(shower, 535, 55, 535, 165);
                    g.DrawLine(shower, 495, 55, 535, 55);
                }
                // Viền LED gương tròn
                using (var ledGlow = new Pen(Color.FromArgb(160, 253, 224, 71), 8f))
                    g.DrawEllipse(ledGlow, 134, 66, 124, 124);
                using (var mirror = new LinearGradientBrush(new Rectangle(138, 70, 116, 116), Color.FromArgb(224, 242, 254), Color.FromArgb(186, 230, 253), 45f))
                    g.FillEllipse(mirror, 138, 70, 116, 116);
                // Bàn đá Lavabo & chậu sứ trắng
                using (var vanity = new SolidBrush(Color.FromArgb(71, 85, 105)))
                    g.FillRectangle(vanity, 88, 226, 220, 68);
                using (var counter = new SolidBrush(Color.White))
                {
                    g.FillRectangle(counter, 82, 218, 232, 12);
                    g.FillRectangle(counter, 152, 198, 88, 22);
                }
            }
            else if (mode == 2)
            {
                // Góc 3: Cửa sổ panorama ánh nắng & Ghế Sofa thư giãn + Rèm cửa
                using (var sky = new LinearGradientBrush(new Rectangle(170, 46, 300, 196), Color.FromArgb(125, 211, 252), Color.FromArgb(254, 215, 170), 90f))
                    g.FillRectangle(sky, 170, 46, 300, 196);
                using (var winPen = new Pen(Color.White, 6f))
                {
                    g.DrawRectangle(winPen, 170, 46, 300, 196);
                    g.DrawLine(winPen, 320, 46, 320, 242);
                }
                using (var curtain = new SolidBrush(Color.FromArgb(180, 120, 83, 55)))
                {
                    g.FillRectangle(curtain, 126, 38, 48, 248);
                    g.FillRectangle(curtain, 466, 38, 48, 248);
                }
                // Sofa băng & bàn trà
                using (var sofa = new SolidBrush(Color.FromArgb(30, 58, 138)))
                {
                    g.FillRectangle(sofa, 190, 232, 190, 74);
                    g.FillRectangle(sofa, 176, 252, 218, 56);
                }
                using (var cushion = new SolidBrush(Color.FromArgb(234, 88, 12)))
                    g.FillRectangle(cushion, 206, 244, 44, 34);
                using (var table = new SolidBrush(Color.FromArgb(92, 64, 42)))
                    g.FillRectangle(table, 422, 276, 86, 40);
            }
            else
            {
                // Góc 4: Khu bàn làm việc, Smart TV màn hình phẳng & Minibar
                using (var tvBezel = new SolidBrush(Color.FromArgb(15, 23, 42)))
                    g.FillRectangle(tvBezel, 190, 62, 260, 140);
                using (var tvScreen = new LinearGradientBrush(new Rectangle(198, 70, 244, 124), Color.FromArgb(30, 64, 175), Color.FromArgb(15, 23, 42), 35f))
                    g.FillRectangle(tvScreen, 198, 70, 244, 124);
                using (var fTv = new Font("Segoe UI", 10F, FontStyle.Bold))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("AN NHIÊN SMART HOSPITALITY", fTv, Brushes.LightSkyBlue, new RectangleF(198, 70, 244, 124), sf);

                using (var desk = new SolidBrush(Color.FromArgb(82, 58, 40)))
                {
                    g.FillRectangle(desk, 130, 234, 380, 16);
                    g.FillRectangle(desk, 144, 250, 20, 68);
                    g.FillRectangle(desk, 410, 250, 88, 68);
                }
            }

            // Nhãn góc trên tinh tế
            string badgeText = string.IsNullOrWhiteSpace(tenLoai)
                ? "AN NHIÊN HOTEL"
                : $"AN NHIÊN HOTEL • {tenLoai.ToUpper()}";
            using (var pillBr = new SolidBrush(Color.FromArgb(175, 15, 23, 42)))
                g.FillRectangle(pillBr, 16, 16, 260, 28);
            using (var fBadge = new Font("Segoe UI", 8.5F, FontStyle.Bold))
                g.DrawString(badgeText, fBadge, Brushes.Orange, new PointF(26, 21));

            return bmp;
        }

        private void LoadHinhAnhPhong(string urlOrPath, string tenLoai)
        {
            int gen = ++_loadGeneration;
            ClearGalleryBitmaps();
            lblLoadingHinhAnh.Visible = false;

            var sources = BuildGallerySources(urlOrPath, tenLoai);
            if (sources.Count == 0)
            {
                _galleryItems.Add((TaoAnhMinhHoaOffline(0, tenLoai), "Không gian giường ngủ chính", "", false));
                DungDaiThumbnail();
                ChonAnhGallery(0);
                return;
            }

            var pendingRemote = new List<(int Index, string Source)>();
            string[] fallbackPhotos = LayBoAnhChuanTheoLoai(tenLoai);
            for (int i = 0; i < sources.Count; i++)
            {
                var src = sources[i];
                if (TryLoadImmediateBitmap(src.Source, out Bitmap immediateBmp))
                {
                    _galleryItems.Add((immediateBmp, src.Caption, src.Source, src.IsCustom));
                }
                else
                {
                    // Dùng ngay ảnh chụp thực tế nhúng sẵn trong bộ nhớ trong lúc chờ tải URL tùy chỉnh
                    if (!TryLoadEmbeddedRoomBitmap(fallbackPhotos[i % fallbackPhotos.Length], out Bitmap fallbackRealBmp))
                        fallbackRealBmp = TaoAnhMinhHoaOffline(i, tenLoai);

                    _galleryItems.Add((fallbackRealBmp, src.Caption, src.Source, src.IsCustom));
                    if (src.Source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        src.Source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingRemote.Add((i, src.Source));
                    }
                }
            }

            DungDaiThumbnail();
            ChonAnhGallery(0);

            foreach (var item in pendingRemote)
            {
                _ = CapNhatAnhTuMangAsync(gen, item.Index, item.Source);
            }
        }

        private async Task CapNhatAnhTuMangAsync(int gen, int slotIndex, string url)
        {
            Bitmap downloaded = await FetchRemoteBitmapOrNullAsync(url);
            if (downloaded == null) return;

            if (IsDisposed || Disposing || gen != _loadGeneration || slotIndex < 0 || slotIndex >= _galleryItems.Count)
            {
                downloaded.Dispose();
                return;
            }

            var old = _galleryItems[slotIndex];
            _galleryItems[slotIndex] = (downloaded, old.Caption, old.Source, old.IsCustom);
            old.Raw?.Dispose();

            // Cập nhật lại đúng ô thumbnail và ảnh chính (nếu đang chọn đúng ô này)
            if (slotIndex < _thumbBoxes.Count)
            {
                var pb = _thumbBoxes[slotIndex];
                var oldThumb = pb.Image;
                pb.Image = TaoAnhCoverBoGoc(downloaded, pb.Width, pb.Height, 8, null, slotIndex == _selectedPhotoIndex, isThumb: true);
                oldThumb?.Dispose();
            }

            if (slotIndex == _selectedPhotoIndex)
            {
                int w = Math.Max(100, picHinhAnh.Width > 0 ? picHinhAnh.Width : 448);
                int h = Math.Max(100, picHinhAnh.Height > 0 ? picHinhAnh.Height : 272);
                string badge = $"{_selectedPhotoIndex + 1}/{_galleryItems.Count}  •  {old.Caption}";
                var oldMain = picHinhAnh.Image;
                picHinhAnh.Image = TaoAnhCoverBoGoc(downloaded, w, h, 12, badge);
                oldMain?.Dispose();
            }
        }

        private void DungDaiThumbnail()
        {
            pnlThumbStrip.Controls.Clear();
            _thumbBoxes.Clear();

            int count = Math.Min(_galleryItems.Count, 6);
            if (count <= 0) return;

            const int stripW = 448;
            const int thumbH = 68;
            const int gap = 8;
            int thumbW = (stripW - (count - 1) * gap) / count;

            for (int i = 0; i < count; i++)
            {
                int idx = i;
                var pb = new PictureBox
                {
                    Location = new Point(i * (thumbW + gap), 0),
                    Size = new Size(thumbW, thumbH),
                    SizeMode = PictureBoxSizeMode.Normal,
                    BackColor = Color.Transparent,
                    Cursor = Cursors.Hand
                };
                pb.Click += (_, __) => ChonAnhGallery(idx);
                pnlThumbStrip.Controls.Add(pb);
                _thumbBoxes.Add(pb);
            }
        }

        private void ChonAnhGallery(int index)
        {
            if (_galleryItems.Count == 0) return;
            _selectedPhotoIndex = Math.Max(0, Math.Min(index, _galleryItems.Count - 1));

            var current = _galleryItems[_selectedPhotoIndex];
            int w = Math.Max(100, picHinhAnh.Width > 0 ? picHinhAnh.Width : 448);
            int h = Math.Max(100, picHinhAnh.Height > 0 ? picHinhAnh.Height : 272);
            string badge = $"{_selectedPhotoIndex + 1}/{_galleryItems.Count}  •  {current.Caption}";

            var oldMain = picHinhAnh.Image;
            picHinhAnh.Image = TaoAnhCoverBoGoc(current.Raw, w, h, 12, badge);
            oldMain?.Dispose();

            for (int i = 0; i < _thumbBoxes.Count; i++)
            {
                var pb = _thumbBoxes[i];
                var oldThumb = pb.Image;
                pb.Image = TaoAnhCoverBoGoc(_galleryItems[i].Raw, pb.Width, pb.Height, 8, null, i == _selectedPhotoIndex, isThumb: true);
                oldThumb?.Dispose();
            }

            if (btnGoAnhAdmin != null)
            {
                btnGoAnhAdmin.Enabled = current.IsCustom;
            }
        }

        private void MoHopThoaiThemAnhAdmin()
        {
            if (!Session.LaAdmin || _phongData == null) return;
            string soPhong = _phongData["SoPhong"].ToString();

            using var dlg = new Form
            {
                AutoScaleMode = AutoScaleMode.None,
                Text = $"Thêm hình ảnh cho Phòng {soPhong}",
                ClientSize = new Size(520, 236),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = UITheme.MainFont
            };

            var lblHdr = new Label
            {
                Text = $"THÊM HÌNH ẢNH MỚI — PHÒNG {soPhong}",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(22, 16),
                AutoSize = true
            };
            var lblHint = new Label
            {
                Text = "Chọn trực tiếp nhiều file ảnh từ máy tính hoặc dán đường dẫn URL ảnh trên mạng:",
                Font = new Font("Segoe UI", 8.8F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(22, 42),
                AutoSize = true
            };

            var btnChonMayTinh = new Button
            {
                Text = "Chọn file ảnh từ máy tính (JPG, PNG, BMP)...",
                Location = new Point(22, 74),
                Size = new Size(476, 40),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(239, 246, 255),
                ForeColor = UITheme.PrimaryBlue,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnChonMayTinh.FlatAppearance.BorderColor = Color.FromArgb(191, 219, 254);
            SvgIconHelper.SetButton(btnChonMayTinh, "folder", null, 16, UITheme.PrimaryBlue);

            var pnlUrlBox = new Panel
            {
                Location = new Point(22, 128),
                Size = new Size(356, 36),
                BackColor = Color.White,
                Padding = new Padding(8, 7, 8, 5)
            };
            pnlUrlBox.Paint += (s, e) => UITheme.DrawInputBox(s, e, 6);
            var txtUrl = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5F),
                PlaceholderText = "Hoặc dán link ảnh https://... vào đây"
            };
            pnlUrlBox.Controls.Add(txtUrl);

            var btnThemUrl = new Button
            {
                Text = "Thêm URL",
                Location = new Point(386, 128),
                Size = new Size(112, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryOrange,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.2F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnThemUrl.FlatAppearance.BorderSize = 0;
            SvgIconHelper.SetButton(btnThemUrl, "plus", null, 15, Color.White);

            var btnDongDlg = new Button
            {
                Text = "Đóng",
                Location = new Point(406, 182),
                Size = new Size(92, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.DarkNavy,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDongDlg.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnDongDlg.Click += (_, __) => dlg.Close();

            var newSources = new List<string>();

            btnChonMayTinh.Click += (_, __) =>
            {
                using var ofd = new OpenFileDialog
                {
                    Title = $"Chọn ảnh thực tế cho Phòng {soPhong}",
                    Filter = "Hình ảnh (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                    Multiselect = true
                };
                if (ofd.ShowDialog(dlg) == DialogResult.OK && ofd.FileNames.Length > 0)
                {
                    foreach (string f in ofd.FileNames)
                    {
                        newSources.Add(CopyRoomPhotoToLocalLibrary(f));
                    }
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
            };

            btnThemUrl.Click += (_, __) =>
            {
                string u = txtUrl.Text.Trim();
                if (string.IsNullOrWhiteSpace(u))
                {
                    MessageBox.Show(dlg, "Vui lòng dán đường dẫn URL hình ảnh.", "Thiếu URL", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtUrl.Focus();
                    return;
                }
                newSources.Add(u);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            };

            dlg.Controls.AddRange(new Control[] { lblHdr, lblHint, btnChonMayTinh, pnlUrlBox, btnThemUrl, btnDongDlg });
            if (dlg.ShowDialog(this) != DialogResult.OK || newSources.Count == 0) return;

            try
            {
                string rawOld = _phongData["HinhAnh"] == DBNull.Value ? "" : _phongData["HinhAnh"].ToString();
                var list = ParseCustomPhotoList(rawOld);
                foreach (string s in newSources)
                {
                    if (!list.Contains(s, StringComparer.OrdinalIgnoreCase))
                        list.Insert(0, s); // Đưa ảnh mới thêm lên đầu bộ sưu tập
                }
                if (list.Count > 6) list = list.Take(6).ToList();

                string updatedRaw = string.Join("; ", list);
                DatabaseHelper.ExecuteNonQuery(
                    "UPDATE Phong SET HinhAnh = @anh WHERE MaPhong = @id",
                    new[] { new SqlParameter("@anh", updatedRaw), new SqlParameter("@id", _maPhong) });

                InvalidateThumbnailCache();
                TaiThongTinPhong();
                DialogResult = DialogResult.OK;
                MessageBox.Show(this, $"Đã thêm {newSources.Count} ảnh mới vào bộ sưu tập Phòng {soPhong}!", "Cập nhật ảnh thành công",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Lỗi lưu hình ảnh phòng: " + ex.Message, "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void GoAnhTuyChinhDangXem()
        {
            if (!Session.LaAdmin || _phongData == null || _galleryItems.Count == 0) return;
            var current = _galleryItems[_selectedPhotoIndex];
            if (!current.IsCustom) return;

            string soPhong = _phongData["SoPhong"].ToString();
            if (MessageBox.Show(this,
                $"Bạn có muốn gỡ bức ảnh đang xem khỏi danh sách ảnh riêng của Phòng {soPhong}?",
                "Xác nhận gỡ ảnh", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                string rawOld = _phongData["HinhAnh"] == DBNull.Value ? "" : _phongData["HinhAnh"].ToString();
                var list = ParseCustomPhotoList(rawOld)
                    .Where(x => !string.Equals(x, current.Source, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                object dbVal = list.Count > 0 ? (object)string.Join("; ", list) : DBNull.Value;
                DatabaseHelper.ExecuteNonQuery(
                    "UPDATE Phong SET HinhAnh = @anh WHERE MaPhong = @id",
                    new[] { new SqlParameter("@anh", dbVal), new SqlParameter("@id", _maPhong) });

                InvalidateThumbnailCache();
                TaiThongTinPhong();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Lỗi gỡ hình ảnh phòng: " + ex.Message, "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
