using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Windows.Forms;
using Quản_Lý_Khách_Sạn.DAL;

namespace Quản_Lý_Khách_Sạn
{
    public sealed class InvoiceLineItem
    {
        public string TenHangMuc { get; set; } = "";
        public string DonVi { get; set; } = "";
        public decimal SoLuong { get; set; } = 1m;
        public decimal DonGia { get; set; }
        public decimal ThanhTien { get; set; }
    }

    public sealed class InvoicePrintData
    {
        public string MaHoaDon { get; set; } = "";
        public string LoaiHoaDon { get; set; } = "ThanhToanPhong";
        public string TrangThai { get; set; } = "Đã thanh toán";
        public DateTime NgayLap { get; set; } = DateTime.Now;
        public string TenKhachHang { get; set; } = "Khách lưu trú";
        public string SoDienThoai { get; set; } = "";
        public string SoPhong { get; set; } = "";
        public string MaDatPhong { get; set; } = "";
        public string PhuongThucTT { get; set; } = "Tiền mặt";
        public string ThuNgan { get; set; } = "";

        public decimal TienPhong { get; set; }
        public decimal TienDichVu { get; set; }
        public decimal TienDatCoc { get; set; }
        public decimal TienGiamGia { get; set; }
        public decimal TongThucThu { get; set; }

        public List<InvoiceLineItem> Items { get; set; } = new();
    }

    public static class InvoicePrintHelper
    {
        public static void ShowPreview(IWin32Window owner, InvoicePrintData data)
        {
            if (data == null) return;
            if (string.IsNullOrWhiteSpace(data.ThuNgan))
                data.ThuNgan = string.IsNullOrWhiteSpace(Session.TenDangNhap) ? "Lễ tân ca trực" : Session.TenDangNhap;

            using var doc = CreateDocument(data);
            using var dlg = CreateModernPreviewDialog(doc, data);
            dlg.ShowDialog(owner);
        }

