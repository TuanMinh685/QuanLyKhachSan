using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Quản_Lý_Khách_Sạn.BLL
{
    public static class ExcelExportHelper
    {
        private static readonly CultureInfo Vi = new CultureInfo("vi-VN");

        // Mã style trong xl/styles.xml:
        // 0: Mặc định
        // 1: Tiêu đề khách sạn (Nền xanh đậm #0F172A, chữ trắng 13pt in đậm, căn giữa)
        // 2: Tiêu đề báo cáo (Nền xanh lam #1E3A8A, chữ vàng sáng 12pt in đậm, căn giữa)
        // 3: Dòng thông tin kỳ báo cáo (Nền xám nhạt #F1F5F9, chữ nghiêng 10pt, căn giữa)
        // 4: Tiêu đề mục lớn (Chữ xanh đậm 11pt in đậm, căn trái)
        // 5: Header bảng dữ liệu (Nền #1E293B, chữ trắng 10pt in đậm, căn giữa, có viền)
        // 6: Ô chữ căn trái có viền
        // 7: Ô chữ căn giữa có viền
        // 8: Ô số nguyên căn giữa có viền (#,##0)
        // 9: Ô tiền tệ căn phải có viền (#,##0 "đ")
        // 10: Ô tiền tệ nổi bật in đậm xanh lá (#,##0 "đ")
        // 11: Dòng Tổng cộng - nhãn căn giữa (Nền vàng nhạt #FEF3C7, chữ đậm, viền kép)
        // 12: Dòng Tổng cộng - số tiền căn phải (Nền vàng nhạt #FEF3C7, chữ đậm, #.##0 "đ")
        // 13: Dòng Tổng cộng - số nguyên căn giữa (Nền vàng nhạt #FEF3C7, chữ đậm, #,##0)
        // 14: Chữ ký - Tiêu đề đậm căn giữa
        // 15: Chữ ký - Ghi chú nghiêng căn giữa
        // 16: Thẻ KPI - Nhãn (Nền #EFF6FF, chữ đậm 9.5pt, căn giữa, có viền)
        // 17: Thẻ KPI - Giá trị tiền (Nền trắng, chữ đậm cam/xanh 11pt, căn giữa, có viền)

        public static void XuatBaoCaoXlsx(
            string filePath,
            DateTime tuNgay,
            DateTime denNgay,
            int activeTabIndex,
            DataTable dtKpi,
            DataTable dtHoaDonChiTiet,
            DataTable dtTopDichVu,
            DataTable dtCongSuat,
            DataTable dtLuotDat,
            DataTable dtKhachHangVip)
        {
            if (File.Exists(filePath)) File.Delete(filePath);

            string nguoiLap = string.IsNullOrWhiteSpace(Session.TenDangNhap)
                ? "Quản trị viên (Admin)"
                : $"{Session.TenDangNhap} ({(Session.LaAdmin ? "Quản trị viên" : "Lễ tân")})";

            using var zip = ZipFile.Open(filePath, ZipArchiveMode.Create);
            AddEntry(zip, "[Content_Types].xml", GetContentTypesXml());
            AddEntry(zip, "_rels/.rels", GetRootRelsXml());
            AddEntry(zip, "xl/workbook.xml", GetWorkbookXml(Math.Clamp(activeTabIndex, 0, 2)));
            AddEntry(zip, "xl/_rels/workbook.xml.rels", GetWorkbookRelsXml());
            AddEntry(zip, "xl/styles.xml", GetStylesXml());
            AddEntry(zip, "xl/worksheets/sheet1.xml", BuildSheetDoanhThuXml(tuNgay, denNgay, nguoiLap, dtKpi, dtHoaDonChiTiet, dtTopDichVu));
            AddEntry(zip, "xl/worksheets/sheet2.xml", BuildSheetCongSuatXml(tuNgay, denNgay, nguoiLap, dtCongSuat, dtLuotDat));
            AddEntry(zip, "xl/worksheets/sheet3.xml", BuildSheetKhachHangVipXml(tuNgay, denNgay, nguoiLap, dtKhachHangVip));
        }

        public static void XuatBaoCaoCsvDayDu(
            string filePath,
            DateTime tuNgay,
            DateTime denNgay,
            string tenBaoCao,
            DataTable dtKpi,
            DataTable dtChinh)
        {
            var sb = new StringBuilder();
            string nguoiLap = string.IsNullOrWhiteSpace(Session.TenDangNhap) ? "Admin" : Session.TenDangNhap;

            sb.AppendLine("\"KHÁCH SẠN AN NHIÊN - HỆ THỐNG QUẢN LÝ KHÁCH SẠN\"");
            sb.AppendLine($"\"BÁO CÁO: {tenBaoCao.ToUpperInvariant()}\"");
            sb.AppendLine($"\"Kỳ báo cáo: Từ ngày {tuNgay:dd/MM/yyyy} đến ngày {denNgay:dd/MM/yyyy}\",\"Người xuất: {nguoiLap}\",\"Thời gian xuất: {DateTime.Now:dd/MM/yyyy HH:mm}\"");
            sb.AppendLine();

            if (dtKpi != null && dtKpi.Rows.Count > 0)
            {
                DataRow r = dtKpi.Rows[0];
                decimal tong = Convert.ToDecimal(r["TongDoanhThu"]);
                decimal phong = Convert.ToDecimal(r["DoanhThuPhong"]);
                decimal dv = Convert.ToDecimal(r["DoanhThuDichVu"]);
                int soHD = Convert.ToInt32(r["SoLuongHoaDon"]);
                sb.AppendLine("\"TỔNG HỢP CHỈ SỐ KPI TRONG KỲ\"");
                sb.AppendLine($"\"Tổng doanh thu thực thu:\",\"{tong.ToString("N0", Vi)} đ\",\"Doanh thu phòng:\",\"{phong.ToString("N0", Vi)} đ\",\"Doanh thu dịch vụ:\",\"{dv.ToString("N0", Vi)} đ\",\"Số hóa đơn đã thu:\",\"{soHD}\"");
                sb.AppendLine();
            }

            if (dtChinh != null)
            {
                var headers = new List<string> { "\"STT\"" };
                foreach (DataColumn col in dtChinh.Columns)
                    headers.Add($"\"{col.ColumnName.Replace("\"", "\"\"")}\"");
                sb.AppendLine(string.Join(",", headers));

                int stt = 1;
                foreach (DataRow row in dtChinh.Rows)
                {
                    var cells = new List<string> { stt.ToString() };
                    foreach (DataColumn col in dtChinh.Columns)
                    {
                        object val = row[col];
                        if (val == null || val == DBNull.Value)
                            cells.Add("\"\"");
                        else if (val is decimal d)
                            cells.Add($"\"{d.ToString("N0", Vi)}\"");
                        else if (val is DateOnly dOnly)
                            cells.Add($"\"{dOnly:dd/MM/yyyy}\"");
                        else if (val is DateTime dtVal)
                            cells.Add($"\"{dtVal:dd/MM/yyyy HH:mm}\"");
                        else
                        {
                            string sVal = val.ToString() ?? "";
                            if (sVal == "---") sVal = "";
                            else if (sVal.Length > 0 && (sVal[0] == '=' || sVal[0] == '+' || sVal[0] == '-' || sVal[0] == '@'))
                                sVal = "'" + sVal;
                            cells.Add($"\"{sVal.Replace("\"", "\"\"")}\"");
                        }
                    }
                    sb.AppendLine(string.Join(",", cells));
                    stt++;
                }
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        // SHEET 1: BÁO CÁO DOANH THU & CHI TIẾT HÓA ĐƠN
        private static string BuildSheetDoanhThuXml(
            DateTime tuNgay,
            DateTime denNgay,
            string nguoiLap,
            DataTable dtKpi,
            DataTable dtHoaDon,
            DataTable dtTopDV)
        {
            const int totalCols = 19; // STT + 18 cột hóa đơn chi tiết
            var rows = new List<string>();
            var merges = new List<string>();
            int rIdx = 1;

            // 1. Phần đầu trang
            AppendBanner(rows, merges, ref rIdx, totalCols,
                "KHÁCH SẠN AN NHIÊN — AN NHIEN HOTEL & RESORT",
                "BÁO CÁO QUẢN TRỊ DOANH THU & BẢNG KÊ QUYẾT TOÁN HÓA ĐƠN",
                $"Kỳ báo cáo: Từ ngày {tuNgay:dd/MM/yyyy} đến ngày {denNgay:dd/MM/yyyy}   |   Người lập: {nguoiLap}   |   Thời điểm xuất: {DateTime.Now:dd/MM/yyyy HH:mm}");

            rIdx++; // Dòng trống

            // 2. Khối tổng hợp KPI
            decimal kpiTong = 0, kpiPhong = 0, kpiDV = 0;
            int kpiSoHD = 0;
            if (dtKpi != null && dtKpi.Rows.Count > 0)
            {
                DataRow kr = dtKpi.Rows[0];
                kpiTong = Convert.ToDecimal(kr["TongDoanhThu"]);
                kpiPhong = Convert.ToDecimal(kr["DoanhThuPhong"]);
                kpiDV = Convert.ToDecimal(kr["DoanhThuDichVu"]);
                kpiSoHD = Convert.ToInt32(kr["SoLuongHoaDon"]);
            }

            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, "I. TỔNG HỢP CHỈ SỐ KINH DOANH TRONG KỲ", 4, 24));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            // Dòng nhãn KPI (4 khối gộp ô)
            var kpiLabelCells = new StringBuilder();
            AppendMergedTextCells(kpiLabelCells, rIdx, 1, 4, "TỔNG DOANH THU THỰC THU", 16);
            merges.Add(MergeRef(rIdx, 1, rIdx, 4));
            AppendMergedTextCells(kpiLabelCells, rIdx, 5, 8, "DOANH THU TIỀN PHÒNG", 16);
            merges.Add(MergeRef(rIdx, 5, rIdx, 8));
            AppendMergedTextCells(kpiLabelCells, rIdx, 9, 12, "DOANH THU DỊCH VỤ", 16);
            merges.Add(MergeRef(rIdx, 9, rIdx, 12));
            AppendMergedTextCells(kpiLabelCells, rIdx, 13, 16, "SỐ HÓA ĐƠN ĐÃ THANH TOÁN", 16);
            merges.Add(MergeRef(rIdx, 13, rIdx, 16));
            rows.Add($@"<row r=""{rIdx}"" ht=""22"" customHeight=""1"">{kpiLabelCells}</row>");
            rIdx++;

            var kpiValCells = new StringBuilder();
            AppendMergedTextCells(kpiValCells, rIdx, 1, 4, $"{kpiTong.ToString("N0", Vi)} đ", 17);
            merges.Add(MergeRef(rIdx, 1, rIdx, 4));
            AppendMergedTextCells(kpiValCells, rIdx, 5, 8, $"{kpiPhong.ToString("N0", Vi)} đ", 17);
            merges.Add(MergeRef(rIdx, 5, rIdx, 8));
            AppendMergedTextCells(kpiValCells, rIdx, 9, 12, $"{kpiDV.ToString("N0", Vi)} đ", 17);
            merges.Add(MergeRef(rIdx, 9, rIdx, 12));
            AppendMergedTextCells(kpiValCells, rIdx, 13, 16, $"{kpiSoHD:N0} hóa đơn", 17);
            merges.Add(MergeRef(rIdx, 13, rIdx, 16));
            rows.Add($@"<row r=""{rIdx}"" ht=""26"" customHeight=""1"">{kpiValCells}</row>");
            rIdx += 2;

            // 3. Bảng kê chi tiết hóa đơn
            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, "II. BẢNG KÊ CHI TIẾT HÓA ĐƠN ĐÃ THANH TOÁN", 4, 24));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            string[] headers = {
                "STT", "Mã HĐ", "Mã Đặt Phòng", "Khách Hàng", "Số Điện Thoại",
                "Phòng", "Hạng Phòng", "Ngày Nhận", "Ngày Trả", "Số Đêm",
                "Tiền Phòng", "Tiền Dịch Vụ", "Mã Voucher", "Giảm Giá",
                "Thực Thu", "Tiền Cọc Đã Thu", "Thu Thêm Tại Quầy",
                "Phương Thức TT", "Thời Gian TT"
            };
            rows.Add(BuildHeaderRow(rIdx, headers));
            rIdx++;

            decimal sumTienPhong = 0, sumTienDV = 0, sumGiamGia = 0, sumThucThu = 0, sumTienCoc = 0, sumThuTaiQuay = 0;
            int sumSoDem = 0;
            int stt = 1;

            if (dtHoaDon != null)
            {
                foreach (DataRow dr in dtHoaDon.Rows)
                {
                    string maHD = Convert.ToString(dr["Mã HĐ"]) ?? "";
                    string maDP = Convert.ToString(dr["Mã Đặt Phòng"]) ?? "";
                    string khach = Convert.ToString(dr["Khách Hàng"]) ?? "";
                    string sdt = dtHoaDon.Columns.Contains("Số Điện Thoại") ? (Convert.ToString(dr["Số Điện Thoại"]) ?? "---") : "---";
                    string phong = Convert.ToString(dr["Phòng"]) ?? "";
                    string hangPhong = dtHoaDon.Columns.Contains("Hạng Phòng") ? (Convert.ToString(dr["Hạng Phòng"]) ?? "---") : "---";
                    string ngayNhan = dtHoaDon.Columns.Contains("Ngày Nhận") ? (Convert.ToString(dr["Ngày Nhận"]) ?? "---") : "---";
                    string ngayTra = dtHoaDon.Columns.Contains("Ngày Trả") ? (Convert.ToString(dr["Ngày Trả"]) ?? "---") : "---";
                    int soDem = dtHoaDon.Columns.Contains("Số Đêm") && dr["Số Đêm"] != DBNull.Value ? Convert.ToInt32(dr["Số Đêm"]) : 0;

                    decimal tienPhong = dr["Tiền Phòng"] != DBNull.Value ? Convert.ToDecimal(dr["Tiền Phòng"]) : 0;
                    decimal tienDV = dtHoaDon.Columns.Contains("Tiền Dịch Vụ") && dr["Tiền Dịch Vụ"] != DBNull.Value
                        ? Convert.ToDecimal(dr["Tiền Dịch Vụ"])
                        : (dtHoaDon.Columns.Contains("Tiền DV") && dr["Tiền DV"] != DBNull.Value ? Convert.ToDecimal(dr["Tiền DV"]) : 0);
                    string voucher = dtHoaDon.Columns.Contains("Mã Voucher") ? (Convert.ToString(dr["Mã Voucher"]) ?? "---") : "---";
                    decimal giamGia = dr["Giảm Giá"] != DBNull.Value ? Convert.ToDecimal(dr["Giảm Giá"]) : 0;
                    decimal thucThu = dr["Thực Thu"] != DBNull.Value ? Convert.ToDecimal(dr["Thực Thu"]) : 0;
                    decimal tienCoc = dtHoaDon.Columns.Contains("Tiền Cọc Đã Thu") && dr["Tiền Cọc Đã Thu"] != DBNull.Value
                        ? Convert.ToDecimal(dr["Tiền Cọc Đã Thu"])
                        : (dtHoaDon.Columns.Contains("Tiền Cọc") && dr["Tiền Cọc"] != DBNull.Value ? Convert.ToDecimal(dr["Tiền Cọc"]) : 0);
                    decimal thuTaiQuay = dtHoaDon.Columns.Contains("Thu Thêm Tại Quầy") && dr["Thu Thêm Tại Quầy"] != DBNull.Value
                        ? Convert.ToDecimal(dr["Thu Thêm Tại Quầy"])
                        : (dtHoaDon.Columns.Contains("Thu Tại Quầy") && dr["Thu Tại Quầy"] != DBNull.Value ? Convert.ToDecimal(dr["Thu Tại Quầy"]) : 0);
                    string pttt = Convert.ToString(dr["Phương Thức TT"]) ?? "";
                    string thoiGian = dtHoaDon.Columns.Contains("Thời Gian TT")
                        ? (Convert.ToString(dr["Thời Gian TT"]) ?? "")
                        : (Convert.ToString(dr["Ngày Lập"]) ?? "");

                    sumSoDem += soDem;
                    sumTienPhong += tienPhong;
                    sumTienDV += tienDV;
                    sumGiamGia += giamGia;
                    sumThucThu += thucThu;
                    sumTienCoc += tienCoc;
                    sumThuTaiQuay += thuTaiQuay;

                    var cb = new StringBuilder();
                    cb.Append(NumCell(rIdx, 1, stt, 8));
                    cb.Append(TextCell(rIdx, 2, maHD, 7));
                    cb.Append(TextCell(rIdx, 3, maDP, 7));
                    cb.Append(TextCell(rIdx, 4, khach, 6));
                    cb.Append(TextCell(rIdx, 5, sdt, 7));
                    cb.Append(TextCell(rIdx, 6, phong, 7));
                    cb.Append(TextCell(rIdx, 7, hangPhong, 6));
                    cb.Append(TextCell(rIdx, 8, ngayNhan, 7));
                    cb.Append(TextCell(rIdx, 9, ngayTra, 7));
                    cb.Append(NumCell(rIdx, 10, soDem, 8));
                    cb.Append(NumCell(rIdx, 11, tienPhong, 9));
                    cb.Append(NumCell(rIdx, 12, tienDV, 9));
                    cb.Append(TextCell(rIdx, 13, voucher, 7));
                    cb.Append(NumCell(rIdx, 14, giamGia, 9));
                    cb.Append(NumCell(rIdx, 15, thucThu, 10));
                    cb.Append(NumCell(rIdx, 16, tienCoc, 9));
                    cb.Append(NumCell(rIdx, 17, thuTaiQuay, 9));
                    cb.Append(TextCell(rIdx, 18, pttt, 6));
                    cb.Append(TextCell(rIdx, 19, thoiGian, 7));

                    rows.Add($@"<row r=""{rIdx}"" ht=""21"" customHeight=""1"">{cb}</row>");
                    rIdx++;
                    stt++;
                }
            }

            // Dòng TỔNG CỘNG
            var totalCb = new StringBuilder();
            AppendMergedTextCells(totalCb, rIdx, 1, 9, $"TỔNG CỘNG ({stt - 1} HÓA ĐƠN)", 11);
            merges.Add(MergeRef(rIdx, 1, rIdx, 9));
            totalCb.Append(NumCell(rIdx, 10, sumSoDem, 13));
            totalCb.Append(NumCell(rIdx, 11, sumTienPhong, 12));
            totalCb.Append(NumCell(rIdx, 12, sumTienDV, 12));
            totalCb.Append(TextCell(rIdx, 13, "---", 11));
            totalCb.Append(NumCell(rIdx, 14, sumGiamGia, 12));
            totalCb.Append(NumCell(rIdx, 15, sumThucThu, 12));
            totalCb.Append(NumCell(rIdx, 16, sumTienCoc, 12));
            totalCb.Append(NumCell(rIdx, 17, sumThuTaiQuay, 12));
            totalCb.Append(TextCell(rIdx, 18, "", 11));
            totalCb.Append(TextCell(rIdx, 19, "", 11));
            rows.Add($@"<row r=""{rIdx}"" ht=""24"" customHeight=""1"">{totalCb}</row>");
            rIdx += 2;

            // 4. Bảng phụ: Top dịch vụ doanh thu cao
            if (dtTopDV != null && dtTopDV.Rows.Count > 0)
            {
                rows.Add(BuildSingleTextRow(rIdx, 1, 8, "III. THỐNG KÊ TOP DỊCH VỤ PHỤ TRỢ DOANH THU CAO TRONG KỲ", 4, 24));
                merges.Add(MergeRef(rIdx, 1, rIdx, 8));
                rIdx++;

                var dvHeader = new StringBuilder();
                dvHeader.Append(TextCell(rIdx, 1, "Hạng", 5));
                AppendMergedTextCells(dvHeader, rIdx, 2, 4, "Tên Dịch Vụ", 5);
                merges.Add(MergeRef(rIdx, 2, rIdx, 4));
                dvHeader.Append(TextCell(rIdx, 5, "Số Lượng Bán", 5));
                AppendMergedTextCells(dvHeader, rIdx, 6, 7, "Doanh Thu Dịch Vụ", 5);
                merges.Add(MergeRef(rIdx, 6, rIdx, 7));
                rows.Add($@"<row r=""{rIdx}"" ht=""24"" customHeight=""1"">{dvHeader}</row>");
                rIdx++;

                int rank = 1;
                decimal sumDvTop = 0;
                foreach (DataRow dr in dtTopDV.Rows)
                {
                    string tenDV = Convert.ToString(dr["Tên Dịch Vụ"]) ?? "";
                    decimal sl = dr["Số Lần"] != DBNull.Value ? Convert.ToDecimal(dr["Số Lần"]) : 0;
                    decimal dt = dr["Doanh Thu"] != DBNull.Value ? Convert.ToDecimal(dr["Doanh Thu"]) : 0;
                    sumDvTop += dt;

                    var dvRow = new StringBuilder();
                    dvRow.Append(NumCell(rIdx, 1, rank, 8));
                    AppendMergedTextCells(dvRow, rIdx, 2, 4, tenDV, 6);
                    merges.Add(MergeRef(rIdx, 2, rIdx, 4));
                    dvRow.Append(TextCell(rIdx, 5, sl.ToString("0.##", Vi), 7));
                    AppendMergedNumCells(dvRow, rIdx, 6, 7, dt, 10);
                    merges.Add(MergeRef(rIdx, 6, rIdx, 7));
                    rows.Add($@"<row r=""{rIdx}"" ht=""21"" customHeight=""1"">{dvRow}</row>");
                    rIdx++;
                    rank++;
                }
                rIdx++;
            }

            // 5. Khối chữ ký xác nhận
            AppendSignatures(rows, merges, ref rIdx, 2, 5, 13, 18, nguoiLap);

            double[] widths = { 6, 17, 17, 24, 15, 9, 24, 13, 13, 10, 16, 16, 14, 15, 18, 16, 18, 25, 18 };
            return WrapWorksheetXml(widths, rows, merges);
        }

        // SHEET 2: BÁO CÁO CÔNG SUẤT PHÒNG & LƯỢT ĐẶT
        private static string BuildSheetCongSuatXml(
            DateTime tuNgay,
            DateTime denNgay,
            string nguoiLap,
            DataTable dtCongSuat,
            DataTable dtLuotDat)
        {
            const int totalCols = 8;
            var rows = new List<string>();
            var merges = new List<string>();
            int rIdx = 1;

            AppendBanner(rows, merges, ref rIdx, totalCols,
                "KHÁCH SẠN AN NHIÊN — AN NHIEN HOTEL & RESORT",
                "BÁO CÁO CÔNG SUẤT KHAI THÁC BUỒNG PHÒNG & THỐNG KÊ LƯỢT ĐẶT",
                $"Kỳ báo cáo: Từ ngày {tuNgay:dd/MM/yyyy} đến ngày {denNgay:dd/MM/yyyy}   |   Người lập: {nguoiLap}   |   Thời điểm xuất: {DateTime.Now:dd/MM/yyyy HH:mm}");
            rIdx++;

            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, "I. BẢNG PHÂN TÍCH CÔNG SUẤT SỬ DỤNG BUỒNG PHÒNG THEO HẠNG PHÒNG", 4, 24));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            string[] csHeaders = {
                "STT", "Hạng Phòng", "Đơn Giá Niêm Yết", "Tổng Số Phòng",
                "Đang Có Khách", "Sẵn Sàng Đón Khách", "Đang Bảo Trì", "Tỷ Lệ Lấp Đầy"
            };
            rows.Add(BuildHeaderRow(rIdx, csHeaders));
            rIdx++;

            int stt = 1;
            int sumTongPhong = 0, sumDangO = 0, sumSanSang = 0, sumBaoTri = 0;
            if (dtCongSuat != null)
            {
                foreach (DataRow dr in dtCongSuat.Rows)
                {
                    string hang = dr.Table.Columns.Contains("Hạng Phòng") ? Convert.ToString(dr["Hạng Phòng"]) : Convert.ToString(dr["Loại Phòng"]);
                    decimal gia = dr.Table.Columns.Contains("Đơn Giá Niêm Yết") ? Convert.ToDecimal(dr["Đơn Giá Niêm Yết"]) : 0;
                    int tong = Convert.ToInt32(dr["Tổng Số Phòng"]);
                    int dangO = dr.Table.Columns.Contains("Đang Có Khách") ? Convert.ToInt32(dr["Đang Có Khách"]) : Convert.ToInt32(dr["Đang Ở"]);
                    int sanSang = dr.Table.Columns.Contains("Sẵn Sàng Đón Khách") ? Convert.ToInt32(dr["Sẵn Sàng Đón Khách"]) : Math.Max(0, tong - dangO);
                    int baoTri = dr.Table.Columns.Contains("Đang Bảo Trì") ? Convert.ToInt32(dr["Đang Bảo Trì"]) : 0;
                    string tyLe = dr.Table.Columns.Contains("Tỷ Lệ Lấp Đầy") ? Convert.ToString(dr["Tỷ Lệ Lấp Đầy"]) : Convert.ToString(dr["Công Suất"]);

                    sumTongPhong += tong;
                    sumDangO += dangO;
                    sumSanSang += sanSang;
                    sumBaoTri += baoTri;

                    var cb = new StringBuilder();
                    cb.Append(NumCell(rIdx, 1, stt, 8));
                    cb.Append(TextCell(rIdx, 2, hang ?? "", 6));
                    cb.Append(NumCell(rIdx, 3, gia, 9));
                    cb.Append(NumCell(rIdx, 4, tong, 8));
                    cb.Append(NumCell(rIdx, 5, dangO, 8));
                    cb.Append(NumCell(rIdx, 6, sanSang, 8));
                    cb.Append(NumCell(rIdx, 7, baoTri, 8));
                    cb.Append(TextCell(rIdx, 8, tyLe ?? "0 %", 7));
                    rows.Add($@"<row r=""{rIdx}"" ht=""21"" customHeight=""1"">{cb}</row>");
                    rIdx++;
                    stt++;
                }
            }

            double avgPercent = sumTongPhong > 0 ? Math.Round(sumDangO * 100.0 / sumTongPhong, 1) : 0;
            var totalCs = new StringBuilder();
            AppendMergedTextCells(totalCs, rIdx, 1, 3, "TỔNG CỘNG TOÀN KHÁCH SẠN", 11);
            merges.Add(MergeRef(rIdx, 1, rIdx, 3));
            totalCs.Append(NumCell(rIdx, 4, sumTongPhong, 13));
            totalCs.Append(NumCell(rIdx, 5, sumDangO, 13));
            totalCs.Append(NumCell(rIdx, 6, sumSanSang, 13));
            totalCs.Append(NumCell(rIdx, 7, sumBaoTri, 13));
            totalCs.Append(TextCell(rIdx, 8, $"{avgPercent:0.#} %", 11));
            rows.Add($@"<row r=""{rIdx}"" ht=""24"" customHeight=""1"">{totalCs}</row>");
            rIdx += 2;

            // Bảng 2: Lượt đặt và hủy theo ngày
            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, "II. THỐNG KÊ LƯỢT ĐẶT PHÒNG & LƯỢT HỦY THEO NGÀY TRONG KỲ", 4, 24));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            var ldHeader = new StringBuilder();
            ldHeader.Append(TextCell(rIdx, 1, "STT", 5));
            ldHeader.Append(TextCell(rIdx, 2, "Ngày Ghi Nhận", 5));
            ldHeader.Append(TextCell(rIdx, 3, "Tổng Lượt Đặt", 5));
            ldHeader.Append(TextCell(rIdx, 4, "Lượt Hủy Phòng", 5));
            ldHeader.Append(TextCell(rIdx, 5, "Lượt Lưu Trú Thành Công", 5));
            ldHeader.Append(TextCell(rIdx, 6, "Tỷ Lệ Hủy (%)", 5));
            rows.Add($@"<row r=""{rIdx}"" ht=""24"" customHeight=""1"">{ldHeader}</row>");
            rIdx++;

            int sttLd = 1, sumDat = 0, sumHuy = 0;
            if (dtLuotDat != null)
            {
                foreach (DataRow dr in dtLuotDat.Rows)
                {
                    string ngay = Convert.ToString(dr["Ngày Đặt"]) ?? "";
                    int dat = Convert.ToInt32(dr["Lượt Đặt"]);
                    int huy = Convert.ToInt32(dr["Lượt Hủy"]);
                    int thanhCong = Math.Max(0, dat - huy);
                    double tyLeHuy = dat > 0 ? Math.Round(huy * 100.0 / dat, 1) : 0;

                    sumDat += dat;
                    sumHuy += huy;

                    var cb = new StringBuilder();
                    cb.Append(NumCell(rIdx, 1, sttLd, 8));
                    cb.Append(TextCell(rIdx, 2, ngay, 7));
                    cb.Append(NumCell(rIdx, 3, dat, 8));
                    cb.Append(NumCell(rIdx, 4, huy, 8));
                    cb.Append(NumCell(rIdx, 5, thanhCong, 8));
                    cb.Append(TextCell(rIdx, 6, $"{tyLeHuy:0.#} %", 7));
                    rows.Add($@"<row r=""{rIdx}"" ht=""21"" customHeight=""1"">{cb}</row>");
                    rIdx++;
                    sttLd++;
                }
            }

            double tongTyLeHuy = sumDat > 0 ? Math.Round(sumHuy * 100.0 / sumDat, 1) : 0;
            var totalLd = new StringBuilder();
            AppendMergedTextCells(totalLd, rIdx, 1, 2, "TỔNG CỘNG TRONG KỲ", 11);
            merges.Add(MergeRef(rIdx, 1, rIdx, 2));
            totalLd.Append(NumCell(rIdx, 3, sumDat, 13));
            totalLd.Append(NumCell(rIdx, 4, sumHuy, 13));
            totalLd.Append(NumCell(rIdx, 5, Math.Max(0, sumDat - sumHuy), 13));
            totalLd.Append(TextCell(rIdx, 6, $"{tongTyLeHuy:0.#} %", 11));
            rows.Add($@"<row r=""{rIdx}"" ht=""24"" customHeight=""1"">{totalLd}</row>");
            rIdx += 2;

            AppendSignatures(rows, merges, ref rIdx, 1, 3, 6, 8, nguoiLap);

            double[] widths = { 8, 28, 20, 18, 18, 22, 18, 18 };
            return WrapWorksheetXml(widths, rows, merges);
        }

        // SHEET 3: BÁO CÁO PHÂN HẠNG KHÁCH HÀNG VIP
        private static string BuildSheetKhachHangVipXml(
            DateTime tuNgay,
            DateTime denNgay,
            string nguoiLap,
            DataTable dtVip)
        {
            const int totalCols = 9;
            var rows = new List<string>();
            var merges = new List<string>();
            int rIdx = 1;

            AppendBanner(rows, merges, ref rIdx, totalCols,
                "KHÁCH SẠN AN NHIÊN — AN NHIEN HOTEL & RESORT",
                "BÁO CÁO PHÂN HẠNG KHÁCH HÀNG THÂN THIẾT & DOANH THU CHI TIÊU (RFM)",
                $"Tính đến ngày: {denNgay:dd/MM/yyyy}   |   Người lập: {nguoiLap}   |   Thời điểm xuất: {DateTime.Now:dd/MM/yyyy HH:mm}");
            rIdx++;

            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, "I. BẢNG XẾP HẠNG CHI TIÊU VÀ PHÂN HẠNG THÀNH VIÊN KHÁCH HÀNG", 4, 24));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            string[] headers = {
                "Hạng", "Mã KH", "Họ và Tên Khách Hàng", "Số Điện Thoại",
                "Quốc Tịch", "Số Lần Lưu Trú", "Lưu Trú Gần Nhất",
                "Tổng Chi Tiêu Thực Tế", "Hạng Thành Viên"
            };
            rows.Add(BuildHeaderRow(rIdx, headers));
            rIdx++;

            int stt = 1, sumLuot = 0;
            decimal sumChiTieu = 0;
            if (dtVip != null)
            {
                foreach (DataRow dr in dtVip.Rows)
                {
                    string maKH = Convert.ToString(dr["Mã KH"]) ?? "";
                    string hoTen = dr.Table.Columns.Contains("Họ và Tên Khách Hàng")
                        ? Convert.ToString(dr["Họ và Tên Khách Hàng"])
                        : Convert.ToString(dr["Tên Khách Hàng"]);
                    string sdt = dr.Table.Columns.Contains("Số Điện Thoại")
                        ? Convert.ToString(dr["Số Điện Thoại"])
                        : Convert.ToString(dr["Điện Thoại"]);
                    string quocTich = dr.Table.Columns.Contains("Quốc Tịch")
                        ? Convert.ToString(dr["Quốc Tịch"])
                        : "Việt Nam";
                    int soLan = dr.Table.Columns.Contains("Số Lần Lưu Trú")
                        ? Convert.ToInt32(dr["Số Lần Lưu Trú"])
                        : Convert.ToInt32(dr["Số Lần Thuê"]);
                    string ganNhat = dr.Table.Columns.Contains("Lưu Trú Gần Nhất")
                        ? Convert.ToString(dr["Lưu Trú Gần Nhất"])
                        : "---";
                    decimal chiTieu = Convert.ToDecimal(dr["Tổng Chi Tiêu"]);
                    string hang = dr.Table.Columns.Contains("Hạng Thành Viên")
                        ? Convert.ToString(dr["Hạng Thành Viên"])
                        : (dr.Table.Columns.Contains("Hạng VIP") ? Convert.ToString(dr["Hạng VIP"]) : "Khách mới");

                    sumLuot += soLan;
                    sumChiTieu += chiTieu;

                    var cb = new StringBuilder();
                    cb.Append(NumCell(rIdx, 1, stt, 8));
                    cb.Append(TextCell(rIdx, 2, maKH, 7));
                    cb.Append(TextCell(rIdx, 3, hoTen ?? "", 6));
                    cb.Append(TextCell(rIdx, 4, sdt ?? "", 7));
                    cb.Append(TextCell(rIdx, 5, quocTich ?? "Việt Nam", 7));
                    cb.Append(NumCell(rIdx, 6, soLan, 8));
                    cb.Append(TextCell(rIdx, 7, ganNhat ?? "---", 7));
                    cb.Append(NumCell(rIdx, 8, chiTieu, 10));
                    cb.Append(TextCell(rIdx, 9, hang ?? "", 7));
                    rows.Add($@"<row r=""{rIdx}"" ht=""21"" customHeight=""1"">{cb}</row>");
                    rIdx++;
                    stt++;
                }
            }

            var totalCb = new StringBuilder();
            AppendMergedTextCells(totalCb, rIdx, 1, 5, $"TỔNG CỘNG ({stt - 1} KHÁCH HÀNG)", 11);
            merges.Add(MergeRef(rIdx, 1, rIdx, 5));
            totalCb.Append(NumCell(rIdx, 6, sumLuot, 13));
            totalCb.Append(TextCell(rIdx, 7, "---", 11));
            totalCb.Append(NumCell(rIdx, 8, sumChiTieu, 12));
            totalCb.Append(TextCell(rIdx, 9, "", 11));
            rows.Add($@"<row r=""{rIdx}"" ht=""24"" customHeight=""1"">{totalCb}</row>");
            rIdx += 2;

            AppendSignatures(rows, merges, ref rIdx, 1, 3, 7, 9, nguoiLap);

            double[] widths = { 8, 14, 28, 16, 16, 16, 18, 22, 22 };
            return WrapWorksheetXml(widths, rows, merges);
        }

        // CÁC HÀM DỰNG XML WORKSHEET & OPENXML
        private static void AppendBanner(
            List<string> rows,
            List<string> merges,
            ref int rIdx,
            int totalCols,
            string hotelTitle,
            string reportTitle,
            string metaLine)
        {
            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, hotelTitle, 1, 28));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, reportTitle, 2, 26));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;

            rows.Add(BuildSingleTextRow(rIdx, 1, totalCols, metaLine, 3, 22));
            merges.Add(MergeRef(rIdx, 1, rIdx, totalCols));
            rIdx++;
        }

        private static void AppendSignatures(
            List<string> rows,
            List<string> merges,
            ref int rIdx,
            int leftStart,
            int leftEnd,
            int rightStart,
            int rightEnd,
            string nguoiLap)
        {
            var dateRow = new StringBuilder();
            AppendMergedTextCells(dateRow, rIdx, rightStart, rightEnd, $"Tp. Hồ Chí Minh, ngày {DateTime.Now:dd} tháng {DateTime.Now:MM} năm {DateTime.Now:yyyy}", 15);
            merges.Add(MergeRef(rIdx, rightStart, rIdx, rightEnd));
            rows.Add($@"<row r=""{rIdx}"" ht=""20"" customHeight=""1"">{dateRow}</row>");
            rIdx++;

            var titleRow = new StringBuilder();
            AppendMergedTextCells(titleRow, rIdx, leftStart, leftEnd, "NGƯỜI LẬP BIỂU", 14);
            merges.Add(MergeRef(rIdx, leftStart, rIdx, leftEnd));
            AppendMergedTextCells(titleRow, rIdx, rightStart, rightEnd, "BAN QUẢN LÝ KHÁCH SẠN", 14);
            merges.Add(MergeRef(rIdx, rightStart, rIdx, rightEnd));
            rows.Add($@"<row r=""{rIdx}"" ht=""22"" customHeight=""1"">{titleRow}</row>");
            rIdx++;

            var noteRow = new StringBuilder();
            AppendMergedTextCells(noteRow, rIdx, leftStart, leftEnd, "(Ký và ghi rõ họ tên)", 15);
            merges.Add(MergeRef(rIdx, leftStart, rIdx, leftEnd));
            AppendMergedTextCells(noteRow, rIdx, rightStart, rightEnd, "(Ký tên và đóng dấu)", 15);
            merges.Add(MergeRef(rIdx, rightStart, rIdx, rightEnd));
            rows.Add($@"<row r=""{rIdx}"" ht=""18"" customHeight=""1"">{noteRow}</row>");
            rIdx += 3;

            var nameRow = new StringBuilder();
            AppendMergedTextCells(nameRow, rIdx, leftStart, leftEnd, nguoiLap, 14);
            merges.Add(MergeRef(rIdx, leftStart, rIdx, leftEnd));
            AppendMergedTextCells(nameRow, rIdx, rightStart, rightEnd, "An Nhiên Hotel Management", 14);
            merges.Add(MergeRef(rIdx, rightStart, rIdx, rightEnd));
            rows.Add($@"<row r=""{rIdx}"" ht=""22"" customHeight=""1"">{nameRow}</row>");
            rIdx++;
        }

        private static string BuildSingleTextRow(int rowIdx, int startCol, int endCol, string text, int styleId, int height)
        {
            var sb = new StringBuilder();
            AppendMergedTextCells(sb, rowIdx, startCol, endCol, text, styleId);
            return $@"<row r=""{rowIdx}"" ht=""{height}"" customHeight=""1"">{sb}</row>";
        }

        private static void AppendMergedTextCells(StringBuilder sb, int rowIdx, int startCol, int endCol, string text, int styleId)
        {
            sb.Append(TextCell(rowIdx, startCol, text, styleId));
            for (int c = startCol + 1; c <= endCol; c++)
                sb.Append(TextCell(rowIdx, c, "", styleId));
        }

        private static void AppendMergedNumCells(StringBuilder sb, int rowIdx, int startCol, int endCol, decimal val, int styleId)
        {
            sb.Append(NumCell(rowIdx, startCol, val, styleId));
            for (int c = startCol + 1; c <= endCol; c++)
                sb.Append(TextCell(rowIdx, c, "", styleId));
        }

        private static string BuildHeaderRow(int rowIdx, string[] headers)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < headers.Length; i++)
                sb.Append(TextCell(rowIdx, i + 1, headers[i], 5));
            return $@"<row r=""{rowIdx}"" ht=""25"" customHeight=""1"">{sb}</row>";
        }

        private static string TextCell(int row, int col, string text, int styleId)
        {
            string cellRef = ColName(col) + row;
            return $@"<c r=""{cellRef}"" s=""{styleId}"" t=""inlineStr""><is><t xml:space=""preserve"">{Escape(text)}</t></is></c>";
        }

        private static string NumCell(int row, int col, decimal value, int styleId)
        {
            string cellRef = ColName(col) + row;
            return $@"<c r=""{cellRef}"" s=""{styleId}""><v>{value.ToString(CultureInfo.InvariantCulture)}</v></c>";
        }

        private static string MergeRef(int r1, int c1, int r2, int c2) =>
            $@"<mergeCell ref=""{ColName(c1)}{r1}:{ColName(c2)}{r2}""/>";

        private static string ColName(int index)
        {
            string name = "";
            while (index > 0)
            {
                int rem = (index - 1) % 26;
                name = (char)('A' + rem) + name;
                index = (index - 1) / 26;
            }
            return name;
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '\t' || c == '\n' || c == '\r' || c >= 0x20)
                    sb.Append(c);
            }
            return SecurityElement.Escape(sb.ToString()) ?? "";
        }

        private static string WrapWorksheetXml(double[] colWidths, List<string> rows, List<string> merges)
        {
            var sb = new StringBuilder();
            sb.Append(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
  <sheetViews><sheetView workbookViewId=""0"" showGridLines=""1""/></sheetViews>
  <cols>");
            for (int i = 0; i < colWidths.Length; i++)
            {
                int colIdx = i + 1;
                sb.Append($@"<col min=""{colIdx}"" max=""{colIdx}"" width=""{colWidths[i].ToString(CultureInfo.InvariantCulture)}"" customWidth=""1""/>");
            }
            sb.Append("</cols><sheetData>");
            foreach (string r in rows) sb.Append(r);
            sb.Append("</sheetData>");
            if (merges.Count > 0)
            {
                sb.Append($@"<mergeCells count=""{merges.Count}"">");
                foreach (string m in merges) sb.Append(m);
                sb.Append("</mergeCells>");
            }
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        private static void AddEntry(ZipArchive zip, string path, string content)
        {
            var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(content);
        }

        private static string GetContentTypesXml() => @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml"" ContentType=""application/xml""/>
  <Override PartName=""/xl/workbook.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml""/>
  <Override PartName=""/xl/styles.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml""/>
  <Override PartName=""/xl/worksheets/sheet1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
  <Override PartName=""/xl/worksheets/sheet2.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
  <Override PartName=""/xl/worksheets/sheet3.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
</Types>";

        private static string GetRootRelsXml() => @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""xl/workbook.xml""/>
</Relationships>";

        private static string GetWorkbookXml(int activeTab) => $@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<workbook xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main""
          xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">
  <bookViews><workbookView activeTab=""{activeTab}""/></bookViews>
  <sheets>
    <sheet name=""1. Doanh thu &amp; Hóa đơn"" sheetId=""1"" r:id=""rId1""/>
    <sheet name=""2. Công suất &amp; Lượt đặt"" sheetId=""2"" r:id=""rId2""/>
    <sheet name=""3. Khách hàng VIP"" sheetId=""3"" r:id=""rId3""/>
  </sheets>
</workbook>";

        private static string GetWorkbookRelsXml() => @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet1.xml""/>
  <Relationship Id=""rId2"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet2.xml""/>
  <Relationship Id=""rId3"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet3.xml""/>
  <Relationship Id=""rId4"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"" Target=""styles.xml""/>
</Relationships>";

        private static string GetStylesXml() => @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<styleSheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
  <numFmts count=""2"">
    <numFmt numFmtId=""164"" formatCode=""#,##0""/>
    <numFmt numFmtId=""165"" formatCode=""#,##0\ &quot;đ&quot;""/>
  </numFmts>
  <fonts count=""10"">
    <font><sz val=""10""/><color rgb=""FF0F172A""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""13""/><color rgb=""FFFFFFFF""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""12""/><color rgb=""FFFDE047""/><name val=""Segoe UI""/></font>
    <font><i/><sz val=""10""/><color rgb=""FF334155""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""11""/><color rgb=""FF0F172A""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""10""/><color rgb=""FFFFFFFF""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""10""/><color rgb=""FF15803D""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""10.5""/><color rgb=""FF92400E""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""10""/><color rgb=""FF0F172A""/><name val=""Segoe UI""/></font>
    <font><b/><sz val=""11""/><color rgb=""FFEA580C""/><name val=""Segoe UI""/></font>
  </fonts>
  <fills count=""8"">
    <fill><patternFill patternType=""none""/></fill>
    <fill><patternFill patternType=""gray125""/></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FF0F172A""/></patternFill></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FF1E3A8A""/></patternFill></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FFF1F5F9""/></patternFill></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FF1E293B""/></patternFill></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FFFEF3C7""/></patternFill></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FFEFF6FF""/></patternFill></fill>
  </fills>
  <borders count=""3"">
    <border><left/><right/><top/><bottom/><diagonal/></border>
    <border>
      <left style=""thin""><color rgb=""FFCBD5E1""/></left>
      <right style=""thin""><color rgb=""FFCBD5E1""/></right>
      <top style=""thin""><color rgb=""FFCBD5E1""/></top>
      <bottom style=""thin""><color rgb=""FFCBD5E1""/></bottom>
      <diagonal/>
    </border>
    <border>
      <left style=""thin""><color rgb=""FFD97706""/></left>
      <right style=""thin""><color rgb=""FFD97706""/></right>
      <top style=""medium""><color rgb=""FFD97706""/></top>
      <bottom style=""double""><color rgb=""FFD97706""/></bottom>
      <diagonal/>
    </border>
  </borders>
  <cellStyleXfs count=""1"">
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0""/>
  </cellStyleXfs>
  <cellXfs count=""18"">
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0""/>
    <xf numFmtId=""0"" fontId=""1"" fillId=""2"" borderId=""0"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""2"" fillId=""3"" borderId=""0"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""3"" fillId=""4"" borderId=""1"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""4"" fillId=""0"" borderId=""0"" xfId=""0"" applyFont=""1"" applyAlignment=""1""><alignment horizontal=""left"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""5"" fillId=""5"" borderId=""1"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center"" wrapText=""1""/></xf>
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""1"" xfId=""0"" applyFont=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""left"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""1"" xfId=""0"" applyFont=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""164"" fontId=""0"" fillId=""0"" borderId=""1"" xfId=""0"" applyNumberFormat=""1"" applyFont=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""165"" fontId=""0"" fillId=""0"" borderId=""1"" xfId=""0"" applyNumberFormat=""1"" applyFont=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""right"" vertical=""center""/></xf>
    <xf numFmtId=""165"" fontId=""6"" fillId=""0"" borderId=""1"" xfId=""0"" applyNumberFormat=""1"" applyFont=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""right"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""7"" fillId=""6"" borderId=""2"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""165"" fontId=""7"" fillId=""6"" borderId=""2"" xfId=""0"" applyNumberFormat=""1"" applyFont=""1"" applyFill=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""right"" vertical=""center""/></xf>
    <xf numFmtId=""164"" fontId=""7"" fillId=""6"" borderId=""2"" xfId=""0"" applyNumberFormat=""1"" applyFont=""1"" applyFill=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""8"" fillId=""0"" borderId=""0"" xfId=""0"" applyFont=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""3"" fillId=""0"" borderId=""0"" xfId=""0"" applyFont=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""8"" fillId=""7"" borderId=""1"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""9"" fillId=""0"" borderId=""1"" xfId=""0"" applyFont=""1"" applyBorder=""1"" applyAlignment=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
  </cellXfs>
</styleSheet>";
    }
}
