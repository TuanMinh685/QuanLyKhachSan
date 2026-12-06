using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmPhuongThucThanhToan : Form
    {
        private PhuongThucThanhToanDAL dal = new PhuongThucThanhToanDAL();
        private List<PhuongThucThanhToanModel> danhSachGoc = new List<PhuongThucThanhToanModel>();
        private int? maDangChon = null;

        // Các control giao diện bổ sung
        private Panel pnlHeaderLeft;
        private Label lblTitleLeft;
        private Label lblSubtitleLeft;
        private FlowLayoutPanel pnlStatsPills;
        private Label lblPillTotal;
        private Label lblPillActive;
        private Label lblPillInactive;

        public frmPhuongThucThanhToan()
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
                Text = "PHƯƠNG THỨC THANH TOÁN",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(0, 0),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblTitleLeft, "credit-card", null, 18, UITheme.PrimaryOrange);
            SvgIconHelper.SetLabel(lblIconSearch, "search", "", 16, Color.FromArgb(148, 163, 184));

            lblSubtitleLeft = new Label
            {
                Text = "Cấu hình cổng thu ngân: Tiền mặt, VNPAY-QR chuẩn EMVCo, Ví MoMo, Apple Pay, Thẻ POS...",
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

            lblPillTotal = TaoTheThongKe("Tổng: 0 kênh", Color.FromArgb(241, 245, 249), UITheme.DarkNavy);
            lblPillActive = TaoTheThongKe("Hoạt động: 0", Color.FromArgb(220, 252, 231), Color.FromArgb(22, 163, 74));
            lblPillInactive = TaoTheThongKe("Tạm khóa: 0", Color.FromArgb(254, 226, 226), Color.FromArgb(220, 38, 38));
            SvgIconHelper.SetLabel(lblPillTotal, "credit-card", null, 14, UITheme.DarkNavy);
            SvgIconHelper.SetLabel(lblPillActive, "check-circle", null, 14, Color.FromArgb(22, 163, 74));
            SvgIconHelper.SetLabel(lblPillInactive, "x-circle", null, 14, Color.FromArgb(220, 38, 38));

            pnlStatsPills.Controls.Add(lblPillTotal);
            pnlStatsPills.Controls.Add(lblPillActive);
            pnlStatsPills.Controls.Add(lblPillInactive);

            pnlHeaderLeft.Controls.Add(lblTitleLeft);
            pnlHeaderLeft.Controls.Add(lblSubtitleLeft);
            pnlHeaderLeft.Controls.Add(pnlStatsPills);

            cardLeft.Controls.Add(pnlHeaderLeft);

            // 1. Ẩn cardRight để cardLeft mở rộng toàn bộ chiều ngang
            tblLayout.ColumnStyles[0].SizeType = SizeType.Percent;
            tblLayout.ColumnStyles[0].Width = 100F;
            tblLayout.ColumnStyles[1].SizeType = SizeType.Absolute;
            tblLayout.ColumnStyles[1].Width = 0F;
            cardRight.Visible = false;
            cardLeft.Margin = new Padding(0);

            // 2. Bố trí lại thanh công cụ trên cardLeft
            pnlSearch.Location = new Point(20, 108);
            pnlSearch.Height = 44;
            pnlSearch.Width = cardLeft.ClientSize.Width - 530;
            pnlSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            btnLuu.Parent = cardLeft;
            btnLuu.Size = new Size(172, 40);
            btnLuu.Location = new Point(cardLeft.ClientSize.Width - 192, 108);
            btnLuu.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnLuu.BackColor = UITheme.PrimaryOrange;
            btnLuu.ForeColor = Color.White;
            btnLuu.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            SvgIconHelper.SetButton(btnLuu, "plus", "Thêm phương thức", 15, Color.White);
            btnLuu.BringToFront();
            btnLuu.Click -= btnLuu_Click;
            btnLuu.Click += (_, __) => MoModalThem();

            Button btnSuaPT = new Button
            {
                Text = "Chỉnh sửa",
                Size = new Size(120, 40),
                Location = new Point(cardLeft.ClientSize.Width - 320, 108),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSuaPT.FlatAppearance.BorderSize = 0;
            btnSuaPT.Click += (_, __) => MoModalSua();
            btnSuaPT.Parent = cardLeft;
            SvgIconHelper.SetButton(btnSuaPT, "edit", null, 15, Color.White);
            btnSuaPT.BringToFront();

            btnXoa.Parent = cardLeft;
            btnXoa.Size = new Size(92, 40);
            btnXoa.Location = new Point(cardLeft.ClientSize.Width - 420, 108);
            btnXoa.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnXoa.BackColor = Color.FromArgb(254, 242, 242);
            btnXoa.ForeColor = Color.FromArgb(220, 38, 38);
            SvgIconHelper.SetButton(btnXoa, "trash", "Xóa", 15, Color.FromArgb(220, 38, 38));
            btnXoa.BringToFront();

            btnLamMoi.Parent = cardLeft;
            btnLamMoi.Size = new Size(102, 40);
            btnLamMoi.Location = new Point(cardLeft.ClientSize.Width - 530, 108);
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

            dgvPTTT.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) MoModalSua(); };
            dgvPTTT.CellFormatting += DgvPTTT_CellFormatting;
        }

        private void MoModalThem()
        {
            using var modal = new frmPhuongThucTTModal(null);
            if (modal.ShowDialog(this) == DialogResult.OK)
            {
                TaiDanhSach();
            }
        }

        private void MoModalSua()
        {
            if (dgvPTTT.CurrentRow == null || !(dgvPTTT.CurrentRow.DataBoundItem is PhuongThucThanhToanModel m))
            {
                MessageBox.Show("Vui lòng chọn 1 phương thức thanh toán trong danh sách để chỉnh sửa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var modal = new frmPhuongThucTTModal(m);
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

        private void DgvPTTT_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var column = dgvPTTT.Columns[e.ColumnIndex];

            if (column.Name == "TrangThaiHienThi" && e.Value != null)
            {
                string text = e.Value.ToString();
                bool active = text.Contains("hoạt động");
                e.CellStyle.ForeColor = active ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
                e.CellStyle.Font = new Font("Segoe UI", 9.25f, active ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        private void frmPhuongThucThanhToan_Load(object sender, EventArgs e)
        {
            UITheme.StyleModernGrid(dgvPTTT);
            dgvPTTT.CellPainting -= DgvPTTT_CellPainting;
            dgvPTTT.CellPainting += DgvPTTT_CellPainting;
            TaiDanhSach();
            LamMoi();
        }

        private void DgvPTTT_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvPTTT.Columns[e.ColumnIndex].Name == "TrangThaiHienThi" && e.Value != null)
            {
                string txt = e.Value.ToString();
                bool active = txt.Contains("hoạt động");
                SvgIconHelper.PaintGridIconCell(
                    e,
                    active ? "check-circle" : "x-circle",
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
                danhSachGoc = dal.GetAll();
                HienThiLenBang(danhSachGoc);
                CapNhatThongKe();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tải phương thức thanh toán: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CapNhatThongKe()
        {
            int total = danhSachGoc.Count;
            int active = danhSachGoc.Count(x => x.KichHoat);
            int inactive = total - active;

            lblPillTotal.Text = $"Tổng số: {total} kênh";
            lblPillActive.Text = $"Hoạt động: {active}";
            lblPillInactive.Text = $"Tạm khóa: {inactive}";
        }

        private void HienThiLenBang(List<PhuongThucThanhToanModel> ds)
        {
            dgvPTTT.DataSource = null;
            dgvPTTT.DataSource = ds;

            if (dgvPTTT.Columns["MaPhuongThuc"] != null)
            {
                dgvPTTT.Columns["MaPhuongThuc"].HeaderText = "MÃ";
                dgvPTTT.Columns["MaPhuongThuc"].FillWeight = 40;
                dgvPTTT.Columns["MaPhuongThuc"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                dgvPTTT.Columns["MaPhuongThuc"].DefaultCellStyle.ForeColor = UITheme.DarkNavy;
                dgvPTTT.Columns["MaPhuongThuc"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            if (dgvPTTT.Columns["MaPTTT"] != null)
            {
                dgvPTTT.Columns["MaPTTT"].HeaderText = "MÃ HỆ THỐNG";
                dgvPTTT.Columns["MaPTTT"].FillWeight = 65;
                dgvPTTT.Columns["MaPTTT"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dgvPTTT.Columns["MaPTTT"].DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            }
            if (dgvPTTT.Columns["TenPhuongThuc"] != null)
            {
                dgvPTTT.Columns["TenPhuongThuc"].HeaderText = "TÊN PHƯƠNG THỨC";
                dgvPTTT.Columns["TenPhuongThuc"].FillWeight = 140;
                dgvPTTT.Columns["TenPhuongThuc"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            }
            if (dgvPTTT.Columns["MoTa"] != null)
            {
                dgvPTTT.Columns["MoTa"].HeaderText = "GHI CHÚ / MÔ TẢ";
                dgvPTTT.Columns["MoTa"].FillWeight = 180;
            }
            if (dgvPTTT.Columns["KichHoat"] != null)
                dgvPTTT.Columns["KichHoat"].Visible = false;

            if (dgvPTTT.Columns["TrangThaiHienThi"] != null)
            {
                dgvPTTT.Columns["TrangThaiHienThi"].HeaderText = "TRẠNG THÁI";
                dgvPTTT.Columns["TrangThaiHienThi"].FillWeight = 75;
                dgvPTTT.Columns["TrangThaiHienThi"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        private void txtTimKiem_TextChanged(object sender, EventArgs e)
        {
            string k = txtTimKiem.Text.Trim().ToLower();
            if (string.IsNullOrEmpty(k))
            {
                HienThiLenBang(danhSachGoc);
            }
            else
            {
                var loc = danhSachGoc.Where(x =>
                    (x.TenPhuongThuc != null && x.TenPhuongThuc.ToLower().Contains(k)) ||
                    (x.MoTa != null && x.MoTa.ToLower().Contains(k))).ToList();
                HienThiLenBang(loc);
            }
        }

        private void dgvPTTT_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvPTTT.CurrentRow == null) return;
            var item = dgvPTTT.CurrentRow.DataBoundItem as PhuongThucThanhToanModel;
            if (item == null) return;

            maDangChon = item.MaPhuongThuc;
            txtMaPTTT.Text = item.MaPhuongThuc.ToString();
            txtTenPTTT.Text = item.TenPhuongThuc;
            txtMoTa.Text = item.MoTa;
            chkKichHoat.Checked = item.KichHoat;

            SvgIconHelper.SetLabel(lblRightTitle, "edit", "Cập nhật: " + item.TenPhuongThuc, 16, UITheme.PrimaryBlue);
            lblRightSubtitle.Text = "Đang chỉnh sửa kênh thanh toán đã chọn";
            btnXoa.Enabled = true;
        }

        private void btnLuu_Click(object sender, EventArgs e)
        {
            string ten = txtTenPTTT.Text.Trim();
            if (string.IsNullOrEmpty(ten))
            {
                MessageBox.Show("Vui lòng nhập tên phương thức thanh toán!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtTenPTTT.Focus();
                return;
            }

            if (maDangChon.HasValue)
            {
                if (dal.Update(maDangChon.Value, ten, txtMoTa.Text.Trim(), chkKichHoat.Checked))
                {
                    MessageBox.Show($"Cập nhật phương thức [{ten}] thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    TaiDanhSach();
                    LamMoi();
                }
            }
            else
            {
                if (dal.Insert(ten, txtMoTa.Text.Trim(), chkKichHoat.Checked))
                {
                    MessageBox.Show($"Thêm mới phương thức [{ten}] thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    TaiDanhSach();
                    LamMoi();
                }
            }
        }

        private void btnXoa_Click(object sender, EventArgs e)
        {
            if (!maDangChon.HasValue)
            {
                MessageBox.Show("Vui lòng chọn phương thức cần xóa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show($"Bạn có chắc chắn muốn xóa phương thức [{txtTenPTTT.Text}]?", "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                if (dal.Delete(maDangChon.Value))
                {
                    MessageBox.Show("Đã xóa phương thức thanh toán thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    TaiDanhSach();
                    LamMoi();
                }
            }
        }

        private void btnLamMoi_Click(object sender, EventArgs e)
        {
            TaiDanhSach();
            LamMoi();
        }

        private void LamMoi()
        {
            maDangChon = null;
            txtMaPTTT.Text = "(Tự động tăng)";
            txtTenPTTT.Clear();
            txtMoTa.Clear();
            chkKichHoat.Checked = true;

            SvgIconHelper.SetLabel(lblRightTitle, "sparkles", "Thêm mới phương thức", 16, UITheme.PrimaryOrange);
            lblRightSubtitle.Text = "Cấu hình kênh thanh toán tiền mặt, chuyển khoản, POS...";
            SvgIconHelper.SetButton(btnLuu, "plus", "Thêm phương thức", 15, Color.White);
            btnXoa.Enabled = false;

            txtTimKiem.Clear();
            dgvPTTT.ClearSelection();
        }
    }
}
