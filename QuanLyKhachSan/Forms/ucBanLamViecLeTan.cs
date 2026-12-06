using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn.Forms
{
    public partial class ucBanLamViecLeTan : UserControl
    {
        private static readonly CultureInfo Vi = new CultureInfo("vi-VN");

        // Sự kiện điều hướng gửi về form cha (frmTrangChu)
        public event EventHandler YeuCauDatPhong;
        public event EventHandler YeuCauNhanPhong;
        public event EventHandler YeuCauTraPhong;
        public event EventHandler YeuCauTraCuuKhach;
        public event EventHandler YeuCauQuanLyPhong;

        private static string GhiChuCaHienTai = "Chưa có ghi chú bàn giao ca trực. Nhấn 'Cập nhật ghi chú' để lưu nhắc việc cho ca sau.";
        private Panel[] _quickCards;

        private static string LayMoTaCaTrucHienTai()
        {
            int gio = DateTime.Now.Hour;
            if (gio >= 6 && gio < 14) return "Ca sáng • 06:00–14:00 • Quầy lễ tân 01";
            if (gio >= 14 && gio < 22) return "Ca chiều • 14:00–22:00 • Quầy lễ tân 01";
            return "Ca đêm • 22:00–06:00 • Quầy lễ tân 01";
        }

        public ucBanLamViecLeTan()
        {
            InitializeComponent();
            InitializeComponentCustom();
            TaiDuLieuHoatDong();
        }

        private void InitializeComponentCustom()
        {
            BackColor = Color.FromArgb(248, 250, 252);
            Dock = DockStyle.Fill;
            AutoScroll = true;
            Padding = new Padding(24, 18, 24, 20);
            Font = UITheme.MainFont;

            // 1. Tiêu đề màn hình
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.Transparent
            };

            lblTitle = new Label
            {
                Text = "Bàn làm việc lễ tân",
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(0, 0),
                AutoSize = true
            };

            lblSubtitle = new Label
            {
                Text = LayMoTaCaTrucHienTai(),
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                ForeColor = UITheme.TextMuted,
                Location = new Point(0, 32),
                AutoSize = true
            };

            lblDatePill = new Label
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = DateTime.Today.ToString("dddd, dd/MM/yyyy", Vi),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                BackColor = Color.White,
                Padding = new Padding(12, 6, 12, 6),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblDatePill, "calendar", null, 15, UITheme.PrimaryOrange);
            lblDatePill.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, lblDatePill.Width - 1, lblDatePill.Height - 1);
                using var path = UITheme.GetRoundedRectPath(r, 6);
                using var pen = new Pen(UITheme.BorderColor, 1F);
                e.Graphics.DrawPath(pen, path);
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(lblDatePill);
            pnlHeader.Resize += (_, __) =>
            {
                lblDatePill.Location = new Point(pnlHeader.Width - lblDatePill.Width, 4);
            };

            // 2. Bốn thẻ thao tác nhanh
            tblQuickActions = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 82,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 10, 0, 14)
            };
            for (int i = 0; i < 4; i++)
            {
                tblQuickActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            }

            var card1 = TaoTheQuickAction("Tạo đặt phòng", "Ctrl+N", "plus", true, () => YeuCauDatPhong?.Invoke(this, EventArgs.Empty));
            var card2 = TaoTheQuickAction("Nhận phòng", "F5", "log-in", false, () => YeuCauNhanPhong?.Invoke(this, EventArgs.Empty));
            var card3 = TaoTheQuickAction("Trả phòng", "F6", "log-out", false, () => YeuCauTraPhong?.Invoke(this, EventArgs.Empty));
            var card4 = TaoTheQuickAction("Tra cứu khách", "Ctrl+F", "search", false, () => YeuCauTraCuuKhach?.Invoke(this, EventArgs.Empty));

            tblQuickActions.Controls.Add(card1, 0, 0);
            tblQuickActions.Controls.Add(card2, 1, 0);
            tblQuickActions.Controls.Add(card3, 2, 0);
            tblQuickActions.Controls.Add(card4, 3, 0);
            _quickCards = new[] { card1, card2, card3, card4 };

            // 3. Bố cục chính 2 cột (trái 66%, phải 34%)
            tblMainColumns = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 10, 0, 10),
                Padding = new Padding(0, 6, 0, 6)
            };
            tblMainColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
            tblMainColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));

            // Cột trái: Hoạt động hôm nay
            cardActivities = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(20, 16, 20, 14),
                Margin = new Padding(0, 0, 10, 0)
            };
            cardActivities.Paint += (s, e) => UITheme.DrawCard(s, e, 10);

            var pnlActHeader = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Color.Transparent };
            lblActivitiesTitle = new Label
            {
                Text = "Hoạt động hôm nay",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(0, 0),
                AutoSize = true
            };
            lblActivitiesUpdated = new Label
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = $"Cập nhật lúc {DateTime.Now:HH:mm}",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Italic),
                ForeColor = UITheme.TextMuted,
                AutoSize = true
            };
            pnlActHeader.Controls.Add(lblActivitiesTitle);
            pnlActHeader.Controls.Add(lblActivitiesUpdated);
            pnlActHeader.Resize += (_, __) =>
            {
                lblActivitiesUpdated.Location = new Point(pnlActHeader.Width - lblActivitiesUpdated.Width, 4);
            };

            // Nhóm nút thao tác dưới khung hoạt động
            flowActivityButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 8, 0, 0)
            };

            btnBottomTaoDat = new Button
            {
                Text = "Tạo đặt phòng",
                Height = 34,
                AutoSize = true,
                BackColor = UITheme.PrimaryOrange,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Padding = new Padding(8, 0, 10, 0),
                Margin = new Padding(0, 0, 10, 0)
            };
            btnBottomTaoDat.FlatAppearance.BorderSize = 0;
            btnBottomTaoDat.Click += (_, __) => YeuCauDatPhong?.Invoke(this, EventArgs.Empty);
            SvgIconHelper.SetButton(btnBottomTaoDat, "plus", null, 15, Color.White);

            btnBottomNhanPhong = new Button
            {
                Text = "Nhận phòng",
                Height = 34,
                AutoSize = true,
                BackColor = Color.White,
                ForeColor = UITheme.DarkNavy,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Padding = new Padding(8, 0, 10, 0),
                Margin = new Padding(0, 0, 10, 0)
            };
            btnBottomNhanPhong.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnBottomNhanPhong.Click += (_, __) => YeuCauNhanPhong?.Invoke(this, EventArgs.Empty);
            SvgIconHelper.SetButton(btnBottomNhanPhong, "log-in", null, 15, UITheme.SuccessGreen);

            btnBottomTraPhong = new Button
            {
                Text = "Trả phòng",
                Height = 34,
                AutoSize = true,
                BackColor = Color.White,
                ForeColor = UITheme.DarkNavy,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Padding = new Padding(8, 0, 10, 0)
            };
            btnBottomTraPhong.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnBottomTraPhong.Click += (_, __) => YeuCauTraPhong?.Invoke(this, EventArgs.Empty);
            SvgIconHelper.SetButton(btnBottomTraPhong, "log-out", null, 15, UITheme.PrimaryBlue);

            flowActivityButtons.Controls.AddRange(new Control[] { btnBottomTaoDat, btnBottomNhanPhong, btnBottomTraPhong });

            // DataGridView Hoạt động
            dgvActivities = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            UITheme.FormatDataGridView(dgvActivities);
            dgvActivities.RowTemplate.Height = 38;
            dgvActivities.CellFormatting += DgvActivities_CellFormatting;
            dgvActivities.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                if (dgvActivities.Columns[e.ColumnIndex].Name == "Trạng thái" && e.Value != null)
                {
                    string tt = e.Value.ToString();
                    string icon = "check-circle";
                    Color col = Color.FromArgb(220, 38, 38);
                    if (tt.Contains("Đã đặt")) { icon = "calendar"; col = Color.FromArgb(217, 119, 6); }
                    else if (tt.Contains("Chờ nhận")) { icon = "clock"; col = Color.FromArgb(37, 99, 235); }
                    else if (tt.Contains("Sắp trả")) { icon = "log-out"; col = Color.FromArgb(124, 58, 237); }
                    SvgIconHelper.PaintGridIconCell(e, icon, col, tt, 14);
                }
            };

            cardActivities.Controls.Add(dgvActivities);
            cardActivities.Controls.Add(flowActivityButtons);
            cardActivities.Controls.Add(pnlActHeader);

            pnlActHeader.SendToBack();
            flowActivityButtons.SendToBack();
            dgvActivities.BringToFront();

            // Cột phải: Cần xử lý (Cảnh báo)
            cardAlerts = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(20, 16, 20, 14),
                Margin = new Padding(10, 0, 0, 0)
            };
            cardAlerts.Paint += (s, e) => UITheme.DrawCard(s, e, 10);

            var pnlAlertHeader = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Color.Transparent };
            lblAlertsTitle = new Label
            {
                Text = "Cần xử lý",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(0, 0),
                AutoSize = true
            };
            lblAlertsBadge = new Label
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = "0 việc",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = UITheme.TextMuted,
                AutoSize = true
            };
            pnlAlertHeader.Controls.Add(lblAlertsTitle);
            pnlAlertHeader.Controls.Add(lblAlertsBadge);
            pnlAlertHeader.Resize += (_, __) =>
            {
                lblAlertsBadge.Location = new Point(pnlAlertHeader.Width - lblAlertsBadge.Width, 4);
            };

            // Các thẻ cảnh báo buồng phòng cập nhật trực tiếp từ CSDL
            pnlAlertOverdue = TaoTheCanXuLy("0 phòng quá giờ trả", "Không có phòng quá hạn trả", "alert-triangle",
                Color.FromArgb(254, 242, 242), Color.FromArgb(254, 202, 202), Color.FromArgb(220, 38, 38),
                () => YeuCauTraPhong?.Invoke(this, EventArgs.Empty));

            pnlAlertCleaning = TaoTheCanXuLy("0 đơn chờ nhận hôm nay", "Chưa có khách hẹn nhận phòng hôm nay", "clock",
                Color.FromArgb(239, 246, 255), Color.FromArgb(191, 219, 254), Color.FromArgb(37, 99, 235),
                () => YeuCauNhanPhong?.Invoke(this, EventArgs.Empty));

            pnlAlertMaintenance = TaoTheCanXuLy("0 phòng bảo trì", "Tất cả phòng đang hoạt động bình thường", "wrench",
                Color.FromArgb(248, 250, 252), Color.FromArgb(226, 232, 240), Color.FromArgb(71, 85, 105),
                () => YeuCauQuanLyPhong?.Invoke(this, EventArgs.Empty));

            cardAlerts.Controls.Add(pnlAlertMaintenance);
            cardAlerts.Controls.Add(pnlAlertCleaning);
            cardAlerts.Controls.Add(pnlAlertOverdue);
            cardAlerts.Controls.Add(pnlAlertHeader);

            tblMainColumns.Controls.Add(cardActivities, 0, 0);
            tblMainColumns.Controls.Add(cardAlerts, 1, 0);

            // 4. Khối dưới cùng: Ghi chú bàn giao ca
            cardShiftNote = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Color.White,
                Padding = new Padding(20, 14, 20, 14),
                Margin = new Padding(0, 14, 0, 10)
            };
            cardShiftNote.Paint += (s, e) => UITheme.DrawCard(s, e, 10);

            var pnlNoteIcon = new Panel
            {
                Size = new Size(44, 44),
                Location = new Point(20, 20),
                BackColor = Color.FromArgb(239, 246, 255)
            };
            pnlNoteIcon.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, 43, 43);
                using var path = UITheme.GetRoundedRectPath(r, 22);
                using var brush = new SolidBrush(Color.FromArgb(239, 246, 255));
                e.Graphics.FillPath(brush, path);
            };
            var lblNoteGlyph = new Label
            {
                Text = "",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent
            };
            SvgIconHelper.SetLabel(lblNoteGlyph, "file-text", "", 20, UITheme.PrimaryBlue);
            pnlNoteIcon.Controls.Add(lblNoteGlyph);

            lblShiftNoteTitle = new Label
            {
                Text = "Ghi chú bàn giao ca",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(76, 18),
                AutoSize = true
            };

            lblShiftNoteText = new Label
            {
                Text = GhiChuCaHienTai,
                Font = new Font("Segoe UI", 9F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(76, 40),
                AutoSize = true
            };

            btnUpdateNote = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = "Cập nhật",
                Size = new Size(120, 36),
                Location = new Point(cardShiftNote.Width - 145, 20),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = UITheme.DarkNavy,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnUpdateNote.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnUpdateNote.Click += BtnUpdateNote_Click;
            SvgIconHelper.SetButton(btnUpdateNote, "edit", null, 15, UITheme.DarkNavy);

            cardShiftNote.Controls.Add(pnlNoteIcon);
            cardShiftNote.Controls.Add(lblShiftNoteTitle);
            cardShiftNote.Controls.Add(lblShiftNoteText);
            cardShiftNote.Controls.Add(btnUpdateNote);
            cardShiftNote.Resize += (_, __) =>
            {
                btnUpdateNote.Location = new Point(cardShiftNote.Width - 145, 20);
            };

            // Gắn toàn bộ vào UserControl theo thứ tự docking chuẩn:
            // pnlHeader (Top) -> tblQuickActions (Top) -> cardShiftNote (Top) -> tblMainColumns (Fill)
            Controls.Add(tblMainColumns);
            Controls.Add(cardShiftNote);
            Controls.Add(tblQuickActions);
            Controls.Add(pnlHeader);

            cardShiftNote.SendToBack();
            tblQuickActions.SendToBack();
            pnlHeader.SendToBack();
            tblMainColumns.BringToFront();
        }

        private Panel TaoTheQuickAction(string tieuDe, string phimTat, string iconText, bool highlighted, Action onClick = null)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = highlighted ? Color.FromArgb(255, 251, 235) : Color.White,
                Cursor = Cursors.Hand,
                Padding = new Padding(14, 12, 14, 12),
                Margin = new Padding(0, 0, 12, 0)
            };
            pnl.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
                using var path = UITheme.GetRoundedRectPath(r, 8);
                using var pen = new Pen(highlighted ? Color.FromArgb(252, 211, 77) : UITheme.BorderColor, 1.2F);
                e.Graphics.DrawPath(pen, path);
            };

            var pnlIconBox = new Panel
            {
                Size = new Size(42, 42),
                Location = new Point(14, 18),
                BackColor = highlighted ? UITheme.PrimaryOrange : Color.FromArgb(239, 246, 255)
            };
            pnlIconBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, 41, 41);
                using var path = UITheme.GetRoundedRectPath(r, 6);
                using var brush = new SolidBrush(highlighted ? UITheme.PrimaryOrange : Color.FromArgb(239, 246, 255));
                e.Graphics.FillPath(brush, path);
            };
            var lblIcon = new Label
            {
                Text = "",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = highlighted ? Color.White : UITheme.PrimaryBlue,
                BackColor = Color.Transparent
            };
            SvgIconHelper.SetLabel(lblIcon, iconText, "", 20, highlighted ? Color.White : UITheme.PrimaryBlue);
            pnlIconBox.Controls.Add(lblIcon);

            var lblT = new Label
            {
                Text = tieuDe,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(66, 18),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = phimTat,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(66, 40),
                AutoSize = true
            };

            pnl.Controls.Add(pnlIconBox);
            pnl.Controls.Add(lblT);
            pnl.Controls.Add(lblSub);

            // Click trên bất cứ control con nào cũng kích hoạt
            pnl.Click += (_, __) => onClick?.Invoke();
            foreach (Control c in new Control[] { pnlIconBox, lblIcon, lblT, lblSub })
            {
                c.Click += (_, __) => onClick?.Invoke();
            }

            return pnl;
        }

        private Panel TaoTheCanXuLy(string tieuDe, string moTa, string icon, Color bg, Color border, Color textCol, Action onClick = null)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = bg,
                Cursor = Cursors.Hand,
                Padding = new Padding(12, 10, 12, 10),
                Margin = new Padding(0, 0, 0, 10)
            };
            pnl.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
                using var path = UITheme.GetRoundedRectPath(r, 8);
                using var pen = new Pen(border, 1.2F);
                e.Graphics.DrawPath(pen, path);
            };

            var lblIcon = new Label
            {
                Text = "",
                Location = new Point(10, 18),
                Size = new Size(30, 30),
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter
            };
            SvgIconHelper.SetLabel(lblIcon, icon, "", 20, textCol);

            var lblT = new Label
            {
                Name = "lblAlertTitle",
                Text = tieuDe,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = textCol,
                Location = new Point(46, 14),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            var lblM = new Label
            {
                Name = "lblAlertDesc",
                Text = moTa,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(46, 36),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            var lblArrow = new Label
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = "›",
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = textCol,
                Size = new Size(24, 30),
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter
            };

            pnl.Controls.Add(lblIcon);
            pnl.Controls.Add(lblT);
            pnl.Controls.Add(lblM);
            pnl.Controls.Add(lblArrow);
            pnl.Resize += (_, __) =>
            {
                lblArrow.Location = new Point(pnl.Width - 32, 18);
            };

            pnl.Click += (_, __) => onClick?.Invoke();
            foreach (Control c in new Control[] { lblIcon, lblT, lblM, lblArrow })
            {
                c.Click += (_, __) => onClick?.Invoke();
            }

            return pnl;
        }

        public void TaiDuLieuHoatDong()
        {
            try
            {
                string sql = @"
                    SELECT 
                        p.SoPhong, 
                        kh.HoTen, 
                        dp.NgayNhan, 
                        dp.NgayTra, 
                        dp.TrangThai,
                        dp.MaDatPhong
                    FROM DatPhong dp
                    JOIN KhachHang kh ON dp.MaKH = kh.MaKH
                    JOIN Phong p ON dp.MaPhong = p.MaPhong
                    WHERE dp.TrangThai IN ('Đang ở', 'Đã đặt', 'Đã nhận', 'Đang sử dụng')
                    ORDER BY 
                        CASE WHEN dp.TrangThai IN ('Đang ở', 'Đang sử dụng') THEN 0 ELSE 1 END,
                        dp.NgayNhan DESC
                    LIMIT 20";

                DataTable dt = DatabaseHelper.ExecuteQuery(sql);

                DataTable dtHienThi = new DataTable();
                dtHienThi.Columns.Add("Phòng", typeof(string));
                dtHienThi.Columns.Add("Khách hàng", typeof(string));
                dtHienThi.Columns.Add("Thời gian", typeof(string));
                dtHienThi.Columns.Add("Trạng thái", typeof(string));

                if (dt.Rows.Count > 0)
                {
                    foreach (DataRow r in dt.Rows)
                    {
                        string phong = "P. " + r["SoPhong"].ToString();
                        string khach = r["HoTen"].ToString();
                        DateTime nn = DbSafeConvert.ToDateTime(r["NgayNhan"]);
                        DateTime nt = DbSafeConvert.ToDateTime(r["NgayTra"]);
                        string thoiGian = $"{nn:dd/MM} - {nt:dd/MM}";

                        string ttRaw = r["TrangThai"].ToString();
                        string tt = "Đang sử dụng";
                        if (ttRaw.Contains("đặt") || ttRaw.Contains("Đã đặt")) tt = "Đã đặt";
                        else if (ttRaw.Contains("nhận") || ttRaw.Contains("Chờ")) tt = "Chờ nhận phòng";
                        else if (nt.Date <= DateTime.Today) tt = "Sắp trả phòng";

                        dtHienThi.Rows.Add(phong, khach, thoiGian, tt);
                    }
                }

                dgvActivities.DataSource = dtHienThi;
                CapNhatCacTheCanXuLy();

                if (dgvActivities.Columns["Phòng"] != null)
                {
                    dgvActivities.Columns["Phòng"].FillWeight = 85;
                    dgvActivities.Columns["Phòng"].DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                    dgvActivities.Columns["Phòng"].DefaultCellStyle.ForeColor = UITheme.DarkNavy;
                }
                if (dgvActivities.Columns["Khách hàng"] != null)
                {
                    dgvActivities.Columns["Khách hàng"].FillWeight = 160;
                    dgvActivities.Columns["Khách hàng"].DefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
                }
                if (dgvActivities.Columns["Thời gian"] != null)
                {
                    dgvActivities.Columns["Thời gian"].FillWeight = 110;
                    dgvActivities.Columns["Thời gian"].DefaultCellStyle.ForeColor = UITheme.TextMuted;
                }
                if (dgvActivities.Columns["Trạng thái"] != null)
                {
                    dgvActivities.Columns["Trạng thái"].FillWeight = 120;
                    dgvActivities.Columns["Trạng thái"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }

                lblActivitiesUpdated.Text = $"Cập nhật lúc {DateTime.Now:HH:mm}";
            }
            catch
            {
                // Bỏ qua nếu mất kết nối tạm thời
            }
        }

        private static void CapNhatNoiDungThe(Panel card, string tieuDe, string moTa)
        {
            if (card == null) return;
            if (card.Controls["lblAlertTitle"] is Label lblT) lblT.Text = tieuDe;
            if (card.Controls["lblAlertDesc"] is Label lblM) lblM.Text = moTa;
        }

        private void CapNhatCacTheCanXuLy()
        {
            const string sqlAlerts = @"
                WITH vn AS (
                    SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh')::date AS hom_nay
                )
                SELECT
                    (SELECT COUNT(*) FROM DatPhong, vn WHERE TrangThai = 'Đang ở' AND NgayTra <= vn.hom_nay) AS SoDenHanTra,
                    COALESCE((SELECT STRING_AGG(p.SoPhong, ', ' ORDER BY p.SoPhong)
                              FROM DatPhong dp JOIN Phong p ON dp.MaPhong = p.MaPhong, vn
                              WHERE dp.TrangThai = 'Đang ở' AND dp.NgayTra <= vn.hom_nay), '') AS DsDenHanTra,
                    (SELECT COUNT(*) FROM DatPhong, vn WHERE TrangThai = 'Đã đặt' AND NgayNhan <= vn.hom_nay AND NgayTra > vn.hom_nay) AS SoChoNhan,
                    COALESCE((SELECT STRING_AGG(p.SoPhong, ', ' ORDER BY p.SoPhong)
                              FROM DatPhong dp JOIN Phong p ON dp.MaPhong = p.MaPhong, vn
                              WHERE dp.TrangThai = 'Đã đặt' AND dp.NgayNhan <= vn.hom_nay AND dp.NgayTra > vn.hom_nay), '') AS DsChoNhan,
                    (SELECT COUNT(*) FROM Phong WHERE TinhTrang = 'Bảo trì') AS SoBaoTri,
                    COALESCE((SELECT STRING_AGG(SoPhong, ', ' ORDER BY SoPhong)
                              FROM Phong WHERE TinhTrang = 'Bảo trì'), '') AS DsBaoTri;";

            DataTable dtAlerts = DatabaseHelper.ExecuteQuery(sqlAlerts);
            if (dtAlerts.Rows.Count == 0) return;

            DataRow row = dtAlerts.Rows[0];
            int soTra = Convert.ToInt32(row["SoDenHanTra"]);
            string dsTra = Convert.ToString(row["DsDenHanTra"]) ?? "";
            int soNhan = Convert.ToInt32(row["SoChoNhan"]);
            string dsNhan = Convert.ToString(row["DsChoNhan"]) ?? "";
            int soBaoTri = Convert.ToInt32(row["SoBaoTri"]);
            string dsBaoTri = Convert.ToString(row["DsBaoTri"]) ?? "";

            CapNhatNoiDungThe(
                pnlAlertOverdue,
                $"{soTra} phòng đến hạn / quá giờ trả",
                soTra > 0 ? dsTra : "Không có phòng đến hạn trả hôm nay");

            CapNhatNoiDungThe(
                pnlAlertCleaning,
                $"{soNhan} đơn chờ nhận phòng",
                soNhan > 0 ? dsNhan : "Chưa có khách hẹn nhận phòng hôm nay");

            CapNhatNoiDungThe(
                pnlAlertMaintenance,
                $"{soBaoTri} phòng bảo trì",
                soBaoTri > 0 ? dsBaoTri : "Tất cả phòng đang hoạt động bình thường");

            int tongViec = soTra + soNhan + soBaoTri;
            lblAlertsBadge.Text = $"{tongViec} việc";
            if (lblAlertsBadge.Parent != null)
            {
                lblAlertsBadge.Location = new Point(lblAlertsBadge.Parent.Width - lblAlertsBadge.Width, 4);
            }
        }

        private void DgvActivities_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var col = dgvActivities.Columns[e.ColumnIndex];

            if (col.Name == "Trạng thái" && e.Value != null)
            {
                string tt = e.Value.ToString();
                e.CellStyle.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);

                if (tt.Contains("sử dụng") || tt.Contains("Đang ở"))
                {
                    e.Value = "Đang sử dụng";
                    e.CellStyle.ForeColor = Color.FromArgb(220, 38, 38);
                    e.CellStyle.BackColor = Color.FromArgb(254, 226, 226);
                }
                else if (tt.Contains("Đã đặt"))
                {
                    e.Value = "Đã đặt";
                    e.CellStyle.ForeColor = Color.FromArgb(217, 119, 6);
                    e.CellStyle.BackColor = Color.FromArgb(254, 243, 199);
                }
                else if (tt.Contains("Chờ nhận"))
                {
                    e.Value = "Chờ nhận phòng";
                    e.CellStyle.ForeColor = Color.FromArgb(37, 99, 235);
                    e.CellStyle.BackColor = Color.FromArgb(219, 234, 254);
                }
                else if (tt.Contains("Sắp trả"))
                {
                    e.Value = "Sắp trả phòng";
                    e.CellStyle.ForeColor = Color.FromArgb(124, 58, 237);
                    e.CellStyle.BackColor = Color.FromArgb(237, 233, 254);
                }
                e.FormattingApplied = true;
            }
        }

        private void BtnUpdateNote_Click(object sender, EventArgs e)
        {
            using var formPrompt = new Form
            {
                Text = "Cập nhật ghi chú bàn giao ca",
                Size = new Size(500, 240),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                Font = UITheme.MainFont,
                BackColor = Color.White
            };

            var lblPrompt = new Label { Text = "Nội dung ghi chú ca trực lễ tân:", Location = new Point(20, 16), AutoSize = true, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) };
            var txtPrompt = new TextBox { Location = new Point(20, 42), Size = new Size(445, 80), Multiline = true, Text = GhiChuCaHienTai, Font = new Font("Segoe UI", 9.5F) };

            var btnLuuPrompt = new Button { Text = "Lưu ghi chú", Size = new Size(135, 36), Location = new Point(330, 140), BackColor = UITheme.PrimaryOrange, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Cursor = Cursors.Hand };
            btnLuuPrompt.FlatAppearance.BorderSize = 0;
            SvgIconHelper.SetButton(btnLuuPrompt, "save", null, 15, Color.White);
            btnLuuPrompt.Click += (_, __) =>
            {
                GhiChuCaHienTai = txtPrompt.Text.Trim();
                lblShiftNoteText.Text = GhiChuCaHienTai;
                formPrompt.DialogResult = DialogResult.OK;
            };

            var btnHuyPrompt = new Button { Text = "Hủy", Size = new Size(80, 36), Location = new Point(245, 140), BackColor = Color.White, ForeColor = UITheme.TextMuted, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            btnHuyPrompt.FlatAppearance.BorderColor = UITheme.BorderColor;
            btnHuyPrompt.Click += (_, __) => formPrompt.Close();

            formPrompt.Controls.AddRange(new Control[] { lblPrompt, txtPrompt, btnLuuPrompt, btnHuyPrompt });
            formPrompt.ShowDialog(this);
        }

        /// <summary>
        /// Hiệu ứng xuất hiện lần lượt 4 thẻ tác vụ nhanh khi mở trang chủ.
        /// Chỉ dịch chuyển vị trí control con bên trong từng thẻ để tránh tính lại layout.
        /// </summary>
        public void CapNhatKhungHinhIntro(int step, int totalSteps)
        {
            if (IsDisposed) return;

            double tHeader = Math.Clamp((double)step / (totalSteps * 0.65), 0.0, 1.0);
            double easeHeader = 1.0 - Math.Pow(1.0 - tHeader, 3);
            int headerX = (int)Math.Round(28 * (1.0 - easeHeader));
            if (lblTitle != null) lblTitle.Location = new Point(headerX, 0);
            if (lblSubtitle != null) lblSubtitle.Location = new Point(headerX, 32);

            if (_quickCards == null) return;
            for (int i = 0; i < _quickCards.Length; i++)
            {
                var card = _quickCards[i];
                if (card == null || card.Controls.Count < 3) continue;

                double startStep = i * 2.0;
                double duration = Math.Max(1.0, totalSteps - 6.0);
                double tCard = Math.Clamp((step - startStep) / duration, 0.0, 1.0);
                double easeCard = 1.0 - Math.Pow(1.0 - tCard, 3);
                int dy = (int)Math.Round(18 * (1.0 - easeCard));

                card.Controls[0].Location = new Point(14, 18 + dy);
                card.Controls[1].Location = new Point(66, 18 + dy);
                card.Controls[2].Location = new Point(66, 40 + dy);
            }
        }
    }
}
