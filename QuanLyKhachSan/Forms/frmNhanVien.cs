using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmNhanVien : Form
    {
        public static readonly string[] DanhSachChucVu =
        {
            "Quản lý",
            "Lễ tân",
            "Kế toán",
            "Buồng phòng",
            "Kỹ thuật / Bảo trì",
            "Bảo vệ",
            "Bếp / Nhà hàng",
            "Tạp vụ"
        };

        private Panel cardMain;
        private FlowLayoutPanel pnlStatsPills;
        private Label lblPillTotal;
        private Label lblPillActive;
        private Label lblPillInactive;
        private TextBox txtTim;
        private ComboBox cboLocChucVu;
        private ComboBox cboLocTrangThai;
        private DataGridView grid;

        public frmNhanVien()
        {
            InitializeComponent();
            Text = "Quản lý hồ sơ nhân viên";
            Dock = DockStyle.Fill;
            BackColor = UITheme.BackgroundGray;
            Font = UITheme.MainFont;

            if (!Session.LaAdmin)
            {
                Shown += (_, __) =>
                {
                    MessageBox.Show("Chỉ Quản trị viên (Admin) mới có quyền truy cập trang quản lý nhân viên.",
                        "Không đủ quyền hạn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Close();
                };
                return;
            }

            KhoiTaoGiaoDien();
            TaiDanhSachNhanVien();
        }

        public void TaiLaiDuLieu() => TaiDanhSachNhanVien();

        private void KhoiTaoGiaoDien()
        {
            SuspendLayout();
            Padding = new Padding(24);

            cardMain = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(24)
            };
            cardMain.Paint += (s, e) => UITheme.DrawCard(s, e, 12);

            // 1. Tiêu đề và thẻ thống kê nhanh
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Color.Transparent
            };

            var lblTitle = new Label
            {
                Text = "QUẢN LÝ HỒ SƠ NHÂN VIÊN THEO BỘ PHẬN",
                Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(0, 0),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblTitle, "users", null, 18, UITheme.PrimaryOrange);

            var lblSubtitle = new Label
            {
                Text = "Quản lý toàn bộ nhân sự khách sạn (Quản lý, Lễ tân, Buồng phòng, Kỹ thuật, Bảo vệ, Kế toán, Bếp...) và trạng thái công tác",
                Font = new Font("Segoe UI", 9F),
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

            lblPillTotal = TaoPill("Tổng: 0 nhân viên", Color.FromArgb(241, 245, 249), UITheme.DarkNavy);
            lblPillActive = TaoPill("Đang làm việc: 0", Color.FromArgb(220, 252, 231), Color.FromArgb(22, 163, 74));
            lblPillInactive = TaoPill("Đã nghỉ: 0", Color.FromArgb(254, 242, 242), Color.FromArgb(220, 38, 38));
            SvgIconHelper.SetLabel(lblPillTotal, "users", null, 14, UITheme.DarkNavy);
            SvgIconHelper.SetLabel(lblPillActive, "check-circle", null, 14, Color.FromArgb(22, 163, 74));
            SvgIconHelper.SetLabel(lblPillInactive, "pause-circle", null, 14, Color.FromArgb(220, 38, 38));

            pnlStatsPills.Controls.Add(lblPillTotal);
            pnlStatsPills.Controls.Add(lblPillActive);
            pnlStatsPills.Controls.Add(lblPillInactive);

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(pnlStatsPills);
            cardMain.Controls.Add(pnlHeader);

            // 2. Thanh tìm kiếm, bộ lọc vị trí/trạng thái và nút thao tác
            var pnlToolbar = new Panel
            {
                Location = new Point(24, 114),
                Height = 42,
                Width = cardMain.ClientSize.Width - 48,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Transparent
            };

            var pnlLeftFilter = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = new Padding(0, 0, 10, 0),
                BackColor = Color.Transparent
            };
            pnlLeftFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pnlLeftFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 195F));
            pnlLeftFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165F));
            pnlLeftFilter.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var pnlSearch = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 8, 0),
                BackColor = Color.White
            };
            pnlSearch.Paint += (s, e) => UITheme.DrawInputBox(s, e, 6);

            var lblIconSearch = new Label
            {
                Text = "",
                ForeColor = UITheme.TextMuted,
                Size = new Size(32, 26),
                Location = new Point(8, 7),
                TextAlign = ContentAlignment.MiddleCenter
            };
            SvgIconHelper.SetLabel(lblIconSearch, "search", "", 16, UITheme.TextMuted);

            txtTim = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = UITheme.TextMain,
                Location = new Point(42, 10),
                Width = pnlSearch.Width - 52,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                PlaceholderText = "Tìm theo tên nhân viên, chức vụ, SĐT..."
            };
            txtTim.TextChanged += (_, __) => TaiDanhSachNhanVien();
            pnlSearch.Controls.Add(lblIconSearch);
            pnlSearch.Controls.Add(txtTim);

            cboLocChucVu = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5F),
                Margin = new Padding(0, 6, 8, 0)
            };
            cboLocChucVu.Items.Add("Tất cả chức vụ");
            cboLocChucVu.Items.AddRange(DanhSachChucVu);
            cboLocChucVu.SelectedIndex = 0;
            cboLocChucVu.SelectedIndexChanged += (_, __) => TaiDanhSachNhanVien();

            cboLocTrangThai = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5F),
                Margin = new Padding(0, 6, 0, 0)
            };
            cboLocTrangThai.Items.AddRange(new object[] { "Tất cả trạng thái", "Đang làm việc", "Đã nghỉ" });
            cboLocTrangThai.SelectedIndex = 0;
            cboLocTrangThai.SelectedIndexChanged += (_, __) => TaiDanhSachNhanVien();

            pnlLeftFilter.Controls.Add(pnlSearch, 0, 0);
            pnlLeftFilter.Controls.Add(cboLocChucVu, 1, 0);
            pnlLeftFilter.Controls.Add(cboLocTrangThai, 2, 0);
            pnlToolbar.Controls.Add(pnlLeftFilter);

            var btnThem = TaoNutToolbar("Thêm nhân viên", UITheme.PrimaryOrange, Color.White, true, 165);
            SvgIconHelper.SetButton(btnThem, "plus", null, 15, Color.White);
            btnThem.Click += (_, __) => MoModalThem();

            var btnSua = TaoNutToolbar("Chỉnh sửa", UITheme.PrimaryBlue, Color.White, true, 120);
            SvgIconHelper.SetButton(btnSua, "edit", null, 15, Color.White);
            btnSua.Click += (_, __) => MoModalSua();

            var btnDoiTrangThai = TaoNutToolbar("Đổi trạng thái", Color.FromArgb(255, 247, 237), UITheme.PrimaryOrange, false, 140, Color.FromArgb(254, 215, 170));
            SvgIconHelper.SetButton(btnDoiTrangThai, "refresh", null, 15, UITheme.PrimaryOrange);
            btnDoiTrangThai.Click += (_, __) => DoiTrangThaiNhanVien();

            var btnLamMoi = TaoNutToolbar("Làm mới", Color.FromArgb(248, 250, 252), UITheme.DarkNavy, false, 105, UITheme.BorderColor);
            SvgIconHelper.SetButton(btnLamMoi, "refresh", null, 15, UITheme.DarkNavy);
            btnLamMoi.Click += (_, __) =>
            {
                txtTim.Clear();
                cboLocChucVu.SelectedIndex = 0;
                cboLocTrangThai.SelectedIndex = 0;
                TaiDanhSachNhanVien();
            };

            var flowNut = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            flowNut.Controls.Add(btnThem);
            flowNut.Controls.Add(btnSua);
            flowNut.Controls.Add(btnDoiTrangThai);
            flowNut.Controls.Add(btnLamMoi);

            pnlToolbar.Controls.Add(flowNut);
            cardMain.Controls.Add(pnlToolbar);

            // 3. Bảng danh sách nhân viên
            var pnlGridWrapper = new Panel
            {
                Location = new Point(24, 168),
                Size = new Size(cardMain.ClientSize.Width - 48, cardMain.ClientSize.Height - 192),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White
            };

            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                EnableHeadersVisualStyles = false
            };
            UITheme.StyleModernGrid(grid);
            grid.CellFormatting += Grid_CellFormatting;
            grid.CellPainting += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                if (grid.Columns[e.ColumnIndex].Name == "Trạng thái" && e.Value != null)
                {
                    bool active = e.Value.ToString().Equals("Đang làm việc", StringComparison.OrdinalIgnoreCase);
                    SvgIconHelper.PaintGridIconCell(
                        e,
                        active ? "check-circle" : "pause-circle",
                        active ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38),
                        active ? "Đang làm việc" : "Đã nghỉ");
                }
            };
            grid.CellDoubleClick += (_, __) => MoModalSua();

            pnlGridWrapper.Controls.Add(grid);
            cardMain.Controls.Add(pnlGridWrapper);

            Controls.Add(cardMain);
            ResumeLayout(false);
        }

        private static Button TaoNutToolbar(string text, Color bg, Color fg, bool bold, int minWidth, Color? border = null)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(minWidth, 40),
                Padding = new Padding(10, 0, 10, 0),
                Margin = new Padding(8, 0, 0, 0),
                UseMnemonic = false,
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 9.5F, bold ? FontStyle.Bold : FontStyle.Regular),
                Cursor = Cursors.Hand
            };
            if (border.HasValue)
                btn.FlatAppearance.BorderColor = border.Value;
            else
                btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private static Label TaoPill(string text, Color bg, Color fg)
        {
            var lbl = new Label
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                AutoSize = true,
                Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(0, 0, 8, 0),
                Cursor = Cursors.Default
            };
            lbl.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1);
                using var path = UITheme.GetRoundedRectPath(rect, 6);
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1F);
                e.Graphics.DrawPath(pen, path);
            };
            return lbl;
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string colName = grid.Columns[e.ColumnIndex].Name;
            string val = e.Value?.ToString() ?? "";

            if (colName == "Trạng thái")
            {
                if (val.Equals("Đang làm việc", StringComparison.OrdinalIgnoreCase))
                {
                    e.Value = "Đang làm việc";
                    e.CellStyle.ForeColor = Color.FromArgb(22, 163, 74);
                    e.CellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                }
                else
                {
                    e.Value = "Đã nghỉ";
                    e.CellStyle.ForeColor = Color.FromArgb(220, 38, 38);
                    e.CellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
                }
                e.FormattingApplied = true;
            }
            else if (colName == "Tài khoản phần mềm")
            {
                if (val == "Chưa cấp")
                {
                    e.CellStyle.ForeColor = UITheme.TextMuted;
                    e.CellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Italic);
                }
                else
                {
                    e.CellStyle.ForeColor = UITheme.PrimaryBlue;
                    e.CellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                }
            }
        }

        private void TaiDanhSachNhanVien()
        {
            try
            {
                string kw = txtTim?.Text.Trim() ?? "";
                string chucVuLoc = cboLocChucVu != null && cboLocChucVu.SelectedIndex > 0 ? cboLocChucVu.Text : null;
                string trangThaiLoc = cboLocTrangThai != null && cboLocTrangThai.SelectedIndex > 0 ? cboLocTrangThai.Text : null;

                var pars = new List<SqlParameter>
                {
                    new SqlParameter("@kw", "%" + kw + "%")
                };

                string dieuKien = "(n.HoTen ILIKE @kw OR n.ChucVu ILIKE @kw OR n.SoDienThoai ILIKE @kw)";
                if (!string.IsNullOrEmpty(chucVuLoc))
                {
                    dieuKien += " AND n.ChucVu = @cv";
                    pars.Add(new SqlParameter("@cv", chucVuLoc));
                }
                if (!string.IsNullOrEmpty(trangThaiLoc))
                {
                    dieuKien += " AND n.TrangThai = @tt";
                    pars.Add(new SqlParameter("@tt", trangThaiLoc));
                }

                string sql = $@"
                    SELECT
                        n.MaNhanVien,
                        n.MaNhanVien AS ""Mã NV"",
                        n.HoTen AS ""Họ và tên"",
                        n.ChucVu AS ""Chức vụ"",
                        n.SoDienThoai AS ""Số điện thoại"",
                        CASE
                            WHEN t.MaTaiKhoan IS NOT NULL THEN 'Có (' || t.TenDangNhap || ')'
                            ELSE 'Chưa cấp'
                        END AS ""Tài khoản phần mềm"",
                        n.TrangThai AS ""Trạng thái"",
                        t.MaTaiKhoan
                    FROM NhanVien n
                    LEFT JOIN TaiKhoan t ON t.MaNhanVien = n.MaNhanVien
                    WHERE {dieuKien}
                    ORDER BY n.MaNhanVien DESC";

                DataTable dt = DatabaseHelper.ExecuteQuery(sql, pars.ToArray());
                grid.DataSource = dt;

                if (grid.Columns.Contains("MaNhanVien")) grid.Columns["MaNhanVien"].Visible = false;
                if (grid.Columns.Contains("MaTaiKhoan")) grid.Columns["MaTaiKhoan"].Visible = false;

                if (grid.Columns.Contains("Mã NV"))
                {
                    grid.Columns["Mã NV"].FillWeight = 42;
                    grid.Columns["Mã NV"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
                if (grid.Columns.Contains("Họ và tên")) grid.Columns["Họ và tên"].FillWeight = 135;
                if (grid.Columns.Contains("Chức vụ")) grid.Columns["Chức vụ"].FillWeight = 95;
                if (grid.Columns.Contains("Số điện thoại")) grid.Columns["Số điện thoại"].FillWeight = 85;
                if (grid.Columns.Contains("Tài khoản phần mềm")) grid.Columns["Tài khoản phần mềm"].FillWeight = 105;
                if (grid.Columns.Contains("Trạng thái")) grid.Columns["Trạng thái"].FillWeight = 88;
                UITheme.DongBoCanLeTieuDe(grid);

                int dangLam = 0;
                int daNghi = 0;
                foreach (DataRow r in dt.Rows)
                {
                    string tt = r["Trạng thái"]?.ToString() ?? "";
                    if (tt.Equals("Đang làm việc", StringComparison.OrdinalIgnoreCase))
                        dangLam++;
                    else
                        daNghi++;
                }

                lblPillTotal.Text = $"Tổng: {dt.Rows.Count} nhân viên";
                lblPillActive.Text = $"Đang làm việc: {dangLam}";
                lblPillInactive.Text = $"Đã nghỉ: {daNghi}";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tải danh sách nhân viên: " + ex.Message, "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MoModalThem()
        {
            using var f = new frmNhanVienModal();
            if (f.ShowDialog(this) == DialogResult.OK)
            {
                TaiDanhSachNhanVien();
            }
        }

        private void MoModalSua()
        {
            if (grid.CurrentRow == null)
            {
                MessageBox.Show("Vui lòng chọn một nhân viên để chỉnh sửa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int idNV = Convert.ToInt32(grid.CurrentRow.Cells["MaNhanVien"].Value);
            using var f = new frmNhanVienModal(idNV);
            if (f.ShowDialog(this) == DialogResult.OK)
            {
                TaiDanhSachNhanVien();
            }
        }

        private void DoiTrangThaiNhanVien()
        {
            if (grid.CurrentRow == null)
            {
                MessageBox.Show("Vui lòng chọn một nhân viên cần đổi trạng thái.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int idNV = Convert.ToInt32(grid.CurrentRow.Cells["MaNhanVien"].Value);
            string hoTen = grid.CurrentRow.Cells["Họ và tên"]?.Value?.ToString() ?? "";
            string ttHienTai = grid.CurrentRow.Cells["Trạng thái"]?.Value?.ToString() ?? "Đang làm việc";
            bool coTaiKhoan = grid.CurrentRow.Cells["MaTaiKhoan"].Value != DBNull.Value && grid.CurrentRow.Cells["MaTaiKhoan"].Value != null;

            if (idNV == Session.MaNhanVien)
            {
                MessageBox.Show("Bạn không thể đổi trạng thái hồ sơ của chính mình đang đăng nhập!", "Cảnh báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string ttMoi = ttHienTai.Equals("Đang làm việc", StringComparison.OrdinalIgnoreCase)
                ? "Đã nghỉ"
                : "Đang làm việc";

            string canhBaoTK = (ttMoi == "Đã nghỉ" && coTaiKhoan)
                ? "\n\nLưu ý: Nhân viên này đang có tài khoản đăng nhập. Nếu muốn thu hồi quyền truy cập, hãy xóa hoặc đổi quyền trong mục Tài khoản & Phân quyền."
                : "";

            if (MessageBox.Show($"Chuyển trạng thái nhân viên [{hoTen}] từ \"{ttHienTai}\" sang \"{ttMoi}\"?{canhBaoTK}",
                "Xác nhận đổi trạng thái", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                DatabaseHelper.ExecuteNonQuery(
                    "UPDATE NhanVien SET TrangThai = @tt WHERE MaNhanVien = @id",
                    new[] { new SqlParameter("@tt", ttMoi), new SqlParameter("@id", idNV) });

                BaoMatHelper.GhiNhatKy(Session.TenDangNhap, "DOI_TRANG_THAI_NV",
                    $"Đổi trạng thái nhân viên [{hoTen}] (Mã NV: {idNV}) -> {ttMoi}");
                TaiDanhSachNhanVien();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể cập nhật trạng thái nhân viên: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
