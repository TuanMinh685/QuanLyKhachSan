using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmNhanVienModal : Form
    {
        private readonly int maNhanVien;

        private Label lblTitle;
        private Label lblSubtitle;
        private TextBox txtHoTen;
        private ComboBox cboChucVu;
        private TextBox txtSDT;
        private ComboBox cboTrangThai;
        private Button btnLuu;
        private Button btnHuy;

        public frmNhanVienModal(int idNV = 0)
        {
            maNhanVien = idNV;
            InitializeComponent();
            KhoiTaoGiaoDien();
            UITheme.ApplyTheme(this);

            if (maNhanVien > 0)
            {
                SvgIconHelper.SetLabel(lblTitle, "edit", "CHỈNH SỬA HỒ SƠ NHÂN VIÊN", 18, UITheme.PrimaryBlue);
                lblSubtitle.Text = "Cập nhật họ tên, vị trí công tác, số điện thoại và trạng thái làm việc";
                btnLuu.BackColor = UITheme.PrimaryBlue;
                SvgIconHelper.SetButton(btnLuu, "save", "Cập nhật", 16, Color.White);
                TaiThongTin(maNhanVien);
            }
            else
            {
                SvgIconHelper.SetLabel(lblTitle, "plus", "THÊM NHÂN VIÊN MỚI", 18, UITheme.PrimaryOrange);
                lblSubtitle.Text = "Lưu hồ sơ nhân sự theo bộ phận (không bắt buộc cấp tài khoản đăng nhập)";
                btnLuu.BackColor = UITheme.PrimaryOrange;
                SvgIconHelper.SetButton(btnLuu, "save", "Lưu nhân viên", 16, Color.White);
            }
        }

        private void KhoiTaoGiaoDien()
        {
            Text = "Hồ sơ nhân viên";
            Size = new Size(540, 445);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = UITheme.MainFont;

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.White,
                Padding = new Padding(24, 14, 24, 8)
            };

            lblTitle = new Label
            {
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(24, 14),
                AutoSize = true
            };
            lblSubtitle = new Label
            {
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(24, 40),
                AutoSize = true
            };
            var pnlDivider = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.BorderColor
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(pnlDivider);
            Controls.Add(pnlHeader);

            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 65,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(24, 12, 24, 12)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(UITheme.BorderColor, 1F);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnLuu = new Button
            {
                Size = new Size(165, 40),
                Location = new Point(pnlFooter.Width - 285, 12),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnLuu.FlatAppearance.BorderSize = 0;
            btnLuu.Click += (_, __) => LuuDuLieu();

            btnHuy = new Button
            {
                Text = "Đóng",
                Size = new Size(98, 40),
                Location = new Point(pnlFooter.Width - 112, 12),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = UITheme.TextMuted,
                Font = new Font("Segoe UI", 9.5F),
                Cursor = Cursors.Hand
            };
            btnHuy.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnHuy.Click += (_, __) => Close();
            SvgIconHelper.SetButton(btnHuy, "x", null, 15, UITheme.TextMuted);

            pnlFooter.Controls.Add(btnLuu);
            pnlFooter.Controls.Add(btnHuy);
            Controls.Add(pnlFooter);

            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(28, 16, 28, 16),
                BackColor = Color.White
            };

            int y = 16;
            int gap = 66;

            TaoNhan(pnlBody, "Họ và tên nhân viên *", 28, y);
            var pnlHoTen = TaoBox(pnlBody, 28, y + 20, 468, 36);
            txtHoTen = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5F),
                Dock = DockStyle.Fill,
                PlaceholderText = "Ví dụ: Nguyễn Văn An"
            };
            pnlHoTen.Controls.Add(txtHoTen);

            y += gap;
            TaoNhan(pnlBody, "Vị trí / Bộ phận *", 28, y);
            var pnlChucVu = TaoBox(pnlBody, 28, y + 20, 224, 36);
            cboChucVu = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F)
            };
            cboChucVu.Items.AddRange(frmNhanVien.DanhSachChucVu);
            cboChucVu.SelectedIndex = 1;
            pnlChucVu.Controls.Add(cboChucVu);

            TaoNhan(pnlBody, "Số điện thoại *", 272, y);
            var pnlSDT = TaoBox(pnlBody, 272, y + 20, 224, 36);
            txtSDT = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5F),
                Dock = DockStyle.Fill,
                PlaceholderText = "09xxxxxxxx"
            };
            pnlSDT.Controls.Add(txtSDT);

            y += gap;
            TaoNhan(pnlBody, "Trạng thái làm việc *", 28, y);
            var pnlTrangThai = TaoBox(pnlBody, 28, y + 20, 468, 36);
            cboTrangThai = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F)
            };
            cboTrangThai.Items.AddRange(new object[] { "Đang làm việc", "Đã nghỉ" });
            cboTrangThai.SelectedIndex = 0;
            pnlTrangThai.Controls.Add(cboTrangThai);

            Controls.Add(pnlBody);
            pnlBody.BringToFront();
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

        private void TaiThongTin(int id)
        {
            try
            {
                string sql = "SELECT HoTen, ChucVu, SoDienThoai, TrangThai FROM NhanVien WHERE MaNhanVien = @id";
                using var conn = DatabaseHelper.GetConnection();
                conn.Open();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", id);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) return;

                txtHoTen.Text = r["HoTen"].ToString();
                txtSDT.Text = r["SoDienThoai"] == DBNull.Value ? "" : r["SoDienThoai"].ToString();

                string chucVu = r["ChucVu"].ToString();
                int idxCv = cboChucVu.FindStringExact(chucVu);
                if (idxCv < 0 && !string.IsNullOrWhiteSpace(chucVu))
                {
                    cboChucVu.Items.Add(chucVu);
                    idxCv = cboChucVu.Items.Count - 1;
                }
                cboChucVu.SelectedIndex = idxCv >= 0 ? idxCv : 0;

                string trangThai = r["TrangThai"].ToString();
                int idxTt = cboTrangThai.FindStringExact(trangThai);
                cboTrangThai.SelectedIndex = idxTt >= 0 ? idxTt : 0;

                if (maNhanVien == Session.MaNhanVien)
                {
                    cboTrangThai.Enabled = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không tải được thông tin nhân viên: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LuuDuLieu()
        {
            string hoTen = txtHoTen.Text.Trim();
            string chucVu = cboChucVu.Text.Trim();
            string sdt = txtSDT.Text.Trim();
            string trangThai = cboTrangThai.Text.Trim();

            if (string.IsNullOrWhiteSpace(hoTen))
            {
                MessageBox.Show("Vui lòng nhập họ tên nhân viên.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtHoTen.Focus();
                return;
            }

            string digits = new string(sdt.Where(char.IsDigit).ToArray());
            if (string.IsNullOrWhiteSpace(sdt) || digits.Length < 9 || digits.Length > 15)
            {
                MessageBox.Show("Số điện thoại không hợp lệ (cần từ 9 đến 15 chữ số).", "Kiểm tra số điện thoại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtSDT.Focus();
                return;
            }

            if (maNhanVien == Session.MaNhanVien && trangThai != "Đang làm việc")
            {
                MessageBox.Show("Bạn không thể chuyển hồ sơ của chính mình sang trạng thái Đã nghỉ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (maNhanVien == 0)
                {
                    string sql = @"
                        INSERT INTO NhanVien (HoTen, ChucVu, SoDienThoai, TrangThai)
                        VALUES (@ten, @cv, @sdt, @tt)";
                    DatabaseHelper.ExecuteNonQuery(sql, new[]
                    {
                        new SqlParameter("@ten", hoTen),
                        new SqlParameter("@cv", chucVu),
                        new SqlParameter("@sdt", sdt),
                        new SqlParameter("@tt", trangThai)
                    });
                    BaoMatHelper.GhiNhatKy(Session.TenDangNhap, "THEM_NHAN_VIEN", $"Thêm nhân viên [{hoTen}] - Vị trí [{chucVu}]");
                    MessageBox.Show($"Đã thêm nhân viên [{hoTen}] ({chucVu}) thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    string sql = @"
                        UPDATE NhanVien
                        SET HoTen = @ten,
                            ChucVu = @cv,
                            SoDienThoai = @sdt,
                            TrangThai = @tt
                        WHERE MaNhanVien = @id";
                    DatabaseHelper.ExecuteNonQuery(sql, new[]
                    {
                        new SqlParameter("@ten", hoTen),
                        new SqlParameter("@cv", chucVu),
                        new SqlParameter("@sdt", sdt),
                        new SqlParameter("@tt", trangThai),
                        new SqlParameter("@id", maNhanVien)
                    });
                    BaoMatHelper.GhiNhatKy(Session.TenDangNhap, "CAP_NHAT_NHAN_VIEN", $"Cập nhật nhân viên [{hoTen}] - Vị trí [{chucVu}] - Trạng thái [{trangThai}]");
                    MessageBox.Show($"Đã cập nhật thông tin nhân viên [{hoTen}]!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể lưu hồ sơ nhân viên:\n" + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