        public static void ShowPreviewByMaHoaDon(IWin32Window owner, string maHoaDon)
        {
            if (string.IsNullOrWhiteSpace(maHoaDon)) return;
            const string sqlHD = @"
                SELECT 
                    hd.MaHoaDon, hd.MaDatPhong, hd.NgayLap, hd.NgayThanhToan,
                    COALESCE(hd.TienPhong, 0) AS TienPhong, 
                    COALESCE(hd.TienDichVu, 0) AS TienDichVu, 
                    COALESCE(hd.TienGiamGia, 0) AS TienGiamGia, 
                    COALESCE(hd.TienDatCoc, 0) AS TienDatCoc, 
                    COALESCE(hd.TongTien, 0) AS TongTien,
                    COALESCE(hd.MaPTTT, 'TM') AS MaPTTT, 
                    COALESCE(hd.TrangThai, 'Đã thanh toán') AS TrangThai,
                    COALESCE(hd.LoaiHoaDon, 'ThanhToanPhong') AS LoaiHoaDon,
                    COALESCE(dp.MaDat, hd.MaDatPhong) AS MaDatHienThi,
                    COALESCE(dp.SoDem, GREATEST(1, CAST((dp.NgayTra - dp.NgayNhan) AS INT))) AS SoDem, 
                    COALESCE(dp.GiaMotDem, 0) AS GiaMotDem,
                    COALESCE(dp.PhuThu, 0) AS PhuThu,
                    COALESCE(dp.ThueVaPhi, 0) AS ThueVaPhi,
                    COALESCE(kh.HoTen, 'Khách vãng lai') AS TenKhach, 
                    COALESCE(kh.SoDienThoai, '') AS SoDienThoai, 
                    COALESCE(p.SoPhong, '---') AS SoPhong, 
                    COALESCE(lp.TenLoai, '') AS TenLoai,
                    COALESCE(pt.TenPhuongThuc, hd.MaPTTT) AS TenPhuongThuc
                FROM HoaDon hd
                LEFT JOIN DatPhong dp ON (CAST(dp.MaDatPhong AS TEXT) = hd.MaDatPhong OR dp.MaDat = hd.MaDatPhong)
                LEFT JOIN KhachHang kh ON dp.MaKH = kh.MaKH
                LEFT JOIN Phong p ON dp.MaPhong = p.MaPhong
                LEFT JOIN LoaiPhong lp ON p.MaLoai = lp.MaLoai
                LEFT JOIN PhuongThucThanhToan pt ON pt.MaPTTT = hd.MaPTTT
                WHERE hd.MaHoaDon = @MaHD
                LIMIT 1";

            DataTable dtHD = DatabaseHelper.ExecuteQuery(sqlHD, new[] { new SqlParameter("@MaHD", maHoaDon) });
            if (dtHD == null || dtHD.Rows.Count == 0)
            {
                MessageBox.Show(owner, "Không tìm thấy thông tin hóa đơn cần in.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var dr = dtHD.Rows[0];
            DateTime ngay = DbSafeConvert.ToDateTimeNullable(dr["NgayThanhToan"])
                ?? DbSafeConvert.ToDateTimeNullable(dr["NgayLap"])
                ?? DateTime.Now;

            decimal tienPhong = Convert.ToDecimal(dr["TienPhong"]);
            int soDem = Convert.ToInt32(dr["SoDem"]);
            if (soDem <= 0) soDem = 1;
            decimal giaMotDem = Convert.ToDecimal(dr["GiaMotDem"]);
            if (giaMotDem <= 0 && tienPhong > 0) giaMotDem = Math.Round(tienPhong / soDem, 0);

            string soPhong = Convert.ToString(dr["SoPhong"]) ?? "";
            string tenLoai = Convert.ToString(dr["TenLoai"]) ?? "";
            string phongFull = string.IsNullOrWhiteSpace(tenLoai) || tenLoai == "---" ? soPhong : $"{soPhong} ({tenLoai})";
            string loaiHD = Convert.ToString(dr["LoaiHoaDon"]) ?? "ThanhToanPhong";

            var items = new List<InvoiceLineItem>();
            if (loaiHD != "DichVuRieng" && tienPhong > 0)
            {
                decimal phuThu = Convert.ToDecimal(dr["PhuThu"]);
                decimal thue = Convert.ToDecimal(dr["ThueVaPhi"]);
                string tenPhongLine = (phuThu > 0 || thue > 0)
                    ? $"Tiền thuê phòng {phongFull} ({soDem} đêm, gồm VAT & phụ thu)"
                    : $"Tiền thuê phòng {phongFull} ({soDem} đêm)";
                items.Add(new InvoiceLineItem
                {
                    TenHangMuc = tenPhongLine,
                    SoLuong = soDem,
                    DonGia = Math.Round(tienPhong / soDem, 0),
                    ThanhTien = tienPhong
                });
            }

            var dtDV = new ChiTietHoaDonDAL().LayChiTietTheoHoaDon(maHoaDon);
            if (dtDV != null)
            {
                foreach (DataRow r in dtDV.Rows)
                {
                    items.Add(new InvoiceLineItem
                    {
                        TenHangMuc = Convert.ToString(r["Tên Dịch Vụ"]) ?? "Dịch vụ",
                        SoLuong = Convert.ToDecimal(r["SL"]),
                        DonGia = Convert.ToDecimal(r["Đơn Giá"]),
                        ThanhTien = Convert.ToDecimal(r["Thành Tiền"])
                    });
                }
            }

            var data = new InvoicePrintData
            {
                MaHoaDon = maHoaDon,
                LoaiHoaDon = loaiHD,
                TrangThai = Convert.ToString(dr["TrangThai"]) ?? "Đã thanh toán",
                NgayLap = ngay,
                TenKhachHang = Convert.ToString(dr["TenKhach"]) ?? "Khách lưu trú",
                SoDienThoai = Convert.ToString(dr["SoDienThoai"]) ?? "",
                SoPhong = phongFull,
                MaDatPhong = Convert.ToString(dr["MaDatHienThi"]) ?? "",
                PhuongThucTT = Convert.ToString(dr["TenPhuongThuc"]) ?? "Tiền mặt",
                TienPhong = tienPhong,
                TienDichVu = Convert.ToDecimal(dr["TienDichVu"]),
                TienDatCoc = Convert.ToDecimal(dr["TienDatCoc"]),
                TienGiamGia = Convert.ToDecimal(dr["TienGiamGia"]),
                TongThucThu = Convert.ToDecimal(dr["TongTien"]),
                Items = items
            };

            ShowPreview(owner, data);
        }

        public static PrintDocument CreateDocument(InvoicePrintData data)
        {
            var doc = new PrintDocument
            {
                DocumentName = $"HoaDon_{data.MaHoaDon}"
            };
            doc.DefaultPageSettings.PaperSize = new PaperSize("AnNhienA4", 827, 1120);
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 40);
            doc.PrintPage += (_, e) => RenderInvoicePage(e.Graphics, e.PageBounds, data);
            return doc;
        }

        public static Form CreateModernPreviewDialog(PrintDocument doc, InvoicePrintData data)
        {
            var frm = new Form
            {
                AutoScaleMode = AutoScaleMode.None,
                Text = $"Xem trước & In hóa đơn — {data.MaHoaDon}",
                ClientSize = new Size(960, 760),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(226, 232, 240),
                Font = UITheme.MainFont,
                MinimizeBox = false
            };

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = Color.White
            };
            pnlTop.Paint += (s, e) =>
            {
                if (pnlTop.Width <= 0) return;
                using (var topBar = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(1, pnlTop.Width), 4),
                    UITheme.PrimaryOrange, UITheme.DarkNavy, LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(topBar, 0, 0, pnlTop.Width, 3);
                }
                using var border = new Pen(UITheme.BorderColor, 1f);
                e.Graphics.DrawLine(border, 0, pnlTop.Height - 1, pnlTop.Width, pnlTop.Height - 1);
            };

