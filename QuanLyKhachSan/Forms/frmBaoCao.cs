using System;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class frmBaoCao : Form
    {
        private BaoCaoDAL baoCaoDAL = new BaoCaoDAL();
        private int currentTabIndex = 0; // 0: Doanh thu, 1: Cong suat, 2: Khach hang

        private DataTable _dtCongSuat;
        private DataTable _dtLuotDat;

        public frmBaoCao()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this);
        }

        private void frmBaoCao_Load(object sender, EventArgs e)
        {
            UITheme.StyleModernGrid(dgvDoanhThu);
            UITheme.StyleModernGrid(dgvTopDichVu);
            UITheme.StyleModernGrid(dgvCongSuat);
            UITheme.StyleModernGrid(dgvLuotDat);
            UITheme.StyleModernGrid(dgvTopKhachHang);
            dgvTopKhachHang.CellPainting -= DgvTopKhachHang_CellPainting;
            dgvTopKhachHang.CellPainting += DgvTopKhachHang_CellPainting;

            // Gán tiêu đề kèm biểu tượng SVG cho các thẻ KPI và các tab báo cáo
            SvgIconHelper.SetLabel(lblKpi1Title, "coins", "TỔNG DOANH THU", 16, UITheme.PrimaryOrange);
            SvgIconHelper.SetLabel(lblKpi2Title, "hotel", "DOANH THU PHÒNG", 16, UITheme.PrimaryBlue);
            SvgIconHelper.SetLabel(lblKpi3Title, "bell", "DOANH THU DỊCH VỤ", 16, UITheme.SuccessGreen);
            SvgIconHelper.SetLabel(lblKpi4Title, "receipt", "HÓA ĐƠN ĐÃ THU", 16, Color.FromArgb(124, 58, 237));
            SvgIconHelper.SetLabel(lblVipTitle, "award", "CHÍNH SÁCH KHÁCH HÀNG VIP", 18, Color.FromArgb(180, 83, 9));

            SvgIconHelper.SetButton(btnTabDoanhThu, "bar-chart", "Doanh Thu & Dịch Vụ", 16);
            SvgIconHelper.SetButton(btnTabCongSuat, "hotel", "Công Suất & Lượt Đặt", 16);
            SvgIconHelper.SetButton(btnTabKhachHang, "crown", "Khách Hàng VIP", 16);

            SvgIconHelper.SetButton(btnLoc, "search", "Lọc dữ liệu", 15, Color.White);
            SvgIconHelper.SetButton(btnXuatExcel, "download", "Xuất Excel", 15, UITheme.DarkNavy);

            dtpTuNgay.Value = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            dtpDenNgay.Value = DateTime.Now;

            pnlChartCongSuat.Location = new Point(18, 50);
            pnlChartCongSuat.Size = new Size(cardGridRight.Width - 36, cardGridRight.Height - 68);
            pnlChartCongSuat.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            pnlChartCongSuat.Paint -= pnlChartCongSuat_Paint;
            pnlChartCongSuat.Paint += pnlChartCongSuat_Paint;
            pnlChartCongSuat.Resize += (_, __) => pnlChartCongSuat.Invalidate();

            SwitchTab(0);
            NapDuLieuBaoCao();
        }

        private void DrawFigmaCard(object sender, PaintEventArgs e) => UITheme.DrawCard(sender, e);

        private void DrawPillBorder(object sender, PaintEventArgs e)
        {
            if (sender is Button btn)
            {
                btn.Region = new Region(UITheme.GetRoundedRectPath(new Rectangle(0, 0, btn.Width, btn.Height), 6));
            }
        }

        private void SwitchTab(int tabIndex)
        {
            currentTabIndex = tabIndex;

            // Đặt lại màu nút chuyển tab
            Color activeBg = UITheme.PrimaryOrange;
            Color inactiveBg = Color.White;
            Color activeFg = Color.White;
            Color inactiveFg = UITheme.DarkNavy;

            btnTabDoanhThu.BackColor = (tabIndex == 0) ? activeBg : inactiveBg;
            btnTabDoanhThu.ForeColor = (tabIndex == 0) ? activeFg : inactiveFg;

            btnTabCongSuat.BackColor = (tabIndex == 1) ? activeBg : inactiveBg;
            btnTabCongSuat.ForeColor = (tabIndex == 1) ? activeFg : inactiveFg;

            btnTabKhachHang.BackColor = (tabIndex == 2) ? activeBg : inactiveBg;
            btnTabKhachHang.ForeColor = (tabIndex == 2) ? activeFg : inactiveFg;

            if (tabIndex == 0)
            {
                // Tab 1: Doanh thu & Dịch vụ
                lblGridTitle.Text = "Hóa Đơn Theo Khoảng Thời Gian";
                dgvDoanhThu.Visible = true;
                dgvCongSuat.Visible = false;
                dgvTopKhachHang.Visible = false;

                lblTopDvTitle.Text = "Top 5 Dịch Vụ Doanh Thu Cao";
                dgvTopDichVu.Visible = true;
                pnlChartCongSuat.Visible = false;
                dgvLuotDat.Visible = false;
                pnlVipInfo.Visible = false;
            }
            else if (tabIndex == 1)
            {
                // Tab 2: Công suất & Lượt đặt (Bảng bên trái + Biểu đồ trực quan bên phải)
                lblGridTitle.Text = "Báo Cáo Công Suất Sử Dụng Phòng (%)";
                dgvDoanhThu.Visible = false;
                dgvCongSuat.Visible = true;
                dgvTopKhachHang.Visible = false;
                DinhDangBangCongSuat();

                lblTopDvTitle.Text = "Biểu Đồ Trực Quan Tỷ Lệ Lấp Đầy & Đặt Phòng";
                dgvTopDichVu.Visible = false;
                pnlChartCongSuat.Visible = true;
                dgvLuotDat.Visible = false;
                pnlVipInfo.Visible = false;

                pnlChartCongSuat.Invalidate();
            }
            else
            {
                // Tab 3: Khách hàng thân thiết VIP
                lblGridTitle.Text = "Top Khách Hàng Chi Tiêu Cao Nhất";
                dgvDoanhThu.Visible = false;
                dgvCongSuat.Visible = false;
                dgvTopKhachHang.Visible = true;
                DinhDangBangTopKhachHang();

                lblTopDvTitle.Text = "Chính Sách Khách Hàng VIP & Thân Thiết";
                dgvTopDichVu.Visible = false;
                pnlChartCongSuat.Visible = false;
                dgvLuotDat.Visible = false;
                pnlVipInfo.Visible = true;
            }
        }

        private void btnTabDoanhThu_Click(object sender, EventArgs e) => SwitchTab(0);

        private void btnTabCongSuat_Click(object sender, EventArgs e) => SwitchTab(1);

        private void btnTabKhachHang_Click(object sender, EventArgs e) => SwitchTab(2);

        public void TaiLaiDuLieu()
        {
            if (IsHandleCreated && !IsDisposed)
            {
                NapDuLieuBaoCao();
            }
        }

        private void NapDuLieuBaoCao()
        {
            try
            {
                DateTime tu = dtpTuNgay.Value.Date;
                DateTime den = dtpDenNgay.Value.Date;

                // 1. KPI Doanh Thu Thực Tế
                DataTable dtKpi = baoCaoDAL.LayTongQuanDoanhThu(tu, den);
                if (dtKpi.Rows.Count > 0)
                {
                    DataRow r = dtKpi.Rows[0];
                    decimal tong = Convert.ToDecimal(r["TongDoanhThu"]);
                    decimal phong = Convert.ToDecimal(r["DoanhThuPhong"]);
                    decimal dv = Convert.ToDecimal(r["DoanhThuDichVu"]);
                    int soHD = Convert.ToInt32(r["SoLuongHoaDon"]);

                    lblKpi1Value.Text = tong.ToString("N0") + " đ";
                    lblKpi2Value.Text = phong.ToString("N0") + " đ";
                    lblKpi3Value.Text = dv.ToString("N0") + " đ";
                    lblKpi4Value.Text = soHD.ToString();
                }

                // 2. Danh sách Hóa đơn
                DataTable dtHD = baoCaoDAL.LayDanhSachHoaDonTheoNgay(tu, den);
                dgvDoanhThu.DataSource = dtHD;
                string[] cotTienHoaDon = { "Tiền Phòng", "Tiền DV", "Giảm Giá", "Thực Thu", "Tiền Cọc", "Thu Tại Quầy" };
                foreach (string tenCot in cotTienHoaDon)
                {
                    if (dgvDoanhThu.Columns[tenCot] != null)
                    {
                        dgvDoanhThu.Columns[tenCot].DefaultCellStyle.Format = "N0";
                        dgvDoanhThu.Columns[tenCot].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    }
                }
                if (dgvDoanhThu.Columns["Thực Thu"] != null)
                {
                    dgvDoanhThu.Columns["Thực Thu"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    dgvDoanhThu.Columns["Thực Thu"].DefaultCellStyle.ForeColor = UITheme.PrimaryOrange;
                }

                // 3. Top Dịch vụ Doanh thu cao
                DataTable dtTop = baoCaoDAL.LayTopDichVuSuDungNhieu(tu, den);
                dgvTopDichVu.DataSource = dtTop;
                if (dgvTopDichVu.Columns["Doanh Thu"] != null)
                {
                    dgvTopDichVu.Columns["Doanh Thu"].DefaultCellStyle.Format = "N0";
                    dgvTopDichVu.Columns["Doanh Thu"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    dgvTopDichVu.Columns["Doanh Thu"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                }

                // 4. Công suất sử dụng phòng
                _dtCongSuat = baoCaoDAL.LayCongSuatPhong();
                dgvCongSuat.DataSource = _dtCongSuat;
                DinhDangBangCongSuat();

                // 5. Thống kê lượt đặt & hủy
                _dtLuotDat = baoCaoDAL.LayLuotDatPhong(tu, den);
                dgvLuotDat.DataSource = _dtLuotDat;
                if (dgvLuotDat.Columns["Lượt Đặt"] != null)
                {
                    dgvLuotDat.Columns["Lượt Đặt"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    dgvLuotDat.Columns["Lượt Đặt"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                }
                if (dgvLuotDat.Columns["Lượt Hủy"] != null)
                {
                    dgvLuotDat.Columns["Lượt Hủy"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    dgvLuotDat.Columns["Lượt Hủy"].DefaultCellStyle.ForeColor = Color.Crimson;
                }

                // 6. Top khách hàng VIP
                DataTable dtTopKH = baoCaoDAL.LayThongKeKhachHang();
                dgvTopKhachHang.DataSource = dtTopKH;
                DinhDangBangTopKhachHang();
                UITheme.DongBoCanLeTieuDe(dgvDoanhThu);
                UITheme.DongBoCanLeTieuDe(dgvTopDichVu);

                if (pnlChartCongSuat.Visible)
                {
                    pnlChartCongSuat.Invalidate();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi lấy báo cáo: " + ex.Message, "Thông báo lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DinhDangBangCongSuat()
        {
            if (dgvCongSuat.Columns["Công Suất"] != null)
            {
                dgvCongSuat.Columns["Công Suất"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dgvCongSuat.Columns["Công Suất"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                dgvCongSuat.Columns["Công Suất"].DefaultCellStyle.ForeColor = Color.FromArgb(16, 185, 129);
            }
            UITheme.DongBoCanLeTieuDe(dgvCongSuat);
        }

        private void DinhDangBangTopKhachHang()
        {
            if (dgvTopKhachHang.Columns["Tổng Chi Tiêu"] != null)
            {
                dgvTopKhachHang.Columns["Tổng Chi Tiêu"].DefaultCellStyle.Format = "N0";
                dgvTopKhachHang.Columns["Tổng Chi Tiêu"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                dgvTopKhachHang.Columns["Tổng Chi Tiêu"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                dgvTopKhachHang.Columns["Tổng Chi Tiêu"].DefaultCellStyle.ForeColor = UITheme.PrimaryOrange;
            }
            UITheme.DongBoCanLeTieuDe(dgvTopKhachHang);
        }

        private void DgvTopKhachHang_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvTopKhachHang.Columns[e.ColumnIndex].Name != "Hạng VIP" || e.Value == null) return;

            string hang = e.Value.ToString();
            string iconName = "user";
            Color iconColor = UITheme.TextMuted;
            if (hang.Contains("Kim Cương"))
            {
                iconName = "crown";
                iconColor = Color.FromArgb(79, 70, 229);
            }
            else if (hang.Contains("Vàng"))
            {
                iconName = "award";
                iconColor = Color.FromArgb(217, 119, 6);
            }
            else if (hang.Contains("Thân thiết"))
            {
                iconName = "sparkles";
                iconColor = Color.FromArgb(22, 163, 74);
            }

            SvgIconHelper.PaintGridIconCell(e, iconName, iconColor, hang);
        }

        private void pnlChartCongSuat_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = pnlChartCongSuat.Width;
            int h = pnlChartCongSuat.Height;

            if (w < 100 || h < 100) return;

            g.Clear(Color.White);

            using (Font fTitle = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (Font fNormal = new Font("Segoe UI", 9f, FontStyle.Regular))
            using (Font fBold = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font fSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular))
            using (Brush bNavy = new SolidBrush(UITheme.DarkNavy))
            using (Brush bGray = new SolidBrush(Color.FromArgb(100, 116, 139)))
            using (Brush bTrack = new SolidBrush(Color.FromArgb(241, 245, 249)))
            {
                int y = 8;

                // PHẦN 1: TỶ LỆ LẤP ĐẦY PHÒNG
                SvgIconHelper.Draw(g, "bar-chart", new Rectangle(5, y + 1, 18, 18), UITheme.PrimaryOrange);
                g.DrawString("TỶ LỆ LẤP ĐẦY THEO HẠNG PHÒNG", fTitle, bNavy, 28, y);
                y += 26;

                if (_dtCongSuat != null && _dtCongSuat.Rows.Count > 0)
                {
                    Color[] barColors = {
                        Color.FromArgb(2, 132, 199),
                        Color.FromArgb(234, 88, 12),
                        Color.FromArgb(16, 185, 129),
                        Color.FromArgb(147, 51, 234)
                    };

                    int colorIdx = 0;
                    foreach (DataRow r in _dtCongSuat.Rows)
                    {
                        string tenLoai = r["Loại Phòng"].ToString();
                        int tongPhong = Convert.ToInt32(r["Tổng Số Phòng"]);
                        int dangO = Convert.ToInt32(r["Đang Ở"]);
                        float percent = (tongPhong > 0) ? (float)dangO * 100f / tongPhong : 0f;

                        g.DrawString(tenLoai, fBold, bNavy, 5, y);
                        string statStr = $"{dangO}/{tongPhong} phòng ({percent:0.#}%)";
                        float statW = g.MeasureString(statStr, fBold).Width;
                        g.DrawString(statStr, fBold, bGray, w - statW - 10, y);
                        y += 20;

                        // Thanh tiến độ tỷ lệ phòng
                        int barW = w - 15;
                        int barH = 16;
                        var trackRect = new Rectangle(5, y, barW, barH);
                        using (GraphicsPath trackPath = UITheme.GetRoundedRectPath(trackRect, 4))
                        {
                            g.FillPath(bTrack, trackPath);
                        }

                        int fillW = Math.Max(0, (int)(barW * (percent / 100f)));
                        if (fillW > 4)
                        {
                            var fillRect = new Rectangle(5, y, fillW, barH);
                            using (GraphicsPath fillPath = UITheme.GetRoundedRectPath(fillRect, 4))
                            using (Brush bFill = new SolidBrush(barColors[colorIdx % barColors.Length]))
                            {
                                g.FillPath(bFill, fillPath);
                            }
                        }
                        colorIdx++;
                        y += 28;
                    }
                }
                else
                {
                    g.DrawString("Chưa có số liệu phòng.", fNormal, bGray, 10, y);
                    y += 30;
                }

                y += 6;
                using (Pen pLine = new Pen(Color.FromArgb(226, 232, 240), 1))
                {
                    g.DrawLine(pLine, 5, y, w - 10, y);
                }
                y += 14;

                // PHẦN 2: BIỂU ĐỒ CỘT LƯỢT ĐẶT & HỦY PHÒNG
                SvgIconHelper.Draw(g, "trending-up", new Rectangle(5, y + 1, 18, 18), UITheme.PrimaryBlue);
                g.DrawString("LƯỢT ĐẶT VÀ HỦY GẦN ĐÂY", fTitle, bNavy, 28, y);
                y += 22;

                // Chú thích màu biểu đồ
                using (Brush bDat = new SolidBrush(Color.FromArgb(16, 185, 129)))
                using (Brush bHuy = new SolidBrush(Color.FromArgb(239, 68, 68)))
                {
                    g.FillRectangle(bDat, 5, y + 3, 10, 10);
                    g.DrawString("Đặt phòng", fSmall, bNavy, 20, y + 1);

                    g.FillRectangle(bHuy, 110, y + 3, 10, 10);
                    g.DrawString("Hủy phòng", fSmall, bNavy, 125, y + 1);
                }
                y += 22;

                if (_dtLuotDat != null && _dtLuotDat.Rows.Count > 0)
                {
                    int maxDays = Math.Min(6, _dtLuotDat.Rows.Count);
                    int chartAreaH = Math.Max(70, h - y - 35);
                    int chartAreaW = w - 20;
                    int colWidth = chartAreaW / maxDays;

                    int maxVal = 1;
                    for (int i = 0; i < maxDays; i++)
                    {
                        int dat = Convert.ToInt32(_dtLuotDat.Rows[i]["Lượt Đặt"]);
                        int huy = Convert.ToInt32(_dtLuotDat.Rows[i]["Lượt Hủy"]);
                        if (dat > maxVal) maxVal = dat;
                        if (huy > maxVal) maxVal = huy;
                    }

                    int baselineY = y + chartAreaH;
                    using (Pen pAxis = new Pen(Color.FromArgb(203, 213, 225), 1))
                    {
                        g.DrawLine(pAxis, 5, baselineY, w - 10, baselineY);
                    }

                    for (int i = 0; i < maxDays; i++)
                    {
                        DataRow row = _dtLuotDat.Rows[maxDays - 1 - i];
                        string ngay = row["Ngày Đặt"].ToString();
                        if (ngay.Length >= 5) ngay = ngay.Substring(0, 5); // dd/MM

                        int dat = Convert.ToInt32(row["Lượt Đặt"]);
                        int huy = Convert.ToInt32(row["Lượt Hủy"]);

                        int colX = 10 + i * colWidth;
                        int barSubW = Math.Max(8, (colWidth - 14) / 2);

                        int hDat = (int)((float)dat / maxVal * (chartAreaH - 18));
                        int hHuy = (int)((float)huy / maxVal * (chartAreaH - 18));

                        if (dat > 0)
                        {
                            var rectDat = new Rectangle(colX, baselineY - hDat, barSubW, hDat);
                            using (Brush bDat = new SolidBrush(Color.FromArgb(16, 185, 129)))
                            {
                                g.FillRectangle(bDat, rectDat);
                            }
                            g.DrawString(dat.ToString(), fSmall, Brushes.Black, colX + (barSubW / 2) - 4, baselineY - hDat - 14);
                        }

                        if (huy > 0)
                        {
                            var rectHuy = new Rectangle(colX + barSubW + 2, baselineY - hHuy, barSubW, hHuy);
                            using (Brush bHuy = new SolidBrush(Color.FromArgb(239, 68, 68)))
                            {
                                g.FillRectangle(bHuy, rectHuy);
                            }
                            g.DrawString(huy.ToString(), fSmall, Brushes.Red, colX + barSubW + 2 + (barSubW / 2) - 4, baselineY - hHuy - 14);
                        }

                        g.DrawString(ngay, fSmall, bGray, colX, baselineY + 5);
                    }
                }
            }
        }

        private void btnLoc_Click(object sender, EventArgs e)
        {
            if (dtpTuNgay.Value.Date > dtpDenNgay.Value.Date)
            {
                MessageBox.Show("Khoảng ngày lọc không hợp lệ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            NapDuLieuBaoCao();
        }

        private void btnXuatExcel_Click(object sender, EventArgs e)
        {
            try
            {
                DataGridView activeGrid;
                string tabName;
                string tenBaoCaoHienThi;

                if (currentTabIndex == 0)
                {
                    activeGrid = dgvDoanhThu;
                    tabName = "DoanhThu";
                    tenBaoCaoHienThi = "BÁO CÁO CHI TIẾT DOANH THU & HÓA ĐƠN THANH TOÁN";
                }
                else if (currentTabIndex == 1)
                {
                    activeGrid = dgvCongSuat;
                    tabName = "CongSuatPhong";
                    tenBaoCaoHienThi = "BÁO CÁO PHÂN TÍCH CÔNG SUẤT KHAI THÁC PHÒNG";
                }
                else
                {
                    activeGrid = dgvTopKhachHang;
                    tabName = "TopKhachHang";
                    tenBaoCaoHienThi = "BẢNG XẾP HẠNG KHÁCH HÀNG THÂN THIẾT (VIP)";
                }

                if (activeGrid.Rows.Count == 0)
                {
                    MessageBox.Show("Không có dữ liệu trong bảng hiện tại để xuất báo cáo.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                DateTime tu = dtpTuNgay.Value.Date;
                DateTime den = dtpDenNgay.Value.Date;

                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Title = "Xuất báo cáo quản trị An Nhiên Hotel";
                    sfd.Filter = "Excel Workbook (*.xlsx)|*.xlsx|CSV UTF-8 (*.csv)|*.csv";
                    sfd.DefaultExt = "xlsx";
                    sfd.FilterIndex = 1;
                    sfd.FileName = $"BaoCao_{tabName}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";

                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        Cursor.Current = Cursors.WaitCursor;

                        DataTable dtKpi = baoCaoDAL.LayTongQuanDoanhThu(tu, den);
                        DataTable dtHDExcel = baoCaoDAL.LayDanhSachHoaDonXuatExcel(tu, den);
                        DataTable dtTopDV = baoCaoDAL.LayTopDichVuSuDungNhieu(tu, den);
                        DataTable dtCSExcel = baoCaoDAL.LayCongSuatPhongXuatExcel();
                        DataTable dtLuotDat = baoCaoDAL.LayLuotDatPhong(tu, den);
                        DataTable dtVipExcel = baoCaoDAL.LayKhachHangVipXuatExcel();

                        string ext = Path.GetExtension(sfd.FileName)?.ToLowerInvariant() ?? ".xlsx";
                        if (ext == ".csv")
                        {
                            DataTable dtCsv = currentTabIndex == 0 ? dtHDExcel : (currentTabIndex == 1 ? dtCSExcel : dtVipExcel);
                            ExcelExportHelper.XuatBaoCaoCsvDayDu(sfd.FileName, tu, den, tenBaoCaoHienThi, dtKpi, dtCsv);
                        }
                        else
                        {
                            ExcelExportHelper.XuatBaoCaoXlsx(
                                sfd.FileName,
                                tu,
                                den,
                                currentTabIndex,
                                dtKpi,
                                dtHDExcel,
                                dtTopDV,
                                dtCSExcel,
                                dtLuotDat,
                                dtVipExcel);
                        }

                        Cursor.Current = Cursors.Default;

                        DialogResult moFile = MessageBox.Show(
                            $"Xuất báo cáo Excel chuẩn thành công!\n\n" +
                            $"• Đường dẫn: {sfd.FileName}\n" +
                            $"• Bao gồm 3 Sheet chuyên nghiệp: Doanh thu & Hóa đơn (19 cột chi tiết), Công suất & Lượt đặt, Khách hàng VIP.\n" +
                            $"• Đã định dạng sẵn độ rộng cột, tiền tệ VNĐ và bảng tổng kết.\n\n" +
                            $"Bạn có muốn mở file báo cáo ngay bây giờ không?",
                            "Xuất báo cáo thành công",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Information);

                        if (moFile == DialogResult.Yes)
                        {
                            Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Cursor.Current = Cursors.Default;
                MessageBox.Show("Lỗi xuất file: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
