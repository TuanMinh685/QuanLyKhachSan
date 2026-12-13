using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn.DAL;
using Quản_Lý_Khách_Sạn.Models;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmThanhToanModal : Form
    {
        private HoaDonBLL hoaDonBLL = new HoaDonBLL();
        private ChiTietHoaDonDAL chiTietDAL = new ChiTietHoaDonDAL();
        private DichVuDAL dichVuDAL = new DichVuDAL();
        private PhuongThucThanhToanDAL ptttDAL = new PhuongThucThanhToanDAL();
        private VoucherBLL voucherBLL = new VoucherBLL();

        private List<DichVu> danhSachDichVu = new List<DichVu>();
        private DataTable dtChiTietTam = new DataTable();
        private int? maVoucherDaApDung = null;

        public frmThanhToanModal(string maDatPhongMacDinh = null)
        {
            InitializeComponent();
            InitializeComponentCustom();
            UITheme.ApplyTheme(this);
            KhoiTaoBangChiTietTam();
            TaiDanhSachPhuongThucTT();
            TaiDanhSachDichVu();
            TaiDanhSachDatPhong();
            if (!string.IsNullOrEmpty(maDatPhongMacDinh))
            {
                ChonDatPhongTheoMa(maDatPhongMacDinh);
            }
            TinhTongTienTuDong();
        }

        private void InitializeComponentCustom()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "Lập hóa đơn & Quyết toán trả phòng";
            ClientSize = new Size(920, 668);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = UITheme.MainFont;

            // 1. Tiêu đề kèm dải nhấn màu cam - xanh đặc trưng
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 74,
                BackColor = Color.White,
                Padding = new Padding(24, 16, 24, 8)
            };
            pnlHeader.Paint += (s, e) =>
            {
                if (pnlHeader.Width <= 0) return;
                using var topBrush = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(1, pnlHeader.Width), 4),
                    UITheme.PrimaryOrange, UITheme.DarkNavy, LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(topBrush, 0, 0, pnlHeader.Width, 3);
            };

            lblTitle = new Label
            {
                Text = "LẬP HÓA ĐƠN & QUYẾT TOÁN TRẢ PHÒNG",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(24, 15),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblTitle, "credit-card", null, 18, UITheme.PrimaryOrange);

            lblSubtitle = new Label
            {
                Text = "Chọn lượt đặt phòng đang lưu trú, kiểm tra dịch vụ phát sinh, áp dụng mã ưu đãi và thu tiền trả phòng",
                Font = new Font("Segoe UI", 9F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(24, 42),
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

            // 2. Chân trang (thoáng rộng, không cắt chữ ở mọi mức DPI)
            pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 70,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(24, 14, 24, 14)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(UITheme.BorderColor, 1F);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnVNPAYQR = new Button
            {
                Text = "VNPAY-QR",
                Size = new Size(118, 42),
                Location = new Point(24, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 91, 170),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnVNPAYQR.FlatAppearance.BorderSize = 0;
            btnVNPAYQR.Click += btnVNPAYQR_Click;
            SvgIconHelper.SetButton(btnVNPAYQR, "zap", null, 15, Color.White);

            btnMoMo = new Button
            {
                Text = "Ví MoMo",
                Size = new Size(106, 42),
                Location = new Point(150, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(165, 0, 100),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnMoMo.FlatAppearance.BorderSize = 0;
            btnMoMo.Click += btnMoMo_Click;
            SvgIconHelper.SetButton(btnMoMo, "wallet", null, 15, Color.White);

            btnApplePay = new Button
            {
                Text = "Apple Pay",
                Size = new Size(116, 42),
                Location = new Point(264, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(28, 28, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnApplePay.FlatAppearance.BorderSize = 0;
            btnApplePay.Click += btnApplePay_Click;
            SvgIconHelper.SetButton(btnApplePay, "smartphone", null, 15, Color.White);

            btnInHoaDon = new Button
            {
                Text = "In biên lai",
                Size = new Size(114, 42),
                Location = new Point(388, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = UITheme.DarkNavy,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnInHoaDon.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnInHoaDon.Click += btnInHoaDon_Click;
            SvgIconHelper.SetButton(btnInHoaDon, "printer", null, 15, UITheme.DarkNavy);

            btnXacNhan = new Button
            {
                Text = "Xác nhận thu & Trả phòng",
                Size = new Size(256, 42),
                Location = new Point(536, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryOrange,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnXacNhan.FlatAppearance.BorderSize = 0;
            btnXacNhan.Click += btnXacNhan_Click;
            SvgIconHelper.SetButton(btnXacNhan, "credit-card", null, 16, Color.White);

            btnHuy = new Button
            {
                Text = "Đóng",
                Size = new Size(96, 42),
                Location = new Point(800, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = UITheme.TextMuted,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnHuy.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnHuy.Click += (_, __) => Close();
            SvgIconHelper.SetButton(btnHuy, "x", null, 15, UITheme.TextMuted);

            pnlFooter.Controls.Add(btnVNPAYQR);
            pnlFooter.Controls.Add(btnMoMo);
            pnlFooter.Controls.Add(btnApplePay);
            pnlFooter.Controls.Add(btnInHoaDon);
            pnlFooter.Controls.Add(btnXacNhan);
            pnlFooter.Controls.Add(btnHuy);
            Controls.Add(pnlFooter);

            // 3. Khung nội dung chính (bề rộng chuẩn 872px từ x=24 đến x=896)
            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = false,
                Padding = new Padding(24, 14, 24, 14),
                BackColor = Color.White
            };

            // Dòng 1: Mã HĐ + Lựa chọn Đặt phòng
            lblMaHD = TaoNhan(pnlBody, "Mã hóa đơn", 24, 12);
            var pnlMaHDWrap = TaoBox(pnlBody, 24, 33, 224, 36);
            pnlMaHDWrap.BackColor = Color.FromArgb(248, 250, 252);
            txtMaHD = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.8F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                ReadOnly = true,
                BackColor = Color.FromArgb(248, 250, 252),
                Dock = DockStyle.Fill,
                Text = "HD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99)
            };
            pnlMaHDWrap.Controls.Add(txtMaHD);

            lblDatPhong = TaoNhan(pnlBody, "Lượt đặt phòng đang ở (Cần thanh toán) *", 262, 12);
            var pnlDatPhongWrap = TaoBox(pnlBody, 262, 33, 634, 36);
            cboDatPhong = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F)
            };
            cboDatPhong.SelectedIndexChanged += cboDatPhong_SelectedIndexChanged;
            pnlDatPhongWrap.Controls.Add(cboDatPhong);

            // Dòng 2: 3 thẻ tóm tắt tiền phòng / tiền cọc / tiền dịch vụ
            var cardPhong = TaoTheTien(pnlBody, 24, 80, 280, 56,
                Color.FromArgb(248, 250, 252), Color.FromArgb(203, 213, 225), UITheme.DarkNavy,
                "TIỀN THUÊ PHÒNG (VNĐ)", out lblTienPhong, out txtTienPhong, UITheme.DarkNavy);

            var cardCoc = TaoTheTien(pnlBody, 320, 80, 280, 56,
                Color.FromArgb(240, 253, 244), Color.FromArgb(187, 247, 208), Color.FromArgb(22, 163, 74),
                "ĐÃ ĐẶT CỌC / TẠM ỨNG (- VNĐ)", out lblTienCoc, out txtTienCoc, Color.FromArgb(22, 163, 74));

            var cardDV = TaoTheTien(pnlBody, 616, 80, 280, 56,
                Color.FromArgb(255, 247, 237), Color.FromArgb(254, 215, 170), UITheme.PrimaryOrange,
                "TIỀN DỊCH VỤ PHÁT SINH (+ VNĐ)", out lblTienDV, out txtTienDV, UITheme.PrimaryOrange);

            // Dòng 3: Bảng dịch vụ phát sinh
            lblDichVuSection = TaoNhan(pnlBody, "DỊCH VỤ SỬ DỤNG PHÁT SINH (Ăn uống, giặt ủi, đưa đón...):", 24, 148);
            lblDichVuSection.Font = new Font("Segoe UI", 9.2F, FontStyle.Bold);
            lblDichVuSection.ForeColor = UITheme.DarkNavy;
            SvgIconHelper.SetLabel(lblDichVuSection, "bell", null, 15, UITheme.PrimaryOrange);

            var pnlDvWrap = TaoBox(pnlBody, 24, 170, 404, 36);
            cboDichVu = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F),
                FormattingEnabled = true
            };
            cboDichVu.Format += (s, e) =>
            {
                if (e.ListItem is DichVu dv)
                    e.Value = $"{dv.TenDichVu}  ({dv.DonGia:N0} đ/{dv.DonViTinh})";
            };
            pnlDvWrap.Controls.Add(cboDichVu);

            nudSoLuongDV = new NumericUpDown
            {
                Location = new Point(438, 173),
                Size = new Size(76, 32),
                DecimalPlaces = 1,
                Increment = 0.5M,
                Minimum = 0.5M,
                Maximum = 100,
                Value = 1,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center
            };
            pnlBody.Controls.Add(nudSoLuongDV);

            btnThemDV = new Button
            {
                Text = "Thêm dịch vụ",
                Location = new Point(524, 170),
                Size = new Size(132, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnThemDV.FlatAppearance.BorderSize = 0;
            btnThemDV.Click += btnThemDV_Click;
            SvgIconHelper.SetButton(btnThemDV, "plus", null, 14, Color.White);
            pnlBody.Controls.Add(btnThemDV);

            var btnXoaDV = new Button
            {
                Text = "Xóa dòng chọn",
                Location = new Point(664, 170),
                Size = new Size(134, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(254, 242, 242),
                ForeColor = Color.FromArgb(220, 38, 38),
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnXoaDV.FlatAppearance.BorderColor = Color.FromArgb(254, 202, 202);
            SvgIconHelper.SetButton(btnXoaDV, "trash", null, 14, Color.FromArgb(220, 38, 38));
            btnXoaDV.Click += (s, e) =>
            {
                if (dgvChiTietDV.CurrentRow != null && dgvChiTietDV.CurrentRow.Index >= 0 && dgvChiTietDV.CurrentRow.Index < dtChiTietTam.Rows.Count)
                {
                    XoaDongDichVuTai(dgvChiTietDV.CurrentRow.Index);
                }
            };
            pnlBody.Controls.Add(btnXoaDV);

            // Grid chi tiết dịch vụ
            dgvChiTietDV = new DataGridView
            {
                Location = new Point(24, 214),
                Size = new Size(872, 146),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                EnableHeadersVisualStyles = false
            };
            UITheme.StyleModernGrid(dgvChiTietDV);
            dgvChiTietDV.CellDoubleClick += dgvChiTietDV_CellDoubleClick;
            pnlBody.Controls.Add(dgvChiTietDV);

            // Dòng 4: Voucher & PTTT (trải đều 872px, không cắt chữ)
            lblVoucherSection = TaoNhan(pnlBody, "MÃ ƯU ĐÃI (VOUCHER)", 24, 372);
            lblVoucherSection.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
            lblVoucherSection.ForeColor = UITheme.DarkNavy;
            SvgIconHelper.SetLabel(lblVoucherSection, "tag", null, 14, UITheme.PrimaryOrange);

            var pnlVoucherWrap = TaoBox(pnlBody, 24, 394, 178, 36);
            txtVoucherCode = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                CharacterCasing = CharacterCasing.Upper,
                Dock = DockStyle.Fill,
                PlaceholderText = "Nhập mã ưu đãi..."
            };
            pnlVoucherWrap.Controls.Add(txtVoucherCode);

            btnGoiYVoucher = new Button
            {
                Text = "Gợi ý",
                Location = new Point(210, 394),
                Size = new Size(88, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(254, 243, 199),
                ForeColor = Color.FromArgb(180, 83, 9),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnGoiYVoucher.FlatAppearance.BorderColor = Color.FromArgb(253, 230, 138);
            btnGoiYVoucher.Click += btnGoiYVoucher_Click;
            SvgIconHelper.SetButton(btnGoiYVoucher, "lightbulb", null, 14, Color.FromArgb(180, 83, 9));
            pnlBody.Controls.Add(btnGoiYVoucher);

            cmsVoucher = new ContextMenuStrip();

            btnApDungVoucher = new Button
            {
                Text = "Áp dụng",
                Location = new Point(306, 394),
                Size = new Size(106, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(220, 252, 231),
                ForeColor = Color.FromArgb(22, 163, 74),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnApDungVoucher.FlatAppearance.BorderColor = Color.FromArgb(187, 247, 208);
            btnApDungVoucher.Click += btnApDungVoucher_Click;
            SvgIconHelper.SetButton(btnApDungVoucher, "check", null, 14, Color.FromArgb(22, 163, 74));
            pnlBody.Controls.Add(btnApDungVoucher);

            TaoNhan(pnlBody, "Tiền giảm ưu đãi (- VNĐ)", 426, 372);
            var pnlGiamGiaWrap = TaoBox(pnlBody, 426, 394, 180, 36);
            txtTienGiamGia = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74),
                ReadOnly = true,
                BackColor = Color.White,
                Dock = DockStyle.Fill,
                Text = "0",
                TextAlign = HorizontalAlignment.Right
            };
            pnlGiamGiaWrap.Controls.Add(txtTienGiamGia);

            lblPTTT = TaoNhan(pnlBody, "Phương thức thanh toán *", 620, 372);
            var pnlPTTTWrap = TaoBox(pnlBody, 620, 394, 276, 36);
            cboPTTT = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F)
            };
            pnlPTTTWrap.Controls.Add(cboPTTT);

            // Dòng 5: Khung tổng tiền nổi bật
            pnlTongTienBox = new Panel
            {
                Location = new Point(24, 444),
                Size = new Size(872, 64),
                BackColor = Color.FromArgb(255, 247, 237),
                Padding = new Padding(20, 10, 20, 10)
            };
            pnlTongTienBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, pnlTongTienBox.Width - 1, pnlTongTienBox.Height - 1);
                using GraphicsPath path = UITheme.GetRoundedRectPath(rect, 10);
                using Pen pen = new Pen(ColorTranslator.FromHtml("#FB923C"), 1.4F);
                e.Graphics.DrawPath(pen, path);
            };

            lblTongTienTieuDe = new Label
            {
                Text = "TỔNG TIỀN THỰC THU TẠI QUẦY:",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(18, 11),
                AutoSize = true
            };
            var lblCongThuc = new Label
            {
                Text = "Công thức: Tiền phòng + Dịch vụ phát sinh − Giảm giá Voucher − Tiền đã đặt cọc",
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(18, 36),
                AutoSize = true
            };

            lblTongTienHienThi = new Label
            {
                Text = "0 đ",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = UITheme.PrimaryOrange,
                Location = new Point(pnlTongTienBox.Width - 360, 12),
                Size = new Size(340, 40),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            pnlTongTienBox.Controls.Add(lblTongTienTieuDe);
            pnlTongTienBox.Controls.Add(lblCongThuc);
            pnlTongTienBox.Controls.Add(lblTongTienHienThi);
            pnlBody.Controls.Add(pnlTongTienBox);

            Controls.Add(pnlBody);
            pnlBody.BringToFront();
        }

        private static Panel TaoTheTien(Control parent, int x, int y, int w, int h,
            Color bg, Color border, Color accent, string caption, out Label lblOut, out TextBox txtOut, Color valColor)
        {
            var card = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = bg
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 8);
                using var pen = new Pen(border, 1.1f);
                e.Graphics.DrawPath(pen, path);
                using var leftBar = new SolidBrush(accent);
                e.Graphics.FillRectangle(leftBar, 0, 10, 3, card.Height - 20);
            };
            lblOut = new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(12, 7),
                AutoSize = true
            };
            txtOut = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = valColor,
                ReadOnly = true,
                BackColor = bg,
                Location = new Point(12, 26),
                Size = new Size(w - 24, 24),
                Text = "0",
                TextAlign = HorizontalAlignment.Right
            };
            card.Controls.Add(lblOut);
            card.Controls.Add(txtOut);
            parent.Controls.Add(card);
            return card;
        }

        private static Label TaoNhan(Control parent, string text, int x, int y)
        {
            var lbl = new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(x, y),
                AutoSize = true
            };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private static Panel TaoBox(Control parent, int x, int y, int w, int h)
        {
            var pnl = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = Color.White,
                Padding = new Padding(8, 7, 8, 4)
            };
            pnl.Paint += (s, e) => UITheme.DrawInputBox(s, e, 6);
            parent.Controls.Add(pnl);
            return pnl;
        }

        private void KhoiTaoBangChiTietTam()
        {
            dtChiTietTam = new DataTable();
            dtChiTietTam.Columns.Add("Mã DV", typeof(string));
            dtChiTietTam.Columns.Add("Tên Dịch Vụ", typeof(string));
            dtChiTietTam.Columns.Add("SL", typeof(decimal));
            dtChiTietTam.Columns.Add("Đơn Giá", typeof(decimal));
            dtChiTietTam.Columns.Add("Thành Tiền", typeof(decimal));
            dgvChiTietDV.DataSource = dtChiTietTam;

            if (dgvChiTietDV.Columns["Mã DV"] != null)
            {
                dgvChiTietDV.Columns["Mã DV"].FillWeight = 13;
                dgvChiTietDV.Columns["Mã DV"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dgvChiTietDV.Columns["Mã DV"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            if (dgvChiTietDV.Columns["Tên Dịch Vụ"] != null)
            {
                dgvChiTietDV.Columns["Tên Dịch Vụ"].FillWeight = 41;
            }
            if (dgvChiTietDV.Columns["SL"] != null)
            {
                dgvChiTietDV.Columns["SL"].FillWeight = 12;
                dgvChiTietDV.Columns["SL"].DefaultCellStyle.Format = "0.##";
                dgvChiTietDV.Columns["SL"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dgvChiTietDV.Columns["SL"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            if (dgvChiTietDV.Columns["Đơn Giá"] != null)
            {
                dgvChiTietDV.Columns["Đơn Giá"].FillWeight = 17;
                dgvChiTietDV.Columns["Đơn Giá"].DefaultCellStyle.Format = "N0";
                dgvChiTietDV.Columns["Đơn Giá"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                dgvChiTietDV.Columns["Đơn Giá"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            if (dgvChiTietDV.Columns["Thành Tiền"] != null)
            {
                dgvChiTietDV.Columns["Thành Tiền"].FillWeight = 17;
                dgvChiTietDV.Columns["Thành Tiền"].DefaultCellStyle.Format = "N0";
                dgvChiTietDV.Columns["Thành Tiền"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                dgvChiTietDV.Columns["Thành Tiền"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                dgvChiTietDV.Columns["Thành Tiền"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }

        private void TaiDanhSachPhuongThucTT()
        {
            try
            {
                var list = ptttDAL.GetAll().FindAll(x => x.KichHoat);
                cboPTTT.DataSource = list;
                cboPTTT.DisplayMember = "TenPhuongThuc";
                cboPTTT.ValueMember = "MaPhuongThuc";
            }
            catch { }
        }

        private void TaiDanhSachDichVu()
        {
            try
            {
                danhSachDichVu = dichVuDAL.GetAll().FindAll(x => x.TrangThai);
                cboDichVu.DataSource = danhSachDichVu;
                cboDichVu.DisplayMember = "TenDichVu";
                cboDichVu.ValueMember = "MaDichVu";
            }
            catch { }
        }

        public void TaiDanhSachDatPhong()
        {
            try
            {
                var ds = ThanhToanDAL.GetDanhSachChuaThanhToan();
                cboDatPhong.DataSource = ds;
                cboDatPhong.DisplayMember = "HienThi";
                cboDatPhong.ValueMember = "MaDatPhong";

                if (ds.Count > 0)
                {
                    cboDatPhong.SelectedIndex = 0;
                }
                else
                {
                    txtTienPhong.Text = "0";
                    txtTienCoc.Text = "0";
                    btnXacNhan.Enabled = false;
                }
            }
            catch { }
        }

        public void ChonDatPhongTheoMa(string maDP)
        {
            if (string.IsNullOrWhiteSpace(maDP)) return;
            string raw = maDP.Replace("DP-", "").Trim();
            if (cboDatPhong.DataSource is List<ThongTinDatPhongThanhToan> ds)
            {
                var found = ds.FirstOrDefault(d =>
                    d.MaDatPhong.ToString() == maDP ||
                    d.MaDatPhong.ToString() == raw ||
                    (!string.IsNullOrEmpty(d.MaDat) && d.MaDat.Equals(maDP, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(d.MaDat) && d.MaDat.Equals(raw, StringComparison.OrdinalIgnoreCase)));
                if (found != null)
                {
                    cboDatPhong.SelectedItem = found;
                }
            }
        }

        private void cboDatPhong_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cboDatPhong.SelectedItem is ThongTinDatPhongThanhToan dp)
            {
                btnXacNhan.Enabled = true;
                txtTienPhong.Text = dp.TienPhong.ToString("N0");
                txtTienCoc.Text = dp.TienCoc.ToString("N0");

                // Tự động tải tất cả dịch vụ đã phát sinh của phòng này
                dtChiTietTam.Clear();
                try
                {
                    var dtDaGhi = chiTietDAL.LayChiTietTheoDatPhong(dp.MaDatPhong.ToString());
                    if (dtDaGhi != null && dtDaGhi.Rows.Count > 0)
                    {
                        foreach (DataRow r in dtDaGhi.Rows)
                        {
                            string maDV = r["MaDichVu"].ToString();
                            string tenDV = r["TenDichVu"].ToString();
                            decimal sl = Convert.ToDecimal(r["SoLuong"]);
                            decimal dg = Convert.ToDecimal(r["DonGia"]);
                            decimal tt = Convert.ToDecimal(r["ThanhTien"]);

                            DataRow existing = null;
                            foreach (DataRow row in dtChiTietTam.Rows)
                            {
                                if (row["Mã DV"].ToString() == maDV && Convert.ToDecimal(row["Đơn Giá"]) == dg)
                                {
                                    existing = row;
                                    break;
                                }
                            }
                            if (existing != null)
                            {
                                existing["SL"] = Convert.ToDecimal(existing["SL"]) + sl;
                                existing["Thành Tiền"] = Convert.ToDecimal(existing["Thành Tiền"]) + tt;
                            }
                            else
                            {
                                dtChiTietTam.Rows.Add(maDV, tenDV, sl, dg, tt);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    btnXacNhan.Enabled = false;
                    MessageBox.Show(this, "Chưa tải được dịch vụ của đơn. Hãy chọn lại đơn trước khi thanh toán.\n" + ex.Message,
                        "Không thể tải dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                decimal tongDV = 0;
                foreach (DataRow r in dtChiTietTam.Rows)
                {
                    tongDV += Convert.ToDecimal(r["Thành Tiền"]);
                }
                txtTienDV.Text = tongDV.ToString("N0");
                CapNhatLaiGiamGiaVoucherNeuCo();
            }
            else
            {
                txtTienPhong.Text = "0";
                txtTienCoc.Text = "0";
                txtTienDV.Text = "0";
                maVoucherDaApDung = null;
                txtTienGiamGia.Text = "0";
                dtChiTietTam.Clear();
                btnXacNhan.Enabled = false;
            }
            TinhTongTienTuDong();
        }

        private void btnThemDV_Click(object sender, EventArgs e)
        {
            if (cboDichVu.SelectedItem is not DichVu dv) return;
            decimal sl = nudSoLuongDV.Value;
            if (sl <= 0) return;

            decimal donGia = dv.DonGia;
            decimal thanhTien = sl * donGia;

            DataRow existing = null;
            foreach (DataRow r in dtChiTietTam.Rows)
            {
                if (r["Mã DV"].ToString() == dv.MaDichVu)
                {
                    existing = r;
                    break;
                }
            }

            if (existing != null)
            {
                decimal currentSl = Convert.ToDecimal(existing["SL"]);
                existing["SL"] = currentSl + sl;
                existing["Thành Tiền"] = (currentSl + sl) * donGia;
            }
            else
            {
                dtChiTietTam.Rows.Add(dv.MaDichVu, dv.TenDichVu, sl, donGia, thanhTien);
            }

            decimal tongDV = 0;
            foreach (DataRow r in dtChiTietTam.Rows)
            {
                tongDV += Convert.ToDecimal(r["Thành Tiền"]);
            }
            txtTienDV.Text = tongDV.ToString("N0");
            CapNhatLaiGiamGiaVoucherNeuCo();
            TinhTongTienTuDong();
        }

        private void dgvChiTietDV_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            XoaDongDichVuTai(e.RowIndex);
        }

        private void XoaDongDichVuTai(int rowIndex)
        {
            if (rowIndex >= 0 && rowIndex < dtChiTietTam.Rows.Count)
            {
                dtChiTietTam.Rows.RemoveAt(rowIndex);
                decimal tongDV = 0;
                foreach (DataRow r in dtChiTietTam.Rows)
                {
                    tongDV += Convert.ToDecimal(r["Thành Tiền"]);
                }
                txtTienDV.Text = tongDV.ToString("N0");
                CapNhatLaiGiamGiaVoucherNeuCo();
                TinhTongTienTuDong();
            }
        }

        private void CapNhatLaiGiamGiaVoucherNeuCo()
        {
            if (!maVoucherDaApDung.HasValue) return;
            var v = voucherBLL.LayDanhSachVoucher().Find(x => x.MaVoucher == maVoucherDaApDung.Value);
            if (v == null) return;
            decimal tongTruocGiam = ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text);
            if (v.DonToiThieu > 0 && tongTruocGiam < v.DonToiThieu)
            {
                maVoucherDaApDung = null;
                txtTienGiamGia.Text = "0";
                return;
            }
            decimal giamGia = Math.Round(hoaDonBLL.TinhGiamGiaVoucher(v, tongTruocGiam), 0);
            txtTienGiamGia.Text = giamGia.ToString("N0");
        }

        private void btnGoiYVoucher_Click(object sender, EventArgs e)
        {
            cmsVoucher.Items.Clear();
            try
            {
                var vouchers = voucherBLL.LayDanhSachVoucher();
                var activeVouchers = vouchers.FindAll(v => v.TrangThai && v.SoLuong > 0 && DateTime.Now.Date <= v.NgayHetHan.Date && DateTime.Now.Date >= v.NgayBatDau.Date);

                if (activeVouchers.Count == 0)
                {
                    cmsVoucher.Items.Add(new ToolStripMenuItem("Không có mã voucher nào đang khả dụng") { Enabled = false });
                }
                else
                {
                    decimal tongTruocGiam = ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text);
                    foreach (var v in activeVouchers)
                    {
                        string giamStr = v.LoaiGiam == "PhanTram" ? $"Giảm {v.GiaTri}%" : $"Giảm {v.GiaTri:N0} đ";
                        string minStr = v.DonToiThieu > 0 ? $"(Đơn từ {v.DonToiThieu:N0} đ)" : "(Không giới hạn)";
                        string itemText = $"Mã {v.Code} — {v.TenChuongTrinh} [{giamStr} {minStr}]";

                        var item = new ToolStripMenuItem(itemText);
                        item.Font = new Font("Segoe UI", 9.5F);
                        if (v.DonToiThieu > 0 && tongTruocGiam < v.DonToiThieu)
                        {
                            item.ForeColor = Color.Gray;
                            item.ToolTipText = $"Cần tối thiểu {v.DonToiThieu:N0} đ tổng tiền phòng & dịch vụ";
                        }
                        else
                        {
                            item.ForeColor = UITheme.PrimaryOrange;
                            item.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                        }

                        item.Click += (_, __) =>
                        {
                            txtVoucherCode.Text = v.Code;
                            btnApDungVoucher_Click(null, null);
                        };
                        cmsVoucher.Items.Add(item);
                    }
                }
                cmsVoucher.Show(btnGoiYVoucher, new Point(0, btnGoiYVoucher.Height));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi lấy danh sách voucher: " + ex.Message);
            }
        }

        private void btnApDungVoucher_Click(object sender, EventArgs e)
        {
            string code = txtVoucherCode.Text.Trim().ToUpper();
            if (string.IsNullOrEmpty(code))
            {
                MessageBox.Show("Vui lòng nhập mã Voucher.");
                return;
            }

            var v = voucherBLL.TimVoucherTheoCode(code);
            if (v == null)
            {
                MessageBox.Show("Mã Voucher không tồn tại!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!v.TrangThai || v.SoLuong <= 0 || DateTime.Now.Date < v.NgayBatDau.Date || DateTime.Now.Date > v.NgayHetHan.Date)
            {
                MessageBox.Show("Mã Voucher đã hết hạn, hết lượt hoặc tạm khóa!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal tongTruocGiam = ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text);
            if (v.DonToiThieu > 0 && tongTruocGiam < v.DonToiThieu)
            {
                MessageBox.Show($"Tổng tiền phòng & dịch vụ chưa đạt đơn tối thiểu ({v.DonToiThieu:N0} đ)!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal giamGia = Math.Round(hoaDonBLL.TinhGiamGiaVoucher(v, tongTruocGiam), 0);
            maVoucherDaApDung = v.MaVoucher;
            txtTienGiamGia.Text = giamGia.ToString("N0");
            TinhTongTienTuDong();

            MessageBox.Show($"Áp dụng thành công [{v.Code}]! Đã giảm: {giamGia:N0} đ", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void TinhTongTienTuDong()
        {
            decimal tienPhong = ParseMoney(txtTienPhong.Text);
            decimal tienDV = ParseMoney(txtTienDV.Text);
            decimal tienCoc = ParseMoney(txtTienCoc.Text);
            decimal tienGiam = ParseMoney(txtTienGiamGia.Text);

            decimal canThu = tienPhong + tienDV - tienGiam - tienCoc;
            lblTongTienHienThi.Text = canThu < 0 ? "Hoàn khách: " + (-canThu).ToString("N0") + " đ" : canThu.ToString("N0") + " đ";
        }

        private static decimal ParseMoney(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            string clean = Regex.Replace(text, @"[^\d]", "");
            return decimal.TryParse(clean, out decimal val) ? val : 0;
        }

        private string LayMaPTTT()
        {
            if (cboPTTT.SelectedItem is PhuongThucThanhToanModel model)
            {
                if (!string.IsNullOrWhiteSpace(model.MaPTTT))
                    return model.MaPTTT.Trim().ToUpperInvariant() == "PT7" ? "POS" : model.MaPTTT.Trim().ToUpperInvariant();
                string ten = (model.TenPhuongThuc ?? "").ToLower();
                if (ten.Contains("momo")) return "MOMO";
                if (ten.Contains("apple pay") || ten.Contains("contactless")) return "APPLEPAY";
                if (ten.Contains("vnpay") || ten.Contains("emvco")) return "VNPAY";
                if (ten.Contains("chuyển khoản") || ten.Contains("qr")) return "CK";
                if (ten.Contains("thẻ") || ten.Contains("pos")) return "POS";
                return "TM";
            }
            return "TM";
        }

        private void ChonPhuongThucTheoMa(string ma)
        {
            for (int i = 0; i < cboPTTT.Items.Count; i++)
            {
                if (cboPTTT.Items[i] is PhuongThucThanhToanModel m &&
                    string.Equals(m.MaPTTT?.Trim(), ma, StringComparison.OrdinalIgnoreCase))
                {
                    cboPTTT.SelectedIndex = i;
                    return;
                }
            }
        }

        private void btnVNPAYQR_Click(object sender, EventArgs e)
        {
            decimal canThu = Math.Max(0, ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text) - ParseMoney(txtTienGiamGia.Text) - ParseMoney(txtTienCoc.Text));
            if (canThu <= 0)
            {
                MessageBox.Show("Số tiền cần thu bằng 0 đ, không cần mở cổng VNPAY-QR.", "Thông báo");
                return;
            }
            ChonPhuongThucTheoMa("VNPAY");
            using var qr = new frmVNPAYQR(txtMaHD.Text, canThu, $"THANH TOAN {txtMaHD.Text}");
            if (qr.ShowDialog(this) == DialogResult.OK)
                MessageBox.Show("Đã chọn phương thức VNPAY-QR. Nhấn 'Xác nhận' để lưu hóa đơn.", "Thông báo");
        }

        private void btnMoMo_Click(object sender, EventArgs e)
        {
            decimal canThu = Math.Max(0, ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text) - ParseMoney(txtTienGiamGia.Text) - ParseMoney(txtTienCoc.Text));
            if (canThu <= 0)
            {
                MessageBox.Show("Số tiền cần thu bằng 0 đ, không cần quét mã MoMo.", "Thông báo");
                return;
            }
            ChonPhuongThucTheoMa("MOMO");
            using var mm = new frmMoMoQR(txtMaHD.Text, canThu, $"THANH TOAN {txtMaHD.Text}");
            if (mm.ShowDialog(this) == DialogResult.OK)
                MessageBox.Show("Đã chọn phương thức Ví MoMo. Nhấn 'Xác nhận' để lưu hóa đơn.", "Thông báo");
        }

        private void btnApplePay_Click(object sender, EventArgs e)
        {
            decimal canThu = Math.Max(0, ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text) - ParseMoney(txtTienGiamGia.Text) - ParseMoney(txtTienCoc.Text));
            if (canThu <= 0)
            {
                MessageBox.Show("Số tiền cần thu bằng 0 đ, không cần chạm POS Apple Pay.", "Thông báo");
                return;
            }
            ChonPhuongThucTheoMa("APPLEPAY");
            using var ap = new frmApplePayModal(txtMaHD.Text, canThu, $"THANH TOAN {txtMaHD.Text}");
            if (ap.ShowDialog(this) == DialogResult.OK)
                MessageBox.Show("Đã chọn phương thức Apple Pay. Nhấn 'Xác nhận' để lưu hóa đơn.", "Thông báo");
        }

        private void btnInHoaDon_Click(object sender, EventArgs e)
        {
            try
            {
                using PrintDocument pd = new PrintDocument();
                pd.PrintPage += InBienLai_PrintPage;
                using PrintPreviewDialog dlg = new PrintPreviewDialog { Document = pd, Width = 800, Height = 600 };
                dlg.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi in hóa đơn: " + ex.Message);
            }
        }

        private void InBienLai_PrintPage(object sender, PrintPageEventArgs e)
        {
            Graphics g = e.Graphics;
            using Font fTitle = new Font("Segoe UI", 16F, FontStyle.Bold);
            using Font fSub = new Font("Segoe UI", 9F, FontStyle.Regular);
            using Font fBold = new Font("Segoe UI", 10F, FontStyle.Bold);
            using Font fRegular = new Font("Segoe UI", 10F, FontStyle.Regular);
            using Font fTotal = new Font("Segoe UI", 12F, FontStyle.Bold);
            using Font fItalic = new Font("Segoe UI", 10F, FontStyle.Italic);

            int x = 50;
            int y = 40;

            g.DrawString("AN NHIÊN HOTEL", fTitle, Brushes.Black, x, y);
            y += 30;
            g.DrawString("Địa chỉ: 615 Âu Cơ, Phường Tân Phú, TP. Hồ Chí Minh", fSub, Brushes.Gray, x, y);
            y += 20;
            g.DrawString("Hotline: 028 3849 5555 | Hóa đơn quyết toán trả phòng", fSub, Brushes.Gray, x, y);
            y += 35;
            g.DrawLine(Pens.Black, x, y, 700, y);
            y += 15;

            g.DrawString($"Mã HĐ: {txtMaHD.Text}", fBold, Brushes.Black, x, y);
            g.DrawString($"Ngày lập: {DateTime.Now:dd/MM/yyyy HH:mm}", fRegular, Brushes.Black, 400, y);
            y += 25;

            if (cboDatPhong.SelectedItem is ThongTinDatPhongThanhToan dp)
            {
                g.DrawString($"Khách hàng: {dp.TenKhachHang}", fRegular, Brushes.Black, x, y);
                g.DrawString($"Phòng: {dp.SoPhong} ({dp.MaHienThi})", fRegular, Brushes.Black, 400, y);
                y += 25;
            }

            g.DrawLine(Pens.Gray, x, y, 700, y);
            y += 15;

            // Bảng dịch vụ
            g.DrawString("DỊCH VỤ SỬ DỤNG", fBold, Brushes.Black, x, y);
            y += 25;
            g.DrawString("Tên DV", fBold, Brushes.Black, x, y);
            g.DrawString("SL", fBold, Brushes.Black, 380, y);
            g.DrawString("Đơn giá", fBold, Brushes.Black, 460, y);
            g.DrawString("Thành tiền", fBold, Brushes.Black, 580, y);
            y += 20;

            foreach (DataRow r in dtChiTietTam.Rows)
            {
                g.DrawString(r["Tên Dịch Vụ"].ToString(), fRegular, Brushes.Black, x, y);
                g.DrawString(Convert.ToDecimal(r["SL"]).ToString("0.##"), fRegular, Brushes.Black, 380, y);
                g.DrawString(Convert.ToDecimal(r["Đơn Giá"]).ToString("N0"), fRegular, Brushes.Black, 460, y);
                g.DrawString(Convert.ToDecimal(r["Thành Tiền"]).ToString("N0"), fRegular, Brushes.Black, 580, y);
                y += 20;
            }

            y += 15;
            g.DrawLine(Pens.Black, x, y, 700, y);
            y += 15;

            decimal tienPhong = ParseMoney(txtTienPhong.Text);
            decimal tienDV = ParseMoney(txtTienDV.Text);
            decimal tienCoc = ParseMoney(txtTienCoc.Text);
            decimal tienGiam = ParseMoney(txtTienGiamGia.Text);
            decimal chenhLech = tienPhong + tienDV - tienGiam - tienCoc;

            g.DrawString($"Tiền thuê phòng: {txtTienPhong.Text} đ", fRegular, Brushes.Black, 400, y); y += 22;
            g.DrawString($"Tiền dịch vụ: +{txtTienDV.Text} đ", fRegular, Brushes.Black, 400, y); y += 22;
            g.DrawString($"Tiền đặt cọc: -{txtTienCoc.Text} đ", fRegular, Brushes.Black, 400, y); y += 22;
            g.DrawString($"Giảm giá voucher: -{txtTienGiamGia.Text} đ", fRegular, Brushes.Black, 400, y); y += 25;

            string dongKet = chenhLech < 0
                ? $"HOÀN CỌC DƯ: {(-chenhLech):N0} đ"
                : $"THỰC THU TẠI QUẦY: {chenhLech:N0} đ";
            g.DrawString(dongKet, fTotal, Brushes.DarkOrange, 400, y);
            y += 40;
            g.DrawString("Cảm ơn Quý khách & Hẹn gặp lại!", fItalic, Brushes.Black, 250, y);
        }

        private void btnXacNhan_Click(object sender, EventArgs e)
        {
            if (cboDatPhong.SelectedItem is not ThongTinDatPhongThanhToan dp)
            {
                MessageBox.Show("Vui lòng chọn lượt đặt phòng cần thanh toán.");
                return;
            }

            decimal canThu = Math.Max(0, ParseMoney(txtTienPhong.Text) + ParseMoney(txtTienDV.Text) - ParseMoney(txtTienGiamGia.Text) - ParseMoney(txtTienCoc.Text));
            HoaDon hd = new HoaDon
            {
                MaHoaDon = txtMaHD.Text.Trim(),
                MaDatPhong = dp.MaDatPhong.ToString(),
                NgayLap = DateTime.Now,
                NgayThanhToan = DateTime.Now,
                TienPhong = ParseMoney(txtTienPhong.Text),
                TienDichVu = ParseMoney(txtTienDV.Text),
                TienGiamGia = ParseMoney(txtTienGiamGia.Text),
                TienDatCoc = ParseMoney(txtTienCoc.Text),
                TongTien = canThu,
                MaPTTT = LayMaPTTT(),
                MaVoucher = maVoucherDaApDung,
                TrangThai = "Đã thanh toán"
            };

            try
            {
                btnXacNhan.Enabled = false;
                var chiTiet = dtChiTietTam.AsEnumerable().Select(r => new ChiTietHoaDon
                {
                    MaDichVu = r["Mã DV"].ToString(), SoLuong = Convert.ToDecimal(r["SL"]),
                    DonGia = Convert.ToDecimal(r["Đơn Giá"])
                }).ToList();
                decimal hoanDu = Math.Max(0, hd.TienDatCoc - (hd.TienPhong + chiTiet.Sum(x => x.ThanhTien) - hd.TienGiamGia));
                string hoi = hoanDu > 0
                    ? $"Xác nhận đã hoàn khách {hoanDu:N0} đ bằng phương thức đang chọn?"
                    : $"Xác nhận thu {canThu:N0} đ, đã trừ cọc {hd.TienDatCoc:N0} đ?";
                if (MessageBox.Show(this, hoi, "Xác nhận thanh toán", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                if ((hd.MaPTTT == "CK" || hd.MaPTTT == "VNPAY") && canThu > 0)
                {
                    using var qr = new frmVNPAYQR(hd.MaHoaDon, canThu, $"THANH TOAN {hd.MaHoaDon}");
                    if (qr.ShowDialog(this) != DialogResult.OK) return;
                }
                else if (hd.MaPTTT == "MOMO" && canThu > 0)
                {
                    using var qr = new frmMoMoQR(hd.MaHoaDon, canThu, $"MOMO {hd.MaHoaDon}");
                    if (qr.ShowDialog(this) != DialogResult.OK) return;
                }
                else if (hd.MaPTTT == "APPLEPAY" && canThu > 0)
                {
                    using var pos = new frmApplePayModal(hd.MaHoaDon, canThu, $"APPLE PAY {hd.MaHoaDon}");
                    if (pos.ShowDialog(this) != DialogResult.OK) return;
                }
                if (!hoaDonBLL.ThanhToanVaTraPhong(hd, dp.MaDatPhong.ToString(), chiTiet, Session.MaNhanVien)) return;
                // Voucher, phiếu thu/hoàn và chi tiết dịch vụ đã được cập nhật trong cùng transaction.
                MessageBox.Show($"Thanh toán hóa đơn [{hd.MaHoaDon}] thành công! Thực thu: {hd.TongTien:N0} đ" +
                    (hoanDu > 0 ? $"\nĐã hoàn cọc dư: {hoanDu:N0} đ" : ""), "Thành công");
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { MessageBox.Show(this, "Chưa lưu thanh toán: " + ex.Message, "Lỗi thanh toán"); }
            finally { btnXacNhan.Enabled = true; }
        }
    }
}
