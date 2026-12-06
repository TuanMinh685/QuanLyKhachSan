using System;
using System.Drawing;
using System.Security.Cryptography;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.DAL;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmTaiKhoanModal : Form
    {
        private int maTaiKhoan = 0;
        private int maNhanVien = 0;
        private bool vaiTroGocLaAdmin = false;   // vai trò trong DB trước khi sửa
        private bool laChinhMinh = false;        // đang sửa chính tài khoản đang đăng nhập
        private ComboBox cboLienKetNV;
        private ComboBox cboTrangThai;
        private readonly System.Collections.Generic.List<(int MaNV, string HoTen, string ChucVu, string SDT)> _nvChuaCoTK = new();

        public frmTaiKhoanModal(int idTK = 0, int idNV = 0)
        {
            maTaiKhoan = idTK;
            maNhanVien = idNV;

            InitializeComponent();
            InitializeComponentCustom();
            UITheme.ApplyTheme(this);

            if (maTaiKhoan > 0)
            {
                SvgIconHelper.SetLabel(lblTitle, "edit", "CHỈNH SỬA THÔNG TIN NHÂN SỰ", 18, UITheme.PrimaryBlue);
                lblSubtitle.Text = "Cập nhật hồ sơ nhân viên, mật khẩu hoặc vai trò quyền hạn";
                btnLuu.BackColor = UITheme.PrimaryBlue;
                SvgIconHelper.SetButton(btnLuu, "save", "Cập nhật", 16, Color.White);
                lblHintMatKhau.Visible = true;
                txtMatKhau.PlaceholderText = "Để trống nếu không đổi mật khẩu";
                TaiThongTin(maTaiKhoan);
            }
            else
            {
                SvgIconHelper.SetLabel(lblTitle, "plus", "THÊM MỚI NHÂN SỰ & TÀI KHOẢN", 18, UITheme.PrimaryOrange);
                lblSubtitle.Text = "Cấp tài khoản đăng nhập cho nhân viên có sẵn hoặc tạo hồ sơ nhân sự mới";
                btnLuu.BackColor = UITheme.PrimaryOrange;
                SvgIconHelper.SetButton(btnLuu, "save", "Tạo nhân sự mới", 16, Color.White);
                TaiNhanVienChuaCoTaiKhoan();
            }
        }

        private void InitializeComponentCustom()
        {
            Text = "Thông tin nhân sự & Phân quyền";
            Size = new Size(580, maTaiKhoan == 0 ? 620 : 620);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = UITheme.MainFont;

            // 1. Tiêu đề
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.White,
                Padding = new Padding(24, 14, 24, 8)
            };

            lblTitle = new Label
            {
                Text = "THÊM MỚI NHÂN SỰ & TÀI KHOẢN",
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(24, 14),
                AutoSize = true
            };

            lblSubtitle = new Label
            {
                Text = "Khai báo nhân viên mới và cấp tài khoản đăng nhập hệ thống",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(24, 40),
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
                Size = new Size(190, 40),
                Location = new Point(pnlFooter.Width - 310, 12),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.PrimaryOrange,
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

            // 3. Khung nội dung chính
            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(28, 16, 28, 16),
                BackColor = Color.White
            };

            int y = 14;
            int gap = 58;

            if (maTaiKhoan == 0)
            {
                TaoNhan(pnlBody, "Chọn nhân viên có sẵn (hoặc tạo hồ sơ mới)", 28, y);
                var pnlLienKet = TaoBox(pnlBody, 28, y + 20, 508, 36);
                cboLienKetNV = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5F) };
                cboLienKetNV.Items.Add("-- Tạo hồ sơ nhân viên mới --");
                cboLienKetNV.SelectedIndex = 0;
                cboLienKetNV.SelectedIndexChanged += CboLienKetNV_SelectedIndexChanged;
                pnlLienKet.Controls.Add(cboLienKetNV);
                y += gap;
            }

            // Họ tên
            TaoNhan(pnlBody, "Họ và tên nhân viên *", 28, y);
            var pnlHoTen = TaoBox(pnlBody, 28, y + 20, 508, 36);
            txtHoTen = new TextBox { BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5F), Dock = DockStyle.Fill, PlaceholderText = "Nguyễn Văn A" };
            pnlHoTen.Controls.Add(txtHoTen);

            // Chức vụ & Số điện thoại
            y += gap;
            TaoNhan(pnlBody, "Chức vụ *", 28, y);
            var pnlChucVu = TaoBox(pnlBody, 28, y + 20, 245, 36);
            cboChucVu = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5F) };
            cboChucVu.Items.AddRange(frmNhanVien.DanhSachChucVu);
            cboChucVu.SelectedIndex = 1;
            pnlChucVu.Controls.Add(cboChucVu);

            TaoNhan(pnlBody, "Số điện thoại *", 291, y);
            var pnlSDT = TaoBox(pnlBody, 291, y + 20, 245, 36);
            txtSDT = new TextBox { BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5F), Dock = DockStyle.Fill, MaxLength = 15, PlaceholderText = "09xxxxxxxx" };
            pnlSDT.Controls.Add(txtSDT);

            // Tên đăng nhập
            y += gap;
            TaoNhan(pnlBody, "Tên đăng nhập hệ thống *", 28, y);
            var pnlUser = TaoBox(pnlBody, 28, y + 20, 508, 36);
            txtTenDangNhap = new TextBox { BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5F), Dock = DockStyle.Fill, PlaceholderText = "Ít nhất 4 ký tự" };
            pnlUser.Controls.Add(txtTenDangNhap);

            // Mật khẩu
            y += gap;
            TaoNhan(pnlBody, "Mật khẩu đăng nhập *", 28, y);
            var pnlPass = TaoBox(pnlBody, 28, y + 20, 508, 36);
            txtMatKhau = new TextBox { BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5F), Dock = DockStyle.Fill, UseSystemPasswordChar = true, PlaceholderText = "Ít nhất 8 ký tự" };
            pnlPass.Controls.Add(txtMatKhau);

            lblHintMatKhau = new Label
            {
                Text = "Khi sửa: để trống nếu không muốn đổi mật khẩu.",
                Visible = false,
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
                ForeColor = UITheme.TextMuted,
                Location = new Point(28, y + 58),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblHintMatKhau, "lightbulb", null, 13, UITheme.PrimaryOrange);
            pnlBody.Controls.Add(lblHintMatKhau);

            // Vai trò
            y += gap + 18;
            TaoNhan(pnlBody, "Vai trò & Phân quyền truy cập *", 28, y);
            var pnlRole = TaoBox(pnlBody, 28, y + 20, 508, 36);
            cboVaiTro = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5F) };
            cboVaiTro.Items.AddRange(new object[] { "Admin - Quản trị viên (Toàn quyền hệ thống)", "LeTan - Lễ tân thu ngân (Nghiệp vụ phòng & hóa đơn)" });
            cboVaiTro.SelectedIndex = 1;
            pnlRole.Controls.Add(cboVaiTro);

            if (maTaiKhoan > 0)
            {
                y += gap;
                TaoNhan(pnlBody, "Trạng thái làm việc *", 28, y);
                var pnlTT = TaoBox(pnlBody, 28, y + 20, 508, 36);
                cboTrangThai = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5F) };
                cboTrangThai.Items.AddRange(new object[] { "Đang làm việc", "Đã nghỉ việc" });
                cboTrangThai.SelectedIndex = 0;
                pnlTT.Controls.Add(cboTrangThai);
            }

            Controls.Add(pnlBody);
            // QUAN TRỌNG: WinForms xếp control Dock theo z-order từ DƯỚI lên. Nếu body (Fill) nằm dưới
            // header/footer thì nó chiếm cả form và 72px đầu (ô "Họ tên") bị header che mất.
            // BringToFront đưa body lên trên cùng để nó được xếp SAU cùng, vào phần còn trống giữa header và footer.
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

        private void TaiNhanVienChuaCoTaiKhoan()
        {
            if (cboLienKetNV == null) return;
            try
            {
                _nvChuaCoTK.Clear();
                string sql = @"
                    SELECT n.MaNhanVien, n.HoTen, n.ChucVu, n.SoDienThoai
                    FROM NhanVien n
                    LEFT JOIN TaiKhoan t ON t.MaNhanVien = n.MaNhanVien
                    WHERE t.MaTaiKhoan IS NULL
                      AND n.TrangThai = 'Đang làm việc'
                    ORDER BY n.HoTen";

                using var conn = DatabaseHelper.GetConnection();
                conn.Open();
                using var cmd = new SqlCommand(sql, conn);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    int id = Convert.ToInt32(r["MaNhanVien"]);
                    string ten = r["HoTen"].ToString();
                    string cv = r["ChucVu"].ToString();
                    string sdt = r["SoDienThoai"] == DBNull.Value ? "" : r["SoDienThoai"].ToString();
                    _nvChuaCoTK.Add((id, ten, cv, sdt));
                    cboLienKetNV.Items.Add($"{ten} ({cv}) - {sdt}");
                }
            }
            catch { }
        }

        private void CboLienKetNV_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = cboLienKetNV.SelectedIndex;
            if (idx <= 0 || idx - 1 >= _nvChuaCoTK.Count)
            {
                maNhanVien = 0;
                txtHoTen.ReadOnly = false;
                txtSDT.ReadOnly = false;
                cboChucVu.Enabled = true;
                txtHoTen.Clear();
                txtSDT.Clear();
                cboChucVu.SelectedIndex = 1;
                return;
            }

            var nv = _nvChuaCoTK[idx - 1];
            maNhanVien = nv.MaNV;
            txtHoTen.Text = nv.HoTen;
            txtSDT.Text = nv.SDT;

            int idxCv = cboChucVu.FindStringExact(nv.ChucVu);
            if (idxCv < 0 && !string.IsNullOrWhiteSpace(nv.ChucVu))
            {
                cboChucVu.Items.Add(nv.ChucVu);
                idxCv = cboChucVu.Items.Count - 1;
            }
            cboChucVu.SelectedIndex = idxCv >= 0 ? idxCv : 1;

            txtHoTen.ReadOnly = true;
            txtSDT.ReadOnly = true;
            cboChucVu.Enabled = false;
        }

        private void TaiThongTin(int id)
        {
            try
            {
                string sql = @"
                    SELECT t.TenDangNhap, t.VaiTro, n.HoTen, n.ChucVu, n.SoDienThoai, n.TrangThai
                    FROM TaiKhoan t
                    JOIN NhanVien n ON n.MaNhanVien = t.MaNhanVien
                    WHERE t.MaTaiKhoan = @id";

                using var conn = DatabaseHelper.GetConnection();
                conn.Open();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", id);
                using var r = cmd.ExecuteReader();

                if (r.Read())
                {
                    txtTenDangNhap.Text = r["TenDangNhap"].ToString();
                    txtHoTen.Text = r["HoTen"].ToString();
                    txtSDT.Text = r["SoDienThoai"] == DBNull.Value ? "" : r["SoDienThoai"].ToString();

                    string chucVu = r["ChucVu"].ToString();
                    int idxCv = cboChucVu.FindStringExact(chucVu);
                    cboChucVu.SelectedIndex = idxCv >= 0 ? idxCv : 1;

                    string vaiTro = r["VaiTro"].ToString();
                    vaiTroGocLaAdmin = vaiTro.Equals("Admin", StringComparison.OrdinalIgnoreCase);
                    cboVaiTro.SelectedIndex = vaiTroGocLaAdmin ? 0 : 1;

                    if (cboTrangThai != null)
                    {
                        string trangThai = r["TrangThai"] == DBNull.Value ? "Đang làm việc" : r["TrangThai"].ToString();
                        int idxTT = cboTrangThai.FindStringExact(trangThai);
                        cboTrangThai.SelectedIndex = idxTT >= 0 ? idxTT : 0;
                    }

                    // Sửa chính tài khoản đang đăng nhập: khóa vai trò, trạng thái và tên đăng nhập.
                    // Tránh tự hạ quyền (mất quyền Admin), tự cho mình nghỉ việc hoặc đổi tên làm phiên đăng nhập bị lệch.
                    laChinhMinh = txtTenDangNhap.Text.Equals(Session.TenDangNhap, StringComparison.OrdinalIgnoreCase);
                    if (laChinhMinh)
                    {
                        cboVaiTro.Enabled = false;
                        if (cboTrangThai != null) cboTrangThai.Enabled = false;
                        txtTenDangNhap.ReadOnly = true;
                        lblSubtitle.Text = "Đây là tài khoản của bạn: không đổi được vai trò, trạng thái và tên đăng nhập";
                    }
                }
            }
            catch { }
        }

        private static string HashPassword(string password)
        {
            return BaoMatHelper.BamMatKhau(password);
        }

        private void LuuDuLieu()
        {
            if (string.IsNullOrWhiteSpace(txtHoTen.Text))
            {
                MessageBox.Show("Vui lòng nhập họ tên nhân viên.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtHoTen.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtTenDangNhap.Text) || txtTenDangNhap.Text.Trim().Length < 4)
            {
                MessageBox.Show("Tên đăng nhập bắt buộc và phải có ít nhất 4 ký tự.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtTenDangNhap.Focus();
                return;
            }

            string vaiTro = cboVaiTro.SelectedIndex == 0 ? "Admin" : "LeTan";
            string chucVu = cboChucVu.Text;
            string hoTen = txtHoTen.Text.Trim();
            string sdt = txtSDT.Text.Trim();
            string user = txtTenDangNhap.Text.Trim();

            if (string.IsNullOrWhiteSpace(sdt))
            {
                MessageBox.Show("Vui lòng nhập số điện thoại nhân viên.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtSDT.Focus();
                return;
            }
            if (!System.Text.RegularExpressions.Regex.IsMatch(sdt, @"^(0|\+84)\d{8,10}$"))
            {
                MessageBox.Show("Số điện thoại không hợp lệ (ví dụ: 0901234567 hoặc +84901234567).", "Sai định dạng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtSDT.Focus();
                return;
            }

            if (maTaiKhoan == 0)
            {
                // TẠO MỚI
                var ktDoManh = BaoMatHelper.KiemTraDoManhMatKhau(txtMatKhau.Text);
                if (!ktDoManh.HopLe)
                {
                    MessageBox.Show(ktDoManh.ThongBao, "Chính sách mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtMatKhau.Focus();
                    return;
                }

                try
                {
                    using var conn = DatabaseHelper.GetConnection();
                    conn.Open();
                    using var tx = conn.BeginTransaction();

                    int newMaNV = maNhanVien;
                    if (newMaNV <= 0)
                    {
                        string sqlNV = "INSERT INTO NhanVien (HoTen, ChucVu, SoDienThoai) VALUES (@ten, @cv, @sdt) RETURNING MaNhanVien";
                        using var cmd = new SqlCommand(sqlNV, conn, tx);
                        cmd.Parameters.AddWithValue("@ten", hoTen);
                        cmd.Parameters.AddWithValue("@cv", chucVu);
                        cmd.Parameters.AddWithValue("@sdt", sdt ?? "");
                        newMaNV = Convert.ToInt32(cmd.ExecuteScalar());
                    }

                    string sqlTK = "INSERT INTO TaiKhoan (TenDangNhap, MatKhau, VaiTro, MaNhanVien) VALUES (@user, @pass, @role, @nv)";
                    using (var cmd = new SqlCommand(sqlTK, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@user", user);
                        cmd.Parameters.AddWithValue("@pass", HashPassword(txtMatKhau.Text));
                        cmd.Parameters.AddWithValue("@role", vaiTro);
                        cmd.Parameters.AddWithValue("@nv", newMaNV);
                        cmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                    BaoMatHelper.GhiNhatKy(Session.TenDangNhap, "TAO_TAI_KHOAN", $"Tạo mới tài khoản [{user}] cho nhân sự [{hoTen}], chức vụ [{chucVu}], vai trò [{vaiTro}]");
                    MessageBox.Show($"Tạo mới nhân viên & tài khoản [{user}] thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (PostgresException pex) when (pex.SqlState == PostgresErrorCodes.UniqueViolation)
                {
                    string cName = pex.ConstraintName ?? pex.MessageText ?? "";
                    if (cName.IndexOf("manhanvien", StringComparison.OrdinalIgnoreCase) >= 0)
                        MessageBox.Show("Nhân viên này đã được cấp tài khoản hệ thống trước đó.", "Trùng nhân sự", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else
                        MessageBox.Show($"Tên đăng nhập [{user}] đã tồn tại. Vui lòng chọn tên khác.", "Trùng tên đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtTenDangNhap.Focus();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Không thể tạo tài khoản:\n" + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                // CẬP NHẬT
                if (!string.IsNullOrWhiteSpace(txtMatKhau.Text))
                {
                    var ktDoManh = BaoMatHelper.KiemTraDoManhMatKhau(txtMatKhau.Text);
                    if (!ktDoManh.HopLe)
                    {
                        MessageBox.Show(ktDoManh.ThongBao, "Chính sách mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        txtMatKhau.Focus();
                        return;
                    }
                }

                try
                {
                    using var conn = DatabaseHelper.GetConnection();
                    conn.Open();
                    using var tx = conn.BeginTransaction();

                    // Bảo vệ ở tầng lưu (ngoài việc khóa ô trên giao diện): không tự hạ quyền mình,
                    // và không hạ quyền Admin cuối cùng để hệ thống luôn còn người vào được các màn Admin.
                    if (vaiTroGocLaAdmin && vaiTro != "Admin")
                    {
                        int soAdminKhac;
                        using (var cmdChk = new SqlCommand(
                            "SELECT COUNT(*) FROM TaiKhoan WHERE UPPER(VaiTro) = 'ADMIN' AND MaTaiKhoan <> @id", conn, tx))
                        {
                            cmdChk.Parameters.AddWithValue("@id", maTaiKhoan);
                            soAdminKhac = Convert.ToInt32(cmdChk.ExecuteScalar());
                        }

                        if (laChinhMinh || soAdminKhac == 0)
                        {
                            tx.Rollback();
                            MessageBox.Show(laChinhMinh
                                    ? "Bạn không thể tự hạ quyền chính mình."
                                    : "Hệ thống phải còn ít nhất một tài khoản Admin. Hãy tạo hoặc nâng quyền một Admin khác trước.",
                                "Không thể đổi vai trò", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                    }

                    string trangThai = cboTrangThai?.Text ?? "Đang làm việc";
                    if (laChinhMinh && trangThai != "Đang làm việc")
                    {
                        tx.Rollback();
                        MessageBox.Show("Bạn không thể tự chuyển tài khoản đang đăng nhập sang trạng thái 'Đã nghỉ việc'.",
                            "Không thể đổi trạng thái", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    string sqlNV = "UPDATE NhanVien SET HoTen = @ten, ChucVu = @cv, SoDienThoai = @sdt, TrangThai = @tt WHERE MaNhanVien = @nv";
                    using (var cmd = new SqlCommand(sqlNV, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ten", hoTen);
                        cmd.Parameters.AddWithValue("@cv", chucVu);
                        cmd.Parameters.AddWithValue("@sdt", sdt);
                        cmd.Parameters.AddWithValue("@tt", trangThai);
                        cmd.Parameters.AddWithValue("@nv", maNhanVien);
                        cmd.ExecuteNonQuery();
                    }

                    string sqlTK;
                    if (!string.IsNullOrWhiteSpace(txtMatKhau.Text))
                    {
                        sqlTK = "UPDATE TaiKhoan SET TenDangNhap = @user, VaiTro = @role, MatKhau = @pass WHERE MaTaiKhoan = @id";
                    }
                    else
                    {
                        sqlTK = "UPDATE TaiKhoan SET TenDangNhap = @user, VaiTro = @role WHERE MaTaiKhoan = @id";
                    }

                    using (var cmd = new SqlCommand(sqlTK, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@user", user);
                        cmd.Parameters.AddWithValue("@role", vaiTro);
                        cmd.Parameters.AddWithValue("@id", maTaiKhoan);
                        if (!string.IsNullOrWhiteSpace(txtMatKhau.Text))
                        {
                            cmd.Parameters.AddWithValue("@pass", HashPassword(txtMatKhau.Text));
                        }
                        cmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                    BaoMatHelper.GhiNhatKy(Session.TenDangNhap, "CAP_NHAT_TAI_KHOAN", $"Cập nhật tài khoản [{user}], đổi mật khẩu: {!string.IsNullOrWhiteSpace(txtMatKhau.Text)}");
                    MessageBox.Show($"Cập nhật nhân viên [{hoTen}] thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (PostgresException pex) when (pex.SqlState == PostgresErrorCodes.UniqueViolation)
                {
                    MessageBox.Show($"Tên đăng nhập [{user}] đã được tài khoản khác sử dụng.", "Trùng tên đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtTenDangNhap.Focus();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Không thể cập nhật: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
