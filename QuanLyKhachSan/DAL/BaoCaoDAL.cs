using System;
using System.Data;

namespace Quản_Lý_Khách_Sạn.DAL
{
    public class BaoCaoDAL
    {
        // 1. Thống kê tổng quan doanh thu theo khoảng thời gian
        public DataTable LayTongQuanDoanhThu(DateTime tuNgay, DateTime denNgay)
        {
            string sql = @"
                SELECT 
                    COALESCE(SUM(GREATEST(0, hd.TienPhong + hd.TienDichVu - hd.TienGiamGia)), 0) AS TongDoanhThu,
                    COALESCE(SUM(hd.TienDichVu), 0) AS DoanhThuDichVu,
                    COALESCE(SUM(hd.TienPhong), 0) AS DoanhThuPhong,
                    COUNT(DISTINCT hd.MaHoaDon) AS SoLuongHoaDon
                FROM HoaDon hd
                WHERE hd.TrangThai = 'Đã thanh toán'
                  AND CAST(COALESCE(hd.NgayThanhToan, hd.NgayLap) AS DATE) BETWEEN @TuNgay AND @DenNgay";

            SqlParameter[] pars = {
                new SqlParameter("@TuNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = tuNgay.Date },
                new SqlParameter("@DenNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = denNgay.Date }
            };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        // 2. Danh sách Hóa đơn chi tiết hiển thị trên bảng và xuất báo cáo
        public DataTable LayDanhSachHoaDonTheoNgay(DateTime tuNgay, DateTime denNgay)
        {
            string sql = @"
                SELECT 
                    hd.MaHoaDon AS ""Mã HĐ"",
                    COALESCE(dp.MaDat, hd.MaDatPhong, '---') AS ""Mã Đặt Phòng"",
                    COALESCE(kh.HoTen, 'Khách vãng lai') AS ""Khách Hàng"",
                    COALESCE(p.SoPhong, '---') AS ""Phòng"",
                    hd.TienPhong AS ""Tiền Phòng"",
                    hd.TienDichVu AS ""Tiền DV"",
                    hd.TienGiamGia AS ""Giảm Giá"",
                    GREATEST(0, hd.TienPhong + hd.TienDichVu - hd.TienGiamGia) AS ""Thực Thu"",
                    hd.TienDatCoc AS ""Tiền Cọc"",
                    hd.TongTien AS ""Thu Tại Quầy"",
                    COALESCE(pt.TenPhuongThuc, hd.MaPTTT) AS ""Phương Thức TT"",
                    TO_CHAR(COALESCE(hd.NgayThanhToan, hd.NgayLap), 'DD/MM/YYYY HH24:MI') AS ""Ngày Lập"",
                    hd.TrangThai AS ""Trạng Thái""
                FROM HoaDon hd
                LEFT JOIN DatPhong dp ON (dp.MaDat = hd.MaDatPhong OR CAST(dp.MaDatPhong AS TEXT) = hd.MaDatPhong)
                LEFT JOIN KhachHang kh ON dp.MaKH = kh.MaKH
                LEFT JOIN Phong p ON dp.MaPhong = p.MaPhong
                LEFT JOIN PhuongThucThanhToan pt ON pt.MaPTTT = hd.MaPTTT
                WHERE hd.TrangThai = 'Đã thanh toán'
                  AND CAST(COALESCE(hd.NgayThanhToan, hd.NgayLap) AS DATE) BETWEEN @TuNgay AND @DenNgay
                ORDER BY COALESCE(hd.NgayThanhToan, hd.NgayLap) DESC, hd.MaHoaDon DESC";

            SqlParameter[] pars = {
                new SqlParameter("@TuNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = tuNgay.Date },
                new SqlParameter("@DenNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = denNgay.Date }
            };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        // Danh sách Hóa đơn đầy đủ 17 cột phục vụ xuất báo cáo Excel chuyên sâu
        public DataTable LayDanhSachHoaDonXuatExcel(DateTime tuNgay, DateTime denNgay)
        {
            string sql = @"
                SELECT 
                    hd.MaHoaDon AS ""Mã HĐ"",
                    COALESCE(dp.MaDat, hd.MaDatPhong, '---') AS ""Mã Đặt Phòng"",
                    COALESCE(kh.HoTen, 'Khách vãng lai') AS ""Khách Hàng"",
                    COALESCE(kh.SoDienThoai, '---') AS ""Số Điện Thoại"",
                    COALESCE(p.SoPhong, '---') AS ""Phòng"",
                    COALESCE(lp.TenLoai, '---') AS ""Hạng Phòng"",
                    COALESCE(TO_CHAR(dp.NgayNhan, 'DD/MM/YYYY'), '---') AS ""Ngày Nhận"",
                    COALESCE(TO_CHAR(dp.NgayTra, 'DD/MM/YYYY'), '---') AS ""Ngày Trả"",
                    CASE WHEN COALESCE(hd.LoaiHoaDon, 'ThanhToanPhong') = 'DichVuRieng' THEN 0 ELSE COALESCE(dp.SoDem, 0) END AS ""Số Đêm"",
                    hd.TienPhong AS ""Tiền Phòng"",
                    hd.TienDichVu AS ""Tiền Dịch Vụ"",
                    COALESCE(vc.Code, '---') AS ""Mã Voucher"",
                    hd.TienGiamGia AS ""Giảm Giá"",
                    GREATEST(0, hd.TienPhong + hd.TienDichVu - hd.TienGiamGia) AS ""Thực Thu"",
                    hd.TienDatCoc AS ""Tiền Cọc Đã Thu"",
                    hd.TongTien AS ""Thu Thêm Tại Quầy"",
                    COALESCE(pt.TenPhuongThuc, hd.MaPTTT) AS ""Phương Thức TT"",
                    CASE WHEN COALESCE(hd.LoaiHoaDon, 'ThanhToanPhong') = 'DichVuRieng' THEN 'Thu dịch vụ riêng' ELSE 'Quyết toán phòng' END AS ""Loại Hóa Đơn"",
                    TO_CHAR(COALESCE(hd.NgayThanhToan, hd.NgayLap), 'DD/MM/YYYY HH24:MI') AS ""Thời Gian TT"",
                    hd.TrangThai AS ""Trạng Thái""
                FROM HoaDon hd
                LEFT JOIN DatPhong dp ON (dp.MaDat = hd.MaDatPhong OR CAST(dp.MaDatPhong AS TEXT) = hd.MaDatPhong)
                LEFT JOIN KhachHang kh ON dp.MaKH = kh.MaKH
                LEFT JOIN Phong p ON dp.MaPhong = p.MaPhong
                LEFT JOIN LoaiPhong lp ON p.MaLoai = lp.MaLoai
                LEFT JOIN PhuongThucThanhToan pt ON pt.MaPTTT = hd.MaPTTT
                LEFT JOIN Voucher vc ON hd.MaVoucher = vc.MaVoucher
                WHERE hd.TrangThai = 'Đã thanh toán'
                  AND CAST(COALESCE(hd.NgayThanhToan, hd.NgayLap) AS DATE) BETWEEN @TuNgay AND @DenNgay
                ORDER BY COALESCE(hd.NgayThanhToan, hd.NgayLap) DESC, hd.MaHoaDon DESC";

            SqlParameter[] pars = {
                new SqlParameter("@TuNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = tuNgay.Date },
                new SqlParameter("@DenNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = denNgay.Date }
            };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        // 3. Top dịch vụ sử dụng nhiều
        public DataTable LayTopDichVuSuDungNhieu(DateTime tuNgay, DateTime denNgay)
        {
            string sql = @"
                SELECT 
                    dv.TenDichVu AS ""Tên Dịch Vụ"",
                    COALESCE(SUM(ct.SoLuong), 0) AS ""Số Lần"",
                    COALESCE(SUM(ct.ThanhTien), 0) AS ""Doanh Thu""
                FROM DichVu dv
                INNER JOIN ChiTietHoaDon ct ON dv.MaDichVu = ct.MaDichVu
                INNER JOIN HoaDon hd ON ct.MaHoaDon = hd.MaHoaDon
                WHERE hd.TrangThai = 'Đã thanh toán'
                  AND CAST(COALESCE(hd.NgayThanhToan, hd.NgayLap) AS DATE) BETWEEN @TuNgay AND @DenNgay
                GROUP BY dv.MaDichVu, dv.TenDichVu
                ORDER BY ""Doanh Thu"" DESC
                LIMIT 5";

            SqlParameter[] pars = {
                new SqlParameter("@TuNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = tuNgay.Date },
                new SqlParameter("@DenNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = denNgay.Date }
            };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        // 4. Báo cáo công suất sử dụng phòng (%)
        public DataTable LayCongSuatPhong()
        {
            string sql = @"
                SELECT 
                    TenLoai AS ""Loại Phòng"",
                    TongSoPhong AS ""Tổng Số Phòng"",
                    SoPhongDangCoKhach AS ""Đang Ở"",
                    ROUND(TyLeLapDayPhanTram::NUMERIC, 1)::TEXT || ' %' AS ""Công Suất""
                FROM vw_KhaiThacCongSuatLoaiPhong";

            return DatabaseHelper.ExecuteQuery(sql);
        }

        // 5. Thống kê lượt đặt phòng theo khoảng thời gian
        public DataTable LayLuotDatPhong(DateTime tuNgay, DateTime denNgay)
        {
            string sql = @"
                SELECT 
                    TO_CHAR(dp.NgayTao, 'DD/MM/YYYY') AS ""Ngày Đặt"",
                    COUNT(dp.MaDatPhong) AS ""Lượt Đặt"",
                    SUM(CASE WHEN dp.TrangThai = 'Đã hủy' THEN 1 ELSE 0 END) AS ""Lượt Hủy""
                FROM DatPhong dp
                WHERE CAST(dp.NgayTao AS DATE) BETWEEN @TuNgay AND @DenNgay
                GROUP BY TO_CHAR(dp.NgayTao, 'DD/MM/YYYY'), CAST(dp.NgayTao AS DATE)
                ORDER BY CAST(dp.NgayTao AS DATE) DESC";

            SqlParameter[] pars = {
                new SqlParameter("@TuNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = tuNgay.Date },
                new SqlParameter("@DenNgay", NpgsqlTypes.NpgsqlDbType.Date) { Value = denNgay.Date }
            };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        // 6. Top khách hàng chi tiêu nhiều
        public DataTable LayThongKeKhachHang()
        {
            string sql = @"
                SELECT 
                    MaKHHienThi AS ""Mã KH"",
                    HoTen AS ""Tên Khách Hàng"",
                    SoDienThoai AS ""Điện Thoại"",
                    SoLanDatPhong AS ""Số Lần Thuê"",
                    TongChiTieu AS ""Tổng Chi Tiêu"",
                    HangThanhVien AS ""Hạng VIP""
                FROM vw_KhaiThacKhachHangVIP
                LIMIT 5";

            return DatabaseHelper.ExecuteQuery(sql);
        }

        // Công suất phòng chi tiết đầy đủ cột để xuất Excel
        public DataTable LayCongSuatPhongXuatExcel()
        {
            string sql = @"
                SELECT 
                    TenLoai AS ""Hạng Phòng"",
                    GiaMotDem AS ""Đơn Giá Niêm Yết"",
                    TongSoPhong AS ""Tổng Số Phòng"",
                    SoPhongDangCoKhach AS ""Đang Có Khách"",
                    SoPhongSanSangDonKhach AS ""Sẵn Sàng Đón Khách"",
                    SoPhongBaoTri AS ""Đang Bảo Trì"",
                    ROUND(TyLeLapDayPhanTram::NUMERIC, 1)::TEXT || ' %' AS ""Tỷ Lệ Lấp Đầy""
                FROM vw_KhaiThacCongSuatLoaiPhong";

            return DatabaseHelper.ExecuteQuery(sql);
        }

        // Danh sách toàn bộ khách hàng & phân hạng VIP để xuất Excel
        public DataTable LayKhachHangVipXuatExcel()
        {
            string sql = @"
                SELECT 
                    MaKHHienThi AS ""Mã KH"",
                    HoTen AS ""Họ và Tên Khách Hàng"",
                    SoDienThoai AS ""Số Điện Thoại"",
                    QuocTich AS ""Quốc Tịch"",
                    SoLanDatPhong AS ""Số Lần Lưu Trú"",
                    COALESCE(TO_CHAR(LanDatPhongGanNhat, 'DD/MM/YYYY'), '---') AS ""Lưu Trú Gần Nhất"",
                    TongChiTieu AS ""Tổng Chi Tiêu"",
                    HangThanhVien AS ""Hạng Thành Viên""
                FROM vw_KhaiThacKhachHangVIP";

            return DatabaseHelper.ExecuteQuery(sql);
        }
    }
}