            var lblHeader = new Label
            {
                Text = $"XEM TRƯỚC PHIẾU THANH TOÁN  •  #{data.MaHoaDon}",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = UITheme.DarkNavy,
                Location = new Point(22, 11),
                AutoSize = true
            };
            SvgIconHelper.SetLabel(lblHeader, "printer", null, 17, UITheme.PrimaryOrange);

            var lblSub = new Label
            {
                Text = "Khổ chuẩn khách sạn A4 • Sẵn sàng xuất máy in laser hoặc lưu PDF",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = UITheme.TextMuted,
                Location = new Point(22, 36),
                AutoSize = true
            };

            var preview = new PrintPreviewControl
            {
                Dock = DockStyle.Fill,
                Document = doc,
                BackColor = Color.FromArgb(203, 213, 225),
                UseAntiAlias = true,
                AutoZoom = false,
                Zoom = 0.82
            };

            var flowRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 12, 20, 12),
                BackColor = Color.White
            };

            static Button MakeBtn(string text, int w, Color bg, Color fg, bool bordered = false)
            {
                var b = new Button
                {
                    Text = text,
                    UseMnemonic = false,
                    Size = new Size(w, 38),
                    Margin = new Padding(8, 0, 0, 0),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = bg,
                    ForeColor = fg,
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderSize = bordered ? 1 : 0;
                if (bordered) b.FlatAppearance.BorderColor = UITheme.BorderColor;
                return b;
            }

            var btnDong = MakeBtn("Đóng", 88, Color.FromArgb(241, 245, 249), UITheme.DarkNavy, true);
            SvgIconHelper.SetButton(btnDong, "x", null, 14, UITheme.DarkNavy);
            btnDong.Click += (_, __) => frm.Close();

            var btnInNgay = MakeBtn("In hóa đơn", 136, UITheme.PrimaryOrange, Color.White);
            SvgIconHelper.SetButton(btnInNgay, "printer", null, 15, Color.White);
            btnInNgay.Click += (_, __) =>
            {
                using var pdlg = new PrintDialog { Document = doc, UseEXDialog = true };
                if (pdlg.ShowDialog(frm) == DialogResult.OK)
                {
                    doc.Print();
                }
            };

            var btnZoomIn = MakeBtn("+", 40, Color.White, UITheme.DarkNavy, true);
            btnZoomIn.Click += (_, __) => preview.Zoom = Math.Min(2.0, preview.Zoom + 0.15);

            var btnZoomFit = MakeBtn("Vừa trang", 92, Color.White, UITheme.DarkNavy, true);
            btnZoomFit.Click += (_, __) => preview.AutoZoom = true;

            var btnZoom100 = MakeBtn("100%", 64, Color.White, UITheme.DarkNavy, true);
            btnZoom100.Click += (_, __) => { preview.AutoZoom = false; preview.Zoom = 1.0; };

            var btnZoomOut = MakeBtn("−", 40, Color.White, UITheme.DarkNavy, true);
            btnZoomOut.Click += (_, __) => { preview.AutoZoom = false; preview.Zoom = Math.Max(0.4, preview.Zoom - 0.15); };

            flowRight.Controls.Add(btnDong);
            flowRight.Controls.Add(btnInNgay);
            flowRight.Controls.Add(btnZoomIn);
            flowRight.Controls.Add(btnZoom100);
            flowRight.Controls.Add(btnZoomFit);
            flowRight.Controls.Add(btnZoomOut);

            pnlTop.Controls.Add(flowRight);
            pnlTop.Controls.Add(lblHeader);
            pnlTop.Controls.Add(lblSub);

            frm.Controls.Add(preview);
            frm.Controls.Add(pnlTop);
            preview.BringToFront();
            return frm;
        }

        public static void RenderInvoicePage(Graphics g, Rectangle pageBounds, InvoicePrintData d)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            var navy = Color.FromArgb(15, 37, 55);
            var orange = Color.FromArgb(234, 88, 12);
            var slate = Color.FromArgb(100, 116, 139);
            var textDark = Color.FromArgb(15, 23, 42);
            var borderLight = Color.FromArgb(203, 213, 225);
            var surfaceSoft = Color.FromArgb(248, 250, 252);
            var green = Color.FromArgb(22, 163, 74);

            int left = 52;
            int right = pageBounds.Width - 52;
            int contentW = right - left;
            int y = 42;

            using var bNavy = new SolidBrush(navy);
            using var bOrange = new SolidBrush(orange);
            using var bSlate = new SolidBrush(slate);
            using var bDark = new SolidBrush(textDark);
            using var bGreen = new SolidBrush(green);
            using var bSoft = new SolidBrush(surfaceSoft);
            using var pBorder = new Pen(borderLight, 1f);
            using var pNavy = new Pen(navy, 1.5f);

            using var fBrand = new Font("Segoe UI", 17F, FontStyle.Bold);
            using var fDocTitle = new Font("Segoe UI", 15.5F, FontStyle.Bold);
            using var fSection = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            using var fBold = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            using var fRegular = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            using var fSmall = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            using var fSmallBold = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            using var fItalic = new Font("Segoe UI", 8.8F, FontStyle.Italic);
            using var fGrand = new Font("Segoe UI", 14F, FontStyle.Bold);

            using var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };

            // 0. Dải viền thương hiệu đỉnh trang
            g.FillRectangle(bOrange, left, y, 90, 5);
            g.FillRectangle(bNavy, left + 90, y, contentW - 90, 5);
            y += 20;

            // 1. HEADER KHÁCH SẠN (Trái) & TIÊU ĐỀ HÓA ĐƠN (Phải)
            var logoBox = new Rectangle(left, y, 48, 48);
            using (var logoPath = UITheme.GetRoundedRectPath(logoBox, 10))
            {
                g.FillPath(bOrange, logoPath);
            }
            using (var fMono = new Font("Segoe UI", 14F, FontStyle.Bold))
            {
                g.DrawString("AN", fMono, Brushes.White, logoBox, sfCenter);
            }

            g.DrawString("AN NHIÊN HOTEL & RESORT", fBrand, bNavy, left + 60, y - 3);
            g.DrawString("615 Âu Cơ, Phường Tân Phú, TP. Hồ Chí Minh", fSmall, bSlate, left + 62, y + 26);
            g.DrawString("Hotline: 028 3849 5555  •  Website: www.annhienhotel.vn", fSmall, bSlate, left + 62, y + 43);

            string docTitle = string.Equals(d.LoaiHoaDon, "DichVuRieng", StringComparison.OrdinalIgnoreCase)
                ? "BIÊN LAI DỊCH VỤ"
                : "HÓA ĐƠN THANH TOÁN";
            g.DrawString(docTitle, fDocTitle, bNavy, new RectangleF(right - 320, y - 4, 320, 28), sfRight);
            g.DrawString($"Số chứng từ: #{d.MaHoaDon}", fBold, bOrange, new RectangleF(right - 320, y + 25, 320, 20), sfRight);
            g.DrawString($"Ngày lập: {d.NgayLap:dd/MM/yyyy HH:mm}", fSmall, bSlate, new RectangleF(right - 320, y + 44, 320, 18), sfRight);

            y += 76;
            g.DrawLine(pBorder, left, y, right, y);
            y += 18;

            // 2. KHUNG THÔNG TIN KHÁCH HÀNG & LƯU TRÚ (2 cột bo góc)
            var infoRect = new Rectangle(left, y, contentW, 96);
            using (var infoPath = UITheme.GetRoundedRectPath(infoRect, 10))
            {
                g.FillPath(bSoft, infoPath);
                g.DrawPath(pBorder, infoPath);
            }

            int col1Lbl = left + 18, col1Val = left + 132;
            int col2Lbl = left + contentW / 2 + 12, col2Val = left + contentW / 2 + 138;
            int iy = y + 14;

            g.DrawString("Khách hàng:", fSmall, bSlate, col1Lbl, iy);
            g.DrawString(string.IsNullOrWhiteSpace(d.TenKhachHang) ? "Khách lưu trú" : d.TenKhachHang, fBold, bDark, col1Val, iy - 1);

            g.DrawString("Hồ sơ đặt phòng:", fSmall, bSlate, col2Lbl, iy);
            g.DrawString(string.IsNullOrWhiteSpace(d.MaDatPhong) ? "—" : d.MaDatPhong, fBold, bDark, col2Val, iy - 1);

            iy += 26;
            g.DrawString("Phòng lưu trú:", fSmall, bSlate, col1Lbl, iy);
            g.DrawString(string.IsNullOrWhiteSpace(d.SoPhong) ? "—" : d.SoPhong, fBold, bNavy, col1Val, iy - 1);

            g.DrawString("Phương thức TT:", fSmall, bSlate, col2Lbl, iy);
            g.DrawString(string.IsNullOrWhiteSpace(d.PhuongThucTT) ? "Tiền mặt" : d.PhuongThucTT, fBold, bDark, col2Val, iy - 1);

            iy += 26;
            string sdtShow = string.IsNullOrWhiteSpace(d.SoDienThoai) ? $"Thu ngân: {d.ThuNgan}" : $"SĐT: {d.SoDienThoai}  •  Thu ngân: {d.ThuNgan}";
            g.DrawString("Thông tin ca:", fSmall, bSlate, col1Lbl, iy);
            g.DrawString(sdtShow, fSmallBold, bDark, col1Val, iy);

            bool daTT = (d.TrangThai ?? "").IndexOf("Đã", StringComparison.OrdinalIgnoreCase) >= 0;
            var badgeRect = new Rectangle( col2Val, iy - 2, 134, 22);
            using (var bp = UITheme.GetRoundedRectPath(badgeRect, 6))
            using (var bgBadge = new SolidBrush(daTT ? Color.FromArgb(220, 252, 231) : Color.FromArgb(254, 243, 199)))
            using (var fgBadge = new SolidBrush(daTT ? green : Color.FromArgb(180, 83, 9)))
            {
                g.FillPath(bgBadge, bp);
                g.DrawString((d.TrangThai ?? "ĐÃ THANH TOÁN").ToUpperInvariant(), fSmallBold, fgBadge, badgeRect, sfCenter);
            }

            y += 116;

            // 3. BẢNG CHI TIẾT HẠNG MỤC THANH TOÁN
            g.DrawString("CHI TIẾT CÁC KHOẢN MỤC THANH TOÁN", fSection, bNavy, left, y);
            y += 24;

            int wStt = 48;
            int wSl = 76;
            int wDg = 136;
            int wTt = 148;
            int wTen = contentW - wStt - wSl - wDg - wTt;

            int xStt = left;
            int xTen = xStt + wStt;
            int xSl = xTen + wTen;
            int xDg = xSl + wSl;
            int xTt = xDg + wDg;

            int rowH = 32;
            var hdrRect = new Rectangle(left, y, contentW, rowH + 2);
            g.FillRectangle(bNavy, hdrRect);
            g.DrawString("STT", fSmallBold, Brushes.White, new RectangleF(xStt, y, wStt, rowH + 2), sfCenter);
            g.DrawString("Hạng mục dịch vụ / lưu trú", fSmallBold, Brushes.White, new RectangleF(xTen + 10, y, wTen - 12, rowH + 2), sfLeft);
            g.DrawString("SL", fSmallBold, Brushes.White, new RectangleF(xSl, y, wSl, rowH + 2), sfCenter);
            g.DrawString("Đơn giá (đ)", fSmallBold, Brushes.White, new RectangleF(xDg, y, wDg - 10, rowH + 2), sfRight);
            g.DrawString("Thành tiền (đ)", fSmallBold, Brushes.White, new RectangleF(xTt, y, wTt - 12, rowH + 2), sfRight);
            y += rowH + 2;

            var rows = new List<InvoiceLineItem>(d.Items ?? new List<InvoiceLineItem>());
            if (rows.Count == 0 && d.TienPhong > 0)
            {
                rows.Add(new InvoiceLineItem
                {
                    TenHangMuc = "Tiền thuê phòng lưu trú",
                    SoLuong = 1,
                    DonGia = d.TienPhong,
                    ThanhTien = d.TienPhong
                });
            }

            int idx = 1;
            foreach (var item in rows)
            {
                var rRect = new Rectangle(left, y, contentW, rowH);
                if (idx % 2 == 0)
                    g.FillRectangle(bSoft, rRect);

                g.DrawString(idx.ToString("D2"), fRegular, bSlate, new RectangleF(xStt, y, wStt, rowH), sfCenter);
                g.DrawString(item.TenHangMuc, fRegular, bDark, new RectangleF(xTen + 10, y, wTen - 12, rowH), sfLeft);
                g.DrawString(item.SoLuong.ToString("0.##"), fRegular, bDark, new RectangleF(xSl, y, wSl, rowH), sfCenter);
                g.DrawString(item.DonGia.ToString("N0"), fRegular, bDark, new RectangleF(xDg, y, wDg - 10, rowH), sfRight);
                g.DrawString(item.ThanhTien.ToString("N0"), fBold, bDark, new RectangleF(xTt, y, wTt - 12, rowH), sfRight);
                g.DrawLine(pBorder, left, y + rowH, right, y + rowH);

                y += rowH;
                idx++;
            }
            g.DrawRectangle(pBorder, left, hdrRect.Y, contentW, y - hdrRect.Y);
            y += 20;

            // 4. KHỐI TỔNG KẾT TÀI CHÍNH BÊN PHẢI
            int sumW = 356;
            int sumX = right - sumW;

            void DrawSummaryLine(string label, string val, Brush valBrush, bool boldVal = false)
            {
                g.DrawString(label, fRegular, bSlate, new RectangleF(sumX, y, 200, 24), sfLeft);
                g.DrawString(val, boldVal ? fBold : fRegular, valBrush, new RectangleF(sumX + 190, y, sumW - 190, 24), sfRight);
                y += 25;
            }

            DrawSummaryLine("Tổng tiền thuê phòng:", $"{d.TienPhong:N0} đ", bDark, true);
            DrawSummaryLine("Tổng tiền dịch vụ:", $"+{d.TienDichVu:N0} đ", bDark, true);
            if (d.TienDatCoc > 0)
                DrawSummaryLine("Trừ tiền đặt cọc / tạm ứng:", $"-{d.TienDatCoc:N0} đ", bGreen, true);
            if (d.TienGiamGia > 0)
                DrawSummaryLine("Giảm giá ưu đãi (Voucher):", $"-{d.TienGiamGia:N0} đ", bGreen, true);

            y += 6;
            decimal net = d.TienPhong + d.TienDichVu - d.TienGiamGia - d.TienDatCoc;
            bool hoanKhach = net < 0;
            decimal hienThiSo = hoanKhach ? -net : (d.TongThucThu > 0 ? d.TongThucThu : Math.Max(0, net));

            var totalBox = new Rectangle(sumX - 10, y, sumW + 10, 48);
            using (var tp = UITheme.GetRoundedRectPath(totalBox, 8))
            using (var bgTot = new SolidBrush(Color.FromArgb(255, 247, 237)))
            using (var penTot = new Pen(Color.FromArgb(251, 146, 60), 1.4f))
            {
                g.FillPath(bgTot, tp);
                g.DrawPath(penTot, tp);
            }
            g.DrawString(hoanKhach ? "HOÀN TRẢ CỌC DƯ:" : "TỔNG THỰC THU:", fBold, bNavy,
                new RectangleF(totalBox.X + 14, totalBox.Y, 170, totalBox.Height), sfLeft);
            g.DrawString($"{hienThiSo:N0} đ", fGrand, hoanKhach ? bGreen : bOrange,
                new RectangleF(totalBox.X + 165, totalBox.Y, totalBox.Width - 179, totalBox.Height), sfRight);

            y += 74;

            // 5. CHỮ KÝ XÁC NHẬN 2 CỘT
            int sigColW = contentW / 2;
            g.DrawString("KHÁCH HÀNG", fBold, bNavy, new RectangleF(left, y, sigColW, 20), sfCenter);
            g.DrawString("(Ký và ghi rõ họ tên)", fItalic, bSlate, new RectangleF(left, y + 20, sigColW, 18), sfCenter);

            g.DrawString("THU NGÂN / LỄ TÂN", fBold, bNavy, new RectangleF(left + sigColW, y, sigColW, 20), sfCenter);
            g.DrawString("(Ký và ghi rõ họ tên)", fItalic, bSlate, new RectangleF(left + sigColW, y + 20, sigColW, 18), sfCenter);

            if (!string.IsNullOrWhiteSpace(d.TenKhachHang))
                g.DrawString(d.TenKhachHang, fBold, bDark, new RectangleF(left, y + 92, sigColW, 20), sfCenter);
            if (!string.IsNullOrWhiteSpace(d.ThuNgan))
                g.DrawString(d.ThuNgan, fBold, bDark, new RectangleF(left + sigColW, y + 92, sigColW, 20), sfCenter);

            // 6. CHÂN TRANG LỜI CẢM ƠN
            int footerY = Math.Max(y + 132, pageBounds.Height - 72);
            g.DrawLine(pBorder, left, footerY, right, footerY);
            g.DrawString("Cảm ơn Quý khách đã tin tưởng lựa chọn Khách sạn An Nhiên — Hẹn gặp lại Quý khách!",
                fItalic, bSlate, new RectangleF(left, footerY + 10, contentW, 22), sfCenter);
        }
    }
}
