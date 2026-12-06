using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn.Models;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmVoucher : Form
    {
        private int? maVoucherDangChon = null;
        private VoucherBLL voucherBLL = new VoucherBLL();
        private List<Voucher> danhSachGoc = new List<Voucher>();

        // Các control giao diện bổ sung
        private Panel pnlHeaderLeft;
        private Label lblTitleLeft;
        private Label lblSubtitleLeft;
        private FlowLayoutPanel pnlStatsPills;
        private Label lblPillTotal;
        private Label lblPillActive;
        private Label lblPillExpired;

        public frmVoucher()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this);
            KhoiTaoGiaoDienNangCao();
        }

        private void KhoiTaoGiaoDienNangCao()
        {
            // 1. Tiêu đề và các thẻ thống kê
            pnlHeaderLeft = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = Color.Transparent
            };

            lblTitleLeft = new Label
            {
                Text = "CHƯƠNG TRÌNH KHUYẾN MÃI & VOUCHER",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(0, 0),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblTitleLeft, "tag", null, 18, UITheme.PrimaryOrange);
            SvgIconHelper.SetLabel(lblIconSearch, "search", "", 16, Color.FromArgb(148, 163, 184));

            lblSubtitleLeft = new Label
            {
                Text = "Cấu hình mã chiết khấu phòng, tỷ lệ % hoặc tiền mặt và thời hạn áp dụng",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = UITheme.TextMuted,
                Location = new Point(0, 26),
                AutoSize = true
            };

            pnlStatsPills = new FlowLayoutPanel
            {
                Location = new Point(0, 52),
                Height = 30,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            lblPillTotal = TaoTheThongKe("Tổng: 0 mã", Color.FromArgb(241, 245, 249), UITheme.DarkNavy);
            lblPillActive = TaoTheThongKe("Đang áp dụng: 0", Color.FromArgb(220, 252, 231), Color.FromArgb(22, 163, 74));
            lblPillExpired = TaoTheThongKe("Hết hạn / Khóa: 0", Color.FromArgb(254, 226, 226), Color.FromArgb(220, 38, 38));
            SvgIconHelper.SetLabel(lblPillTotal, "tag", null, 14, UITheme.DarkNavy);
            SvgIconHelper.SetLabel(lblPillActive, "check-circle", null, 14, Color.FromArgb(22, 163, 74));
            SvgIconHelper.SetLabel(lblPillExpired, "hourglass", null, 14, Color.FromArgb(220, 38, 38));

            pnlStatsPills.Controls.Add(lblPillTotal);
            pnlStatsPills.Controls.Add(lblPillActive);
            pnlStatsPills.Controls.Add(lblPillExpired);

            pnlHeaderLeft.Controls.Add(lblTitleLeft);
            pnlHeaderLeft.Controls.Add(lblSubtitleLeft);
            pnlHeaderLeft.Controls.Add(pnlStatsPills);

            cardLeft.Controls.Add(pnlHeaderLeft);

            // 1. Ẩn cardRight để cardLeft mở rộng toàn bộ chiều ngang
            tblMainLayout.ColumnStyles[0].SizeType = SizeType.Percent;
            tblMainLayout.ColumnStyles[0].Width = 100F;
            tblMainLayout.ColumnStyles[1].SizeType = SizeType.Absolute;
            tblMainLayout.ColumnStyles[1].Width = 0F;
            cardRight.Visible = false;
            cardLeft.Margin = new Padding(0);

            // 2. Bố trí lại thanh công cụ trên cardLeft
            pnlSearch.Location = new Point(20, 108);
            pnlSearch.Height = 44;
            pnlSearch.Width = cardLeft.ClientSize.Width - 530;
            pnlSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            btnLuu.Parent = cardLeft;
            btnLuu.Size = new Size(165, 40);
            btnLuu.Location = new Point(cardLeft.ClientSize.Width - 185, 108);
            btnLuu.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnLuu.BackColor = UITheme.PrimaryOrange;
            btnLuu.ForeColor = Color.White;
            btnLuu.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            SvgIconHelper.SetButton(btnLuu, "plus", "Tạo Voucher mới", 15, Color.White);
            btnLuu.BringToFront();
            btnLuu.Click -= btnLuu_Click;
            btnLuu.Click += (_, __) => MoModalThem();

            Button btnSuaVC = new Button
            {
                Text = "Chỉnh sửa",
                Size = new Size(120, 40),
                Location = new Point(cardLeft.ClientSize.Width - 313, 108),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSuaVC.FlatAppearance.BorderSize = 0;
            btnSuaVC.Click += (_, __) => MoModalSua();
            btnSuaVC.Parent = cardLeft;
            SvgIconHelper.SetButton(btnSuaVC, "edit", null, 15, Color.White);
            btnSuaVC.BringToFront();

            btnXoa.Parent = cardLeft;
            btnXoa.Size = new Size(92, 40);
            btnXoa.Location = new Point(cardLeft.ClientSize.Width - 413, 108);
            btnXoa.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnXoa.BackColor = Color.FromArgb(254, 242, 242);
            btnXoa.ForeColor = Color.FromArgb(220, 38, 38);
            SvgIconHelper.SetButton(btnXoa, "trash", "Xóa", 15, Color.FromArgb(220, 38, 38));
            btnXoa.BringToFront();

            btnLamMoi.Parent = cardLeft;
            btnLamMoi.Size = new Size(102, 40);
            btnLamMoi.Location = new Point(cardLeft.ClientSize.Width - 523, 108);
            btnLamMoi.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnLamMoi.BackColor = Color.FromArgb(248, 250, 252);
            btnLamMoi.ForeColor = UITheme.TextMain;
            SvgIconHelper.SetButton(btnLamMoi, "refresh", "Làm mới", 15, UITheme.TextMain);
            btnLamMoi.BringToFront();

            pnlGridWrapper.Location = new Point(20, 164);
            pnlGridWrapper.Size = new Size(Math.Max(200, cardLeft.ClientSize.Width - 40), Math.Max(150, cardLeft.ClientSize.Height - 184));
            pnlGridWrapper.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            cardLeft.Resize += (s, e) =>
            {
                pnlGridWrapper.Size = new Size(cardLeft.ClientSize.Width - 40, cardLeft.ClientSize.Height - 184);
                pnlSearch.Width = cardLeft.ClientSize.Width - 530;
            };

            dgvVoucher.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) MoModalSua(); };
            dgvVoucher.CellFormatting += DgvVoucher_CellFormatting;
        }

        private void MoModalThem()
        {
            using var modal = new frmVoucherModal(null);
            if (modal.ShowDialog(this) == DialogResult.OK)
            {
                TaiDanhSach();
            }
        }

        private void MoModalSua()
        {
            if (dgvVoucher.CurrentRow == null || !(dgvVoucher.CurrentRow.DataBoundItem is Voucher v))
            {
                MessageBox.Show("Vui lòng chọn 1 mã voucher trong danh sách để chỉnh sửa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var modal = new frmVoucherModal(v);
            if (modal.ShowDialog(this) == DialogResult.OK)
            {
                TaiDanhSach();
            }
        }

        private Label TaoTheThongKe(string text, Color bg, Color fg)
        {
            var lbl = new Label
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(0, 0, 8, 0),
                Cursor = Cursors.Default
            };
            lbl.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1);
                using (GraphicsPath path = UITheme.GetRoundedRectPath(rect, 6))
                using (Pen pen = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            };
            return lbl;
        }

        private void DgvVoucher_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var column = dgvVoucher.Columns[e.ColumnIndex];
            string col = column.Name;

            if (col == "TrangThaiHienThi" && e.Value != null)
            {
                string text = e.Value.ToString();
                bool active = text.Contains("áp dụng");
                e.CellStyle.ForeColor = active ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
                e.CellStyle.Font = new Font("Segoe UI", 9.25f, active ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        private void frmVoucher_Load(object sender, EventArgs e)
        {
            UITheme.StyleModernGrid(dgvVoucher);
            dgvVoucher.CellPainting -= DgvVoucher_CellPainting;
            dgvVoucher.CellPainting += DgvVoucher_CellPainting;
            TaiDanhSach();
            LamMoiForm();
        }

        private void DgvVoucher_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvVoucher.Columns[e.ColumnIndex].Name == "TrangThaiHienThi" && e.Value != null)
            {
                string txt = e.Value.ToString();
                bool active = txt.Contains("áp dụng");
                SvgIconHelper.PaintGridIconCell(
                    e,
                    active ? "check-circle" : "hourglass",
                    active ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38),
                    txt, 14);
            }
        }

        private void DrawFigmaCard(object sender, PaintEventArgs e) => UITheme.DrawCard(sender, e);
        private void DrawFigmaInputBox(object sender, PaintEventArgs e) => UITheme.DrawInputBox(sender, e);

        private void DrawPillBorder(object sender, PaintEventArgs e)
        {
            if (sender is Button btn)
            {
                btn.Region = new Region(UITheme.GetRoundedRectPath(new Rectangle(0, 0, btn.Width, btn.Height), 6));
            }
        }

        private void TaiDanhSach()
        {
            try
            {
                danhSachGoc = voucherBLL.LayDanhSachVoucher();
                HienThiLenBang(danhSachGoc);
                CapNhatThongKe();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tải danh sách: " + ex.Message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CapNhatThongKe()
        {
            int total = danhSachGoc.Count;
            int active = danhSachGoc.Count(v => v.TrangThai && v.SoLuong > 0 && v.NgayBatDau.Date <= DateTime.Today && v.NgayHetHan.Date >= DateTime.Today);
            int expired = total - active;

            lblPillTotal.Text = $"Tổng số: {total} mã";
            lblPillActive.Text = $"Đang áp dụng: {active}";
            lblPillExpired.Text = $"Hết hạn / Khóa: {expired}";
        }

        private void HienThiLenBang(List<Voucher> danhSach)
        {
            dgvVoucher.DataSource = null;
            dgvVoucher.DataSource = danhSach;

            // Ẩn tất cả các cột phụ dư thừa
            foreach (DataGridViewColumn col in dgvVoucher.Columns)
            {
                col.Visible = false;
            }

            if (dgvVoucher.Columns["Code"] != null)
            {
                dgvVoucher.Columns["Code"].Visible = true;
                dgvVoucher.Columns["Code"].HeaderText = "MÃ VOUCHER";
                dgvVoucher.Columns["Code"].FillWeight = 95;
                dgvVoucher.Columns["Code"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                dgvVoucher.Columns["Code"].DefaultCellStyle.ForeColor = UITheme.DarkNavy;
            }
            if (dgvVoucher.Columns["TenChuongTrinh"] != null)
            {
                dgvVoucher.Columns["TenChuongTrinh"].Visible = true;
                dgvVoucher.Columns["TenChuongTrinh"].HeaderText = "CHƯƠNG TRÌNH";
                dgvVoucher.Columns["TenChuongTrinh"].FillWeight = 130;
            }
            if (dgvVoucher.Columns["LoaiGiamHienThi"] != null)
            {
                dgvVoucher.Columns["LoaiGiamHienThi"].Visible = true;
                dgvVoucher.Columns["LoaiGiamHienThi"].HeaderText = "HÌNH THỨC";
                dgvVoucher.Columns["LoaiGiamHienThi"].FillWeight = 80;
                dgvVoucher.Columns["LoaiGiamHienThi"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            if (dgvVoucher.Columns["MucGiamHienThi"] != null)
            {
                dgvVoucher.Columns["MucGiamHienThi"].Visible = true;
                dgvVoucher.Columns["MucGiamHienThi"].HeaderText = "MỨC GIẢM";
                dgvVoucher.Columns["MucGiamHienThi"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                dgvVoucher.Columns["MucGiamHienThi"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                dgvVoucher.Columns["MucGiamHienThi"].DefaultCellStyle.ForeColor = UITheme.PrimaryOrange;
                dgvVoucher.Columns["MucGiamHienThi"].FillWeight = 85;
            }
            if (dgvVoucher.Columns["DonToiThieu"] != null)
            {
                dgvVoucher.Columns["DonToiThieu"].Visible = true;
                dgvVoucher.Columns["DonToiThieu"].HeaderText = "ĐƠN TỐI THIỂU";
                dgvVoucher.Columns["DonToiThieu"].DefaultCellStyle.Format = "N0";
                dgvVoucher.Columns["DonToiThieu"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                dgvVoucher.Columns["DonToiThieu"].FillWeight = 90;
            }
            if (dgvVoucher.Columns["SoLuong"] != null)
            {
                dgvVoucher.Columns["SoLuong"].Visible = true;
                dgvVoucher.Columns["SoLuong"].HeaderText = "SL";
                dgvVoucher.Columns["SoLuong"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dgvVoucher.Columns["SoLuong"].FillWeight = 40;
            }
            if (dgvVoucher.Columns["NgayHetHan"] != null)
            {
                dgvVoucher.Columns["NgayHetHan"].Visible = true;
                dgvVoucher.Columns["NgayHetHan"].HeaderText = "HẾT HẠN";
                dgvVoucher.Columns["NgayHetHan"].DefaultCellStyle.Format = "dd/MM/yyyy";
                dgvVoucher.Columns["NgayHetHan"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dgvVoucher.Columns["NgayHetHan"].FillWeight = 75;
            }
            if (dgvVoucher.Columns["TrangThaiHienThi"] != null)
            {
                dgvVoucher.Columns["TrangThaiHienThi"].Visible = true;
                dgvVoucher.Columns["TrangThaiHienThi"].HeaderText = "TRẠNG THÁI";
                dgvVoucher.Columns["TrangThaiHienThi"].FillWeight = 80;
                dgvVoucher.Columns["TrangThaiHienThi"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        private void txtTimKiem_TextChanged(object sender, EventArgs e)
        {
            string tuKhoa = txtTimKiem.Text.Trim().ToUpper();
            if (string.IsNullOrEmpty(tuKhoa))
            {
                HienThiLenBang(danhSachGoc);
            }
            else
            {
                var loc = danhSachGoc.Where(v =>
                    (v.Code != null && v.Code.ToUpper().Contains(tuKhoa)) ||
                    (v.TenChuongTrinh != null && v.TenChuongTrinh.ToUpper().Contains(tuKhoa))).ToList();
                HienThiLenBang(loc);
            }
        }

        private void dgvVoucher_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvVoucher.CurrentRow == null) return;
            var v = dgvVoucher.CurrentRow.DataBoundItem as Voucher;
            if (v == null) return;

            maVoucherDangChon = v.MaVoucher;
            txtCode.Text = v.Code;
            rdoPhanTram.Checked = (v.LoaiGiam == "PhanTram");
            rdoSoTien.Checked = (v.LoaiGiam == "SoTien");
            txtGiaTri.Text = v.GiaTri.ToString("N0");
            txtDonToiThieu.Text = v.DonToiThieu.ToString("N0");
            txtSoLuong.Text = v.SoLuong.ToString();
            DateTime bd = v.NgayBatDau.Year < 1900 ? DateTime.Today : v.NgayBatDau.Date;
            DateTime kt = v.NgayHetHan.Year < 1900 ? DateTime.Today.AddMonths(1) : v.NgayHetHan.Date;
            dtpNgayBatDau.Value = bd < dtpNgayBatDau.MinDate ? dtpNgayBatDau.MinDate : (bd > dtpNgayBatDau.MaxDate ? dtpNgayBatDau.MaxDate : bd);
            dtpNgayHetHan.Value = kt < dtpNgayHetHan.MinDate ? dtpNgayHetHan.MinDate : (kt > dtpNgayHetHan.MaxDate ? dtpNgayHetHan.MaxDate : kt);
            chkTrangThai.Checked = v.TrangThai;

            SvgIconHelper.SetLabel(lblCardTitle, "edit", "Cập nhật Voucher: " + v.Code, 16, UITheme.PrimaryBlue);
            lblCardSubtitle.Text = "Đang chỉnh sửa chương trình khuyến mãi đã chọn";
            btnXoa.Enabled = true;
        }

        private bool KiemTraHopLe(out decimal giaTri, out decimal donToiThieu, out int? soLuong)
        {
            giaTri = 0;
            donToiThieu = 0;
            soLuong = null;

            if (string.IsNullOrWhiteSpace(txtCode.Text))
            {
                MessageBox.Show("Vui lòng nhập mã Voucher (Code).", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCode.Focus();
                return false;
            }

            string rawGiaTri = Regex.Replace(txtGiaTri.Text, @"[^\d]", "");
            if (!decimal.TryParse(rawGiaTri, out giaTri) || giaTri <= 0)
            {
                MessageBox.Show("Mức giảm phải là số lớn hơn 0.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtGiaTri.Focus();
                return false;
            }
            if (rdoPhanTram.Checked && giaTri > 100)
            {
                MessageBox.Show("Giảm theo phần trăm (%) không được vượt quá 100%.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtGiaTri.Focus();
                return false;
            }

            string rawDonToiThieu = Regex.Replace(txtDonToiThieu.Text, @"[^\d]", "");
            if (!decimal.TryParse(rawDonToiThieu, out donToiThieu))
                donToiThieu = 0;

            if (!string.IsNullOrWhiteSpace(txtSoLuong.Text))
            {
                if (!int.TryParse(txtSoLuong.Text.Trim(), out int sl) || sl < 0)
                {
                    MessageBox.Show("Số lượng phát hành phải là số nguyên không âm.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtSoLuong.Focus();
                    return false;
                }
                soLuong = sl;
            }
            if (dtpNgayBatDau.Value.Date > dtpNgayHetHan.Value.Date)
            {
                MessageBox.Show("Ngày bắt đầu phải trước ngày hết hạn.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        private void btnLuu_Click(object sender, EventArgs e)
        {
            if (!KiemTraHopLe(out decimal giaTri, out decimal donToiThieu, out int? soLuong)) return;

            string code = txtCode.Text.Trim().ToUpper();

            var v = new Voucher
            {
                Code = code,
                TenChuongTrinh = "Ưu đãi phòng khách sạn",
                LoaiGiam = rdoPhanTram.Checked ? "PhanTram" : "SoTien",
                GiaTri = giaTri,
                DonToiThieu = donToiThieu,
                SoLuong = soLuong ?? 100,
                NgayBatDau = dtpNgayBatDau.Value.Date,
                NgayHetHan = dtpNgayHetHan.Value.Date,
                TrangThai = chkTrangThai.Checked
            };

            if (maVoucherDangChon.HasValue)
            {
                v.MaVoucher = maVoucherDangChon.Value;
                if (voucherBLL.CapNhatVoucher(v))
                {
                    MessageBox.Show($"Cập nhật Voucher [{v.Code}] thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    TaiDanhSach();
                    LamMoiForm();
                }
            }
            else
            {
                // Kiểm tra trùng code
                if (danhSachGoc.Any(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)))
                {
                    MessageBox.Show($"Mã Voucher [{code}] đã tồn tại trong hệ thống!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtCode.Focus();
                    return;
                }

                if (voucherBLL.ThemVoucher(v))
                {
                    MessageBox.Show($"Tạo mới mã Voucher [{v.Code}] thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    TaiDanhSach();
                    LamMoiForm();
                }
            }
        }

        private void btnXoa_Click(object sender, EventArgs e)
        {
            if (maVoucherDangChon == null)
            {
                MessageBox.Show("Vui lòng chọn voucher cần xóa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show($"Bạn có chắc chắn muốn xóa mã voucher [{txtCode.Text}]?", "Xác nhận xóa",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            if (voucherBLL.XoaVoucher(maVoucherDangChon.Value))
            {
                MessageBox.Show("Đã xóa voucher thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                TaiDanhSach();
                LamMoiForm();
            }
        }

        public void TaiLaiDuLieu()
        {
            if (IsHandleCreated && !IsDisposed)
            {
                TaiDanhSach();
                LamMoiForm();
            }
        }

        private void btnLamMoi_Click(object sender, EventArgs e)
        {
            TaiDanhSach();
            LamMoiForm();
        }

        private void LamMoiForm()
        {
            maVoucherDangChon = null;
            txtCode.Text = GợiÝMãVoucher();
            txtGiaTri.Clear();
            txtDonToiThieu.Clear();
            txtSoLuong.Text = "50";
            rdoPhanTram.Checked = true;
            dtpNgayBatDau.Value = DateTime.Now;
            dtpNgayHetHan.Value = DateTime.Now.AddMonths(1);
            chkTrangThai.Checked = true;

            SvgIconHelper.SetLabel(lblCardTitle, "sparkles", "Thêm mới Voucher", 16, UITheme.PrimaryOrange);
            lblCardSubtitle.Text = "Thiết lập chương trình chiết khấu mới cho khách lưu trú";
            SvgIconHelper.SetButton(btnLuu, "plus", "Tạo Voucher mới", 15, Color.White);
            btnXoa.Enabled = false;

            txtTimKiem.Clear();
            dgvVoucher.ClearSelection();
        }

        private string GợiÝMãVoucher()
        {
            string namThang = DateTime.Now.ToString("yyMM");
            return $"VIP{namThang}";
        }
    }
}
