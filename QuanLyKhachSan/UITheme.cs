using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Quản_Lý_Khách_Sạn
{
    public static class UITheme
    {
        // Bảng màu dùng chung trong hệ thống
        public static readonly Color PrimaryOrange = ColorTranslator.FromHtml("#EA580C");
        public static readonly Color DarkNavy = ColorTranslator.FromHtml("#0F2537");
        public static readonly Color PrimaryBlue = ColorTranslator.FromHtml("#2563EB");
        public static readonly Color SuccessGreen = ColorTranslator.FromHtml("#16A34A");
        public static readonly Color DangerRed = ColorTranslator.FromHtml("#EF4444");

        public static readonly Color BackgroundGray = ColorTranslator.FromHtml("#F1F5F9");
        public static readonly Color BackgroundLight = ColorTranslator.FromHtml("#F8FAFC");
        public static readonly Color BorderColor = ColorTranslator.FromHtml("#E2E8F0");
        public static readonly Color TextMain = ColorTranslator.FromHtml("#1E293B");
        public static readonly Color TextMuted = ColorTranslator.FromHtml("#64748B");

        public static readonly Font MainFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        public static readonly Font BoldFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);

        // Áp dụng giao diện chuẩn cho Form và các control con
        public static void ApplyTheme(Form form)
        {
            if (form == null) return;
            if (form.BackColor == SystemColors.Control)
                form.BackColor = BackgroundGray;
            SetDoubleBuffered(form);
            DisableMnemonics(form);
            ApplyThemeToControls(form.Controls);

            // Vẽ viền màu nhận diện trên phần đầu của các hộp thoại
            if (form.FormBorderStyle == FormBorderStyle.FixedDialog || !form.MaximizeBox)
            {
                foreach (Control ctrl in form.Controls)
                {
                    if (ctrl is Panel pnl && pnl.Dock == DockStyle.Top && pnl.Height >= 55 && pnl.Height <= 95)
                    {
                        pnl.Paint -= DrawModalHeaderAccent;
                        pnl.Paint += DrawModalHeaderAccent;
                    }
                }
            }
        }

        private static void DrawModalHeaderAccent(object sender, PaintEventArgs e)
        {
            if (sender is not Control pnl || pnl.Width <= 0) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Dải màu trên cùng của hộp thoại
            using (var brush = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, pnl.Width), 4),
                PrimaryOrange,
                DarkNavy,
                LinearGradientMode.Horizontal))
            {
                e.Graphics.FillRectangle(brush, 0, 0, pnl.Width, 3);
            }

            // Vạch nhấn dọc bên trái tiêu đề
            using (var path = GetRoundedRectPath(new Rectangle(12, 16, 4, Math.Max(16, pnl.Height - 32)), 2))
            using (var accentBrush = new SolidBrush(PrimaryOrange))
            {
                e.Graphics.FillPath(accentBrush, path);
            }
        }

        /// <summary>
        /// Bật DoubleBuffered cho control và các control con để giảm nhấp nháy khi vẽ lại giao diện.
        /// </summary>
        public static void SetDoubleBuffered(Control control)
        {
            if (control == null) return;
            try
            {
                var prop = typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                prop?.SetValue(control, true, null);
            }
            catch { }

            foreach (Control child in control.Controls)
            {
                SetDoubleBuffered(child);
            }
        }

        private static void ApplyThemeToControls(Control.ControlCollection controls)
        {
            foreach (Control ctrl in controls)
            {
                if (ctrl is DataGridView dgv)
                {
                    FormatDataGridView(dgv);
                }
                else if (ctrl is Button btn)
                {
                    btn.UseMnemonic = false;
                    btn.Cursor = Cursors.Hand;
                    if (btn.FlatStyle == FlatStyle.Flat && btn.BackColor != Color.Transparent)
                    {
                        if (btn.BackColor == PrimaryOrange || btn.BackColor == PrimaryBlue || btn.BackColor == DarkNavy || btn.BackColor == SuccessGreen || btn.BackColor == DangerRed)
                        {
                            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(btn.BackColor, 0.12f);
                            btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(btn.BackColor, 0.08f);
                        }
                        else if (btn.BackColor == Color.White)
                        {
                            btn.FlatAppearance.MouseOverBackColor = BackgroundLight;
                            btn.FlatAppearance.MouseDownBackColor = ColorTranslator.FromHtml("#E2E8F0");
                        }
                    }
                }
                else if (ctrl is Label lbl)
                {
                    // Ký tự '&' trong nhãn (VD: "Tài khoản & Phân quyền") phải hiển thị nguyên văn.
                    lbl.UseMnemonic = false;
                }
                else if (ctrl is TextBox or ComboBox or DateTimePicker or NumericUpDown)
                {
                    // Đổi màu nền khung nhập liệu khi đang focus
                    if (ctrl.Parent is Panel parentBox && parentBox.Height <= 90)
                    {
                        ctrl.Enter -= InputChild_FocusChanged;
                        ctrl.Enter += InputChild_FocusChanged;
                        ctrl.Leave -= InputChild_FocusChanged;
                        ctrl.Leave += InputChild_FocusChanged;
                    }
                }

                if (ctrl.HasChildren)
                {
                    ApplyThemeToControls(ctrl.Controls);
                }
            }
        }

        private static void InputChild_FocusChanged(object sender, EventArgs e)
        {
            if (sender is Control c && c.Parent is Panel parentBox)
            {
                bool focused = c.Focused || parentBox.ContainsFocus;
                parentBox.BackColor = focused ? ColorTranslator.FromHtml("#FFFBF7") : Color.White;
                parentBox.Invalidate();
            }
        }

        /// <summary>
        /// Tắt "phím tắt" (mnemonic) cho mọi Label/Button/CheckBox trong cây control,
        /// để ký tự '&' hiển thị đúng thay vì bị WinForms nuốt mất.
        /// </summary>
        public static void DisableMnemonics(Control root)
        {
            if (root == null) return;
            if (root is Label rootLabel) rootLabel.UseMnemonic = false;
            else if (root is ButtonBase rootButton) rootButton.UseMnemonic = false;

            foreach (Control child in root.Controls)
            {
                DisableMnemonics(child);
            }
        }

        // Định dạng bảng DataGridView
        public static void StyleModernGrid(DataGridView dgv) => FormatDataGridView(dgv);

        /// <summary>
        /// Cho tiêu đề mỗi cột canh lề GIỐNG nội dung cột (Giá canh phải, Số liệu canh giữa...).
        /// FormatDataGridView mặc định canh trái mọi tiêu đề nên tiêu đề bị lệch so với số liệu bên dưới.
        /// Gọi SAU khi đã đặt DefaultCellStyle.Alignment cho các cột.
        /// </summary>
        public static void DongBoCanLeTieuDe(DataGridView dgv)
        {
            if (dgv == null) return;
            foreach (DataGridViewColumn col in dgv.Columns)
            {
                var canLe = col.DefaultCellStyle.Alignment;
                if (canLe == DataGridViewContentAlignment.NotSet) continue;

                col.HeaderCell.Style.Alignment = canLe;

                // Cột cho phép sắp xếp luôn bị chừa ~22-25px bên phải tiêu đề cho mũi tên sắp xếp,
                // làm tiêu đề canh GIỮA / canh PHẢI bị đẩy lệch trái so với số liệu bên dưới.
                // Với cột số (không canh trái) tắt sắp xếp để tiêu đề thẳng hàng với dữ liệu.
                bool canhTrai = canLe == DataGridViewContentAlignment.MiddleLeft
                             || canLe == DataGridViewContentAlignment.TopLeft
                             || canLe == DataGridViewContentAlignment.BottomLeft;
                if (!canhTrai)
                    col.SortMode = DataGridViewColumnSortMode.NotSortable;
            }
        }

        public static void FormatDataGridView(DataGridView dgv)
        {
            if (dgv == null) return;

            dgv.EnableHeadersVisualStyles = false;
            dgv.BackgroundColor = Color.White;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = ColorTranslator.FromHtml("#E2E8F0");

            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.ReadOnly = true;
            dgv.MultiSelect = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            // Header đồng bộ màu DarkNavy, không bị đổi sang màu xanh dương khi chọn dòng
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = DarkNavy;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = DarkNavy;
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 12, 0);
            dgv.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            dgv.ColumnHeadersHeight = 44;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            // Dòng dữ liệu thoáng, rõ chữ
            dgv.RowTemplate.Height = 42;
            dgv.DefaultCellStyle.BackColor = Color.White;
            dgv.DefaultCellStyle.ForeColor = TextMain;
            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            dgv.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#FFF7ED");
            dgv.DefaultCellStyle.SelectionForeColor = ColorTranslator.FromHtml("#9A3412");
            dgv.DefaultCellStyle.Padding = new Padding(12, 0, 12, 0);

            dgv.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#F8FAFC");
            dgv.AlternatingRowsDefaultCellStyle.ForeColor = TextMain;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#FFF7ED");
            dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = ColorTranslator.FromHtml("#9A3412");

            // Bỏ qua hộp thoại báo lỗi mặc định của DataGridView
            dgv.DataError -= Dgv_DataError;
            dgv.DataError += Dgv_DataError;
        }

        private static void Dgv_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
        }

        // Vẽ viền bo góc cho thẻ và ô nhập liệu
        public static void DrawCard(object sender, PaintEventArgs e, int radius = 10)
        {
            if (sender is Control ctrl && ctrl.Width > 2 && ctrl.Height > 2)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, ctrl.Width - 1, ctrl.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(rect, radius))
                using (Pen pen = new Pen(BorderColor, 1.25f))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }

        public static void DrawInputBox(object sender, PaintEventArgs e, int radius = 6)
        {
            if (sender is Control ctrl && ctrl.Width > 2 && ctrl.Height > 2)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool focused = ctrl.ContainsFocus;
                Rectangle rect = new Rectangle(0, 0, ctrl.Width - 1, ctrl.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(rect, radius))
                using (Pen pen = new Pen(
                    focused ? PrimaryOrange : ColorTranslator.FromHtml("#CBD5E1"),
                    focused ? 1.6f : 1.15f))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }

        public static GraphicsPath GetRoundedRectPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return path;
            }
            float d = Math.Min(radius * 2F, Math.Min(rect.Width, rect.Height));
            if (d <= 0F)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
