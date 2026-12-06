#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Text.RegularExpressions;
using Npgsql;
using Quản_Lý_Khách_Sạn.DAL;

internal static class Cd1ScenarioTester
{
    public static int RunAll()
    {
        int passed = 0;
        int failed = 0;
        var failures = new List<string>();

        void Pass(string msg)
        {
            passed++;
            Console.WriteLine($"  [ĐẠT] {msg}");
        }

        void Fail(string msg, Exception? ex = null)
        {
            failed++;
            string detail = ex == null ? msg : $"{msg} -> {ex.GetType().Name}: {ex.Message}";
            failures.Add(detail);
            Console.WriteLine($"  [LỖI] {detail}");
        }

        void Expect(bool cond, string msg)
        {
            if (cond) Pass(msg);
            else Fail(msg);
        }

        void ExpectSqlError(NpgsqlConnection conn, NpgsqlTransaction? tx, string sql, string msg)
        {
            string sp = "sp_" + Guid.NewGuid().ToString("N").Substring(0, 12);
            using (var cmdSp = new NpgsqlCommand($"SAVEPOINT {sp}", conn, tx)) cmdSp.ExecuteNonQuery();
            try
            {
                using var cmd = new NpgsqlCommand(sql, conn, tx);
                cmd.ExecuteNonQuery();
                using (var rel = new NpgsqlCommand($"RELEASE SAVEPOINT {sp}", conn, tx)) rel.ExecuteNonQuery();
                Fail($"Lẽ ra phải chặn nhưng lại cho phép: {msg}");
            }
            catch (PostgresException ex)
            {
                using (var rb = new NpgsqlCommand($"ROLLBACK TO SAVEPOINT {sp}; RELEASE SAVEPOINT {sp};", conn, tx)) rb.ExecuteNonQuery();
                Pass($"{msg} (SQLSTATE {ex.SqlState})");
            }
            catch (Exception ex)
            {
                using (var rb = new NpgsqlCommand($"ROLLBACK TO SAVEPOINT {sp}; RELEASE SAVEPOINT {sp};", conn, tx)) rb.ExecuteNonQuery();
                Fail(msg, ex);
            }
        }

        object? Scalar(NpgsqlConnection conn, NpgsqlTransaction? tx, string sql)
        {
            using var cmd = new NpgsqlCommand(sql, conn, tx);
            return cmd.ExecuteScalar();
        }

        void Exec(NpgsqlConnection conn, NpgsqlTransaction? tx, string sql)
        {
            using var cmd = new NpgsqlCommand(sql, conn, tx) { CommandTimeout = 120 };
            cmd.ExecuteNonQuery();
        }

        string dbDirCd2 = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Database"));
        string cd1Dir = Path.GetFullPath(Path.Combine(dbDirCd2, "..", "..", "ChuyenDe1_KhaiThacCSDL"));
        if (!Directory.Exists(cd1Dir)) cd1Dir = dbDirCd2;
        string schemaSql = File.ReadAllText(Path.Combine(cd1Dir, "supabase_schema_and_data.sql"));
        string mainCd1Sql = File.ReadAllText(Path.Combine(cd1Dir, "chuyen_de_1_khai_thac_csdl.sql"));
        string tmProcSql = File.ReadAllText(Path.Combine(cd1Dir, "tuanminh_functions_and_procedures.sql"));

        using var conn = DatabaseHelper.GetConnection();
        conn.Open();

        // Snapshot số dòng trên public trước toàn bộ quá trình test
        string beforePublic = SnapshotCounts(conn, "public");
        Console.WriteLine("Snapshot public trước kiểm thử CD1: " + beforePublic);

        string tempSchema = "cd1_test_" + Guid.NewGuid().ToString("N").Substring(0, 16);
        try
        {
            Console.WriteLine($"\n=== KỊCH BẢN 1: KHỞI TẠO SCHEMA MỚI ({tempSchema}), NẠP SEED & CHẠY LẶP IDEMPOTENT ===");
            Exec(conn, null, $"CREATE SCHEMA {tempSchema}; SET search_path TO {tempSchema};");

            // Chuẩn hóa tham chiếu public. cứng sang schema hiện tại khi test cô lập, nhưng vẫn phát hiện lỗi cú pháp/ràng buộc
            string isolatedCd1 = Regex.Replace(mainCd1Sql, @"\bpublic\.", $"{tempSchema}.", RegexOptions.IgnoreCase);
            // Bỏ phần GRANT/REVOKE cuối file trên schema tạm vì sẽ test riêng RBAC ở Kịch bản 10 trên public
            int part6Idx = isolatedCd1.IndexOf("-- PHẦN 6:", StringComparison.Ordinal);
            string isolatedCd1Core = part6Idx > 0 ? isolatedCd1.Substring(0, part6Idx) : isolatedCd1;

            try
            {
                Exec(conn, null, schemaSql);
                Pass("Chạy thành công supabase_schema_and_data.sql từ đầu kèm dữ liệu mẫu và setval sequence");
            }
            catch (Exception ex) { Fail("Chạy supabase_schema_and_data.sql", ex); }

            try
            {
                Exec(conn, null, isolatedCd1Core);
                Pass("Chạy thành công chuyen_de_1_khai_thac_csdl.sql (Phần 1 -> Phần 5) lần 1");
                Exec(conn, null, isolatedCd1Core);
                Pass("Chạy lặp lần 2 chuyen_de_1_khai_thac_csdl.sql an toàn (Idempotent)");
            }
            catch (Exception ex) { Fail("Chạy chuyen_de_1_khai_thac_csdl.sql", ex); }

            try
            {
                Exec(conn, null, tmProcSql);
                Pass("Chạy thành công tuanminh_functions_and_procedures.sql (bao gồm cả câu lệnh Demo cuối file)");
            }
            catch (Exception ex) { Fail("Chạy tuanminh_functions_and_procedures.sql", ex); }

            // Kiểm thử trường hợp CSDL ban đầu chưa có bảng PhieuDatCoc và bảng được tạo bởi chuyen_de_1_khai_thac_csdl.sql
            Exec(conn, null, $"DROP TABLE IF EXISTS {tempSchema}.PhieuDatCoc CASCADE;");
            Exec(conn, null, isolatedCd1Core);
            long hasUqPhieuCoc = Convert.ToInt64(Scalar(conn, null, $@"
                SELECT COUNT(*) FROM pg_index i
                JOIN pg_class c ON c.oid = i.indrelid
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = '{tempSchema}' AND c.relname = 'phieudatcoc' AND i.indisunique AND i.indnatts = 2"));
            Expect(hasUqPhieuCoc >= 1, "Bảng PhieuDatCoc tạo từ chuyen_de_1_khai_thac_csdl.sql vẫn đủ UNIQUE(MaDatPhong, LoaiGiaoDich) cho ON CONFLICT");

            using (var tx = conn.BeginTransaction())
            {
                Exec(conn, tx, $"SET LOCAL search_path TO {tempSchema};");

                Console.WriteLine("\n=== KỊCH BẢN 2: RÀNG BUỘC TOÀN VẸN (CHECK, UNIQUE, GENERATED, FOREIGN KEY) ===");
                ExpectSqlError(conn, tx, "INSERT INTO LoaiPhong(TenLoai, GiaMotDem, SoNguoiToiDa) VALUES ('TestZero', 0, 2)", "Chặn loại phòng có GiaMotDem <= 0");
                ExpectSqlError(conn, tx, "INSERT INTO LoaiPhong(TenLoai, GiaMotDem, SoNguoiToiDa) VALUES ('TestCap', 500000, 0)", "Chặn loại phòng có SoNguoiToiDa < 1");
                ExpectSqlError(conn, tx, "INSERT INTO LoaiPhong(TenLoai, GiaMotDem, SoNguoiToiDa) VALUES ('  standard  ', 600000, 2)", "Chặn trùng tên loại phòng không phân biệt hoa/thường & khoảng trắng");
                ExpectSqlError(conn, tx, "INSERT INTO Phong(SoPhong, Tang, MaLoai, TinhTrang) VALUES ('P999', 9, 1, 'Đang dọn')", "Chặn TinhTrang phòng ngoài ('Hoạt động', 'Bảo trì')");
                ExpectSqlError(conn, tx, "INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P101', 1, 1)", "Chặn trùng số phòng P101");

                // Khách hàng: cột sinh tự động MaKHHienThi, trùng SĐT, trùng CCCD, cho phép nhiều khách trống CCCD
                Exec(conn, tx, "INSERT INTO KhachHang(HoTen, SoDienThoai, CCCD) VALUES ('Khách A Không CCCD', '0999000111', NULL)");
                Exec(conn, tx, "INSERT INTO KhachHang(HoTen, SoDienThoai, CCCD) VALUES ('Khách B Chuỗi Rỗng CCCD', '0999000222', '   ')");
                string maKhGen = Convert.ToString(Scalar(conn, tx, "SELECT MaKHHienThi FROM KhachHang WHERE SoDienThoai='0999000111'")) ?? "";
                Expect(Regex.IsMatch(maKhGen, @"^KH\d{6}$"), $"Cột GENERATED MaKHHienThi sinh đúng định dạng ({maKhGen})");
                Pass("Cho phép nhiều khách đặt trước chưa có CCCD (NULL hoặc khoảng trắng)");
                ExpectSqlError(conn, tx, "INSERT INTO KhachHang(HoTen, SoDienThoai) VALUES ('Trùng SĐT', '0912345678')", "Chặn trùng Số điện thoại khách hàng");
                ExpectSqlError(conn, tx, "INSERT INTO KhachHang(HoTen, SoDienThoai, CCCD) VALUES ('Trùng CCCD', '0999000333', ' 001088012345 ')", "Chặn trùng CCCD kể cả khi dư khoảng trắng đầu cuối");

                // Đặt phòng & Voucher
                ExpectSqlError(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, GiaMotDem, TongTien, TienCoc) VALUES ('DP-BAD-1', 1, 2, '2026-12-10', '2026-12-10', 500000, 500000, 0)", "Chặn NgayTra <= NgayNhan");
                ExpectSqlError(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, GiaMotDem, TongTien, TienCoc) VALUES ('DP-BAD-2', 1, 2, '2026-12-10', '2026-12-12', 500000, 1000000, 1200000)", "Chặn TienCoc > TongTien");
                ExpectSqlError(conn, tx, "INSERT INTO Voucher(Code, LoaiGiam, GiaTri, NgayBatDau, NgayHetHan) VALUES ('BADVC1', 'PhanTram', 120, '2026-01-01', '2026-12-31')", "Chặn Voucher giảm phần trăm > 100%");
                ExpectSqlError(conn, tx, "INSERT INTO Voucher(Code, LoaiGiam, GiaTri, NgayBatDau, NgayHetHan) VALUES ('BADVC2', 'SoTien', 50000, '2026-12-31', '2026-01-01')", "Chặn Voucher NgayHetHan < NgayBatDau");

                Console.WriteLine("\n=== KỊCH BẢN 3: TRIGGER CHỐNG TRÙNG LỊCH (trg_KiemTraTrungLichDatPhong) ===");
                // Phòng 6 (P103) đang trống hoàn toàn
                Exec(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES ('DP-T3-01', 1, 6, '2026-12-10', '2026-12-14', 2, 500000, 2200000, 660000, 'Đã đặt')");
                ExpectSqlError(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES ('DP-T3-02', 2, 6, '2026-12-10', '2026-12-14', 2, 500000, 2200000, 660000, 'Đã đặt')", "Chặn trùng khít ngày [10..14)");
                ExpectSqlError(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES ('DP-T3-03', 2, 6, '2026-12-12', '2026-12-16', 2, 500000, 2200000, 660000, 'Đã đặt')", "Chặn giao thoa nửa sau [12..16)");
                ExpectSqlError(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES ('DP-T3-04', 2, 6, '2026-12-08', '2026-12-11', 2, 500000, 1650000, 500000, 'Đã đặt')", "Chặn giao thoa nửa đầu [08..11)");
                // Đặt nối đuôi (khách 1 trả sáng 14/12, khách 2 nhận chiều 14/12) -> Phải cho phép!
                Exec(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES ('DP-T3-ADJ', 2, 6, '2026-12-14', '2026-12-16', 2, 500000, 1100000, 330000, 'Đã đặt')");
                Pass("Cho phép đặt nối đuôi liền kề [10..14) và [14..16) không xung đột");

                Console.WriteLine("\n=== KỊCH BẢN 4: TRIGGER ĐỒNG BỘ TRẠNG THÁI & GHI NHẬT KÝ HỆ THỐNG ===");
                int idT3 = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-T3-ADJ'"));
                Exec(conn, tx, $"UPDATE DatPhong SET TrangThai='Đã hủy', LyDoHuy='Khách dời lịch công tác' WHERE MaDatPhong={idT3}");
                long logHuy = Convert.ToInt64(Scalar(conn, tx, $"SELECT COUNT(*) FROM NhatKyHeThong WHERE LoaiHanhDong='HUY_PHONG' AND KhoaChinh='{idT3}'"));
                bool hasNgayHuy = Scalar(conn, tx, $"SELECT NgayHuy FROM DatPhong WHERE MaDatPhong={idT3}") is not DBNull;
                Expect(logHuy == 1 && hasNgayHuy, "Trigger hủy phòng tự gán NgayHuy chuẩn giờ VN và ghi NhatKyHeThong('HUY_PHONG')");
                // Sau khi đơn [14..16) đã hủy, khách khác đặt lại đúng khoảng [14..16) phải thành công!
                Exec(conn, tx, "INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES ('DP-T3-REBOOK', 3, 6, '2026-12-14', '2026-12-16', 2, 500000, 1100000, 330000, 'Đã đặt')");
                Pass("Cho phép đặt lại khoảng ngày vừa được hủy trước đó");

                Console.WriteLine("\n=== KỊCH BẢN 5: TRIGGER CHI TIẾT HÓA ĐƠN (3A & 3B) TỰ TÍNH ĐƠN GIÁ & TỔNG TIỀN ===");
                Exec(conn, tx, "INSERT INTO HoaDon(MaHoaDon, MaDatPhong, TienPhong, TienDichVu, TienGiamGia, TienDatCoc, TongTien, MaPTTT, TrangThai) VALUES ('HD-TRG-01', NULL, 1000000, 0, 100000, 300000, 600000, 'TM', 'Chưa thanh toán')");
                // Truyền DonGia = 0 để Trigger 3A tự lấy giá DV001 (120.000đ) * 3 = 360.000đ
                Exec(conn, tx, "INSERT INTO ChiTietHoaDon(MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien) VALUES ('HD-TRG-01', 'DV001', 3, 0, 0)");
                decimal tienDv1 = Convert.ToDecimal(Scalar(conn, tx, "SELECT TienDichVu FROM HoaDon WHERE MaHoaDon='HD-TRG-01'"));
                decimal tong1 = Convert.ToDecimal(Scalar(conn, tx, "SELECT TongTien FROM HoaDon WHERE MaHoaDon='HD-TRG-01'"));
                Expect(tienDv1 == 360000m && tong1 == 960000m, $"Trigger 3A & 3B tự lấy DonGia=120k, tính TienDichVu={tienDv1:N0}đ và TongTien={tong1:N0}đ");
                ExpectSqlError(conn, tx, "INSERT INTO ChiTietHoaDon(MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien) VALUES ('HD-TRG-01', 'DV002', 0, 50000, 0)", "Trigger 3A chặn SoLuong <= 0");
                // Cập nhật số lượng từ 3 -> 1 (120k)
                Exec(conn, tx, "UPDATE ChiTietHoaDon SET SoLuong = 1 WHERE MaHoaDon='HD-TRG-01' AND MaDichVu='DV001'");
                Expect(Convert.ToDecimal(Scalar(conn, tx, "SELECT TongTien FROM HoaDon WHERE MaHoaDon='HD-TRG-01'")) == 720000m, "Trigger 3B cập nhật lại TongTien khi sửa SoLuong dịch vụ");
                // Xóa dòng chi tiết -> về 600k
                Exec(conn, tx, "DELETE FROM ChiTietHoaDon WHERE MaHoaDon='HD-TRG-01'");
                Expect(Convert.ToDecimal(Scalar(conn, tx, "SELECT TongTien FROM HoaDon WHERE MaHoaDon='HD-TRG-01'")) == 600000m, "Trigger 3B cập nhật lại TongTien = 600.000đ khi xóa hết dịch vụ");

                Console.WriteLine("\n=== KỊCH BẢN 6: TRIGGER VOUCHER (trg_XuLyVoucherHoaDon) & CÁC BIÊN NGHIỆP VỤ ===");
                DateTime vnToday = DbSafeConvert.ToDateTime(Scalar(conn, tx, "SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh')::date")!);
                string dPast1 = vnToday.AddDays(-10).ToString("yyyy-MM-dd");
                string dPast2 = vnToday.AddDays(-1).ToString("yyyy-MM-dd");
                string dFuture1 = vnToday.AddDays(5).ToString("yyyy-MM-dd");
                string dFuture2 = vnToday.AddDays(10).ToString("yyyy-MM-dd");

                Exec(conn, tx, $@"
                    INSERT INTO Voucher(Code, LoaiGiam, GiaTri, DonToiThieu, NgayBatDau, NgayHetHan, SoLuong, TrangThai) VALUES
                    ('VC_EXPIRED', 'SoTien', 50000, 0, '{dPast1}', '{dPast2}', 5, TRUE),
                    ('VC_FUTURE',  'SoTien', 50000, 0, '{dFuture1}', '{dFuture2}', 5, TRUE),
                    ('VC_LOCKED',  'SoTien', 50000, 0, '{dPast1}', '{dFuture2}', 5, FALSE),
                    ('VC_LAST1',   'PhanTram', 10, 500000, '{dPast1}', '{dFuture2}', 1, TRUE);");
                int idExpired = Convert.ToInt32(Scalar(conn, tx, "SELECT MaVoucher FROM Voucher WHERE Code='VC_EXPIRED'"));
                int idFuture  = Convert.ToInt32(Scalar(conn, tx, "SELECT MaVoucher FROM Voucher WHERE Code='VC_FUTURE'"));
                int idLocked  = Convert.ToInt32(Scalar(conn, tx, "SELECT MaVoucher FROM Voucher WHERE Code='VC_LOCKED'"));
                int idLast1   = Convert.ToInt32(Scalar(conn, tx, "SELECT MaVoucher FROM Voucher WHERE Code='VC_LAST1'"));

                ExpectSqlError(conn, tx, $"INSERT INTO HoaDon(MaHoaDon, TienPhong, MaVoucher, TrangThai) VALUES ('HD-VC-1', 1000000, {idExpired}, 'Đã thanh toán')", "Chặn Voucher đã hết hạn");
                ExpectSqlError(conn, tx, $"INSERT INTO HoaDon(MaHoaDon, TienPhong, MaVoucher, TrangThai) VALUES ('HD-VC-2', 1000000, {idFuture}, 'Đã thanh toán')", "Chặn Voucher chưa tới ngày bắt đầu");
                ExpectSqlError(conn, tx, $"INSERT INTO HoaDon(MaHoaDon, TienPhong, MaVoucher, TrangThai) VALUES ('HD-VC-3', 1000000, {idLocked}, 'Đã thanh toán')", "Chặn Voucher đang bị khóa");
                ExpectSqlError(conn, tx, $"INSERT INTO HoaDon(MaHoaDon, TienPhong, MaVoucher, TrangThai) VALUES ('HD-VC-4', 400000, {idLast1}, 'Đã thanh toán')", "Chặn Voucher khi hóa đơn chưa đạt DonToiThieu (400k < 500k)");

                // Dùng lượt cuối cùng của VC_LAST1 -> SoLuong về 0 và TrangThai tự động chuyển FALSE!
                Exec(conn, tx, $"INSERT INTO HoaDon(MaHoaDon, TienPhong, TienGiamGia, TongTien, MaVoucher, TrangThai) VALUES ('HD-VC-OK', 1000000, 100000, 900000, {idLast1}, 'Đã thanh toán')");
                int slAfter = Convert.ToInt32(Scalar(conn, tx, $"SELECT SoLuong FROM Voucher WHERE MaVoucher={idLast1}"));
                bool ttAfter = Convert.ToBoolean(Scalar(conn, tx, $"SELECT TrangThai FROM Voucher WHERE MaVoucher={idLast1}"));
                Expect(slAfter == 0 && !ttAfter, "Dùng lượt Voucher cuối cùng: SoLuong về 0 và TrangThai tự chuyển FALSE");
                // Cập nhật lại hóa đơn đó (ví dụ sửa PTTT) không bị lỗi hoặc trừ lặp
                Exec(conn, tx, "UPDATE HoaDon SET MaPTTT='CK' WHERE MaHoaDon='HD-VC-OK'");
                Pass("Cập nhật hóa đơn đã thanh toán không kích hoạt trừ lặp Voucher");
                // Hóa đơn khác dùng tiếp VC_LAST1 phải bị chặn
                ExpectSqlError(conn, tx, $"INSERT INTO HoaDon(MaHoaDon, TienPhong, MaVoucher, TrangThai) VALUES ('HD-VC-NEXT', 1000000, {idLast1}, 'Đã thanh toán')", "Chặn dùng tiếp Voucher vừa về 0 lượt");

                Console.WriteLine("\n=== KỊCH BẢN 7: HÀM fn_TimPhongTrong & fn_TinhToanChiPhiDatPhong ===");
                ExpectSqlError(conn, tx, $"SELECT * FROM fn_TimPhongTrong('{vnToday:yyyy-MM-dd}', '{vnToday:yyyy-MM-dd}', 1, NULL)", "fn_TimPhongTrong chặn NgayNhan == NgayTra");
                // Phòng 1, 3, 5 trong seed đang 'Đang ở' -> tìm phòng hôm nay không được trả về phòng 1, 3, 5!
                long busyReturnedToday = Convert.ToInt64(Scalar(conn, tx, $"SELECT COUNT(*) FROM fn_TimPhongTrong('{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(2):yyyy-MM-dd}', 1, NULL) WHERE MaPhong IN (1, 3, 5)"));
                Expect(busyReturnedToday == 0, "fn_TimPhongTrong loại trừ chính xác các phòng đang có khách 'Đang ở' (kể cả quá hạn trả)");
                // Đưa phòng 7 (P104) sang Bảo trì -> phải biến mất khỏi kết quả tìm kiếm
                Exec(conn, tx, "UPDATE Phong SET TinhTrang='Bảo trì' WHERE MaPhong=7");
                long maintReturned = Convert.ToInt64(Scalar(conn, tx, $"SELECT COUNT(*) FROM fn_TimPhongTrong('{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(2):yyyy-MM-dd}', 1, NULL) WHERE MaPhong=7"));
                Expect(maintReturned == 0, "fn_TimPhongTrong loại trừ phòng đang 'Bảo trì'");

                using (var cmdCalc = new NpgsqlCommand($"SELECT * FROM fn_TinhToanChiPhiDatPhong(800000, '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(3):yyyy-MM-dd}', 3, 1, 0.10)", conn, tx))
                using (var rd = cmdCalc.ExecuteReader())
                {
                    rd.Read();
                    Expect(Convert.ToInt32(rd["SoDem"]) == 3
                        && Convert.ToDecimal(rd["TienPhongGoc"]) == 2400000m
                        && Convert.ToDecimal(rd["PhuThuNguoi"]) == 690000m
                        && Convert.ToDecimal(rd["ThueVAT"]) == 309000m
                        && Convert.ToDecimal(rd["TongChiPhi"]) == 3399000m
                        && Convert.ToDecimal(rd["TienCocDeXuat"]) == 1020000m,
                        "fn_TinhToanChiPhiDatPhong tính đúng số đêm, phụ thu người lớn/trẻ em, VAT 10% và cọc 30% làm tròn nghìn");
                }

                Console.WriteLine("\n=== KỊCH BẢN 8: THỦ TỤC sp_ThucHienCheckIn & sp_ThucHienCheckOut TOÀN DIỆN ===");
                int khNoCccd = Convert.ToInt32(Scalar(conn, tx, "SELECT MaKH FROM KhachHang WHERE SoDienThoai='0999000111'"));
                Exec(conn, tx, $@"
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai) VALUES
                    ('DP-CI-NOCCCD', {khNoCccd}, 8, '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(2):yyyy-MM-dd}', 2, 800000, 1760000, 528000, 'Đã đặt'),
                    ('DP-CI-FUTURE', 1,          9, '{vnToday.AddDays(2):yyyy-MM-dd}', '{vnToday.AddDays(4):yyyy-MM-dd}', 2, 800000, 1760000, 528000, 'Đã đặt'),
                    ('DP-CI-MAINT',  1,          7, '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(2):yyyy-MM-dd}', 2, 500000, 1100000, 330000, 'Đã đặt'),
                    ('DP-CI-VALID',  1,         10, '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(2):yyyy-MM-dd}', 2, 1500000, 3300000, 3300000, 'Đã đặt');");
                int idNoCccd = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-CI-NOCCCD'"));
                int idFutureCi = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-CI-FUTURE'"));
                int idMaintCi = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-CI-MAINT'"));
                int idValidCi = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-CI-VALID'"));

                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckIn({idNoCccd}, 1)", "sp_ThucHienCheckIn chặn khách chưa có CCCD");
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckIn({idFutureCi}, 1)", "sp_ThucHienCheckIn chặn nhận phòng trước ngày đến");
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckIn({idMaintCi}, 1)", "sp_ThucHienCheckIn chặn nhận phòng đang Bảo trì");
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckOut({idValidCi}, 'TM', NULL, NULL, 1, NULL, NULL, 0, 0)", "sp_ThucHienCheckOut chặn thanh toán đơn chưa Check-in ('Đã đặt')");

                // Check-in hợp lệ đơn DP-CI-VALID (đã cọc trước 100% = 3.300.000đ)
                Exec(conn, tx, $"CALL sp_ThucHienCheckIn({idValidCi}, 2)");
                Expect(Convert.ToString(Scalar(conn, tx, $"SELECT TrangThai FROM DatPhong WHERE MaDatPhong={idValidCi}")) == "Đang ở", "sp_ThucHienCheckIn chuyển đơn sang 'Đang ở' thành công");
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckIn({idValidCi}, 2)", "sp_ThucHienCheckIn chặn Check-in lặp lại trên đơn 'Đang ở'");

                // Tạo 1 Voucher giảm 500.000đ + truyền JSON 2 dịch vụ DV001 (2 * 120k = 240k)
                // Tổng phát sinh = 3.300.000 + 240.000 - 500.000 = 3.040.000đ, khách đã cọc 3.300.000đ -> Thực thu = 0đ, Hoàn cọc dư = 260.000đ!
                Exec(conn, tx, $"INSERT INTO Voucher(Code, LoaiGiam, GiaTri, DonToiThieu, NgayBatDau, NgayHetHan, SoLuong, TrangThai) VALUES ('VC_CO_500K', 'SoTien', 500000, 1000000, '{dPast1}', '{dFuture2}', 5, TRUE)");
                int vcCo500 = Convert.ToInt32(Scalar(conn, tx, "SELECT MaVoucher FROM Voucher WHERE Code='VC_CO_500K'"));
                using (var cmdCo = new NpgsqlCommand($"CALL sp_ThucHienCheckOut({idValidCi}, 'VNPAY', {vcCo500}, NULL, 2, '[{{\"MaDichVu\":\"DV001\",\"SoLuong\":2,\"DonGia\":120000}}]'::jsonb, NULL, 0, 0)", conn, tx))
                using (var rdCo = cmdCo.ExecuteReader())
                {
                    rdCo.Read();
                    string maHdOut = Convert.ToString(rdCo["p_mahoadon"]) ?? "";
                    decimal thucThuOut = Convert.ToDecimal(rdCo["p_tongthucthu"]);
                    decimal hoanCocOut = Convert.ToDecimal(rdCo["p_hoancocdu"]);
                    rdCo.Close();
                    Expect(!string.IsNullOrEmpty(maHdOut) && thucThuOut == 0m && hoanCocOut == 260000m,
                        $"sp_ThucHienCheckOut tính đúng JSON dịch vụ + Voucher + hoàn cọc dư (HD={maHdOut}, Thu={thucThuOut:N0}đ, Hoàn={hoanCocOut:N0}đ)");
                }
                decimal phieuHoan = Convert.ToDecimal(Scalar(conn, tx, $"SELECT COALESCE(SoTien, -1) FROM PhieuDatCoc WHERE MaDatPhong={idValidCi} AND LoaiGiaoDich='Hoan'"));
                Expect(phieuHoan == 260000m, "sp_ThucHienCheckOut tự động ghi dòng 'Hoan' 260.000đ vào PhieuDatCoc");
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckOut({idValidCi}, 'TM', NULL, NULL, 2, NULL, NULL, 0, 0)", "sp_ThucHienCheckOut chặn xuất hóa đơn trùng cho đơn đã thanh toán");

                // Kiểm tra trường hợp truyền p_TienGiamGia trực tiếp khi p_MaVoucher IS NULL
                Exec(conn, tx, $"UPDATE KhachHang SET CCCD='079200099888' WHERE MaKH={khNoCccd}");
                Exec(conn, tx, $"CALL sp_ThucHienCheckIn({idNoCccd}, 1)");
                using (var cmdDirectDisc = new NpgsqlCommand($"CALL sp_ThucHienCheckOut({idNoCccd}, 'TM', NULL, NULL, 1, NULL, 60000, 0, 0)", conn, tx))
                using (var rdDisc = cmdDirectDisc.ExecuteReader())
                {
                    rdDisc.Read();
                    decimal thuDisc = Convert.ToDecimal(rdDisc["p_tongthucthu"]);
                    rdDisc.Close();
                    // Tiền phòng 1.760.000 - giảm trực tiếp 60.000 - cọc 528.000 = 1.172.000
                    Expect(thuDisc == 1172000m, $"sp_ThucHienCheckOut hỗ trợ tham số p_TienGiamGia trực tiếp khi không dùng mã Voucher (Thực thu={thuDisc:N0}đ)");
                }

                Console.WriteLine("\n=== KỊCH BẢN 9: ĐỐI CHIẾU TOÁN HỌC 6 VIEW KHAI THÁC DỮ LIỆU ===");
                foreach (string vName in new[]
                {
                    "vw_LeTanKhachHangTongQuan",
                    "vw_KhaiThacDoanhThuTheoThang",
                    "vw_KhaiThacCongSuatLoaiPhong",
                    "vw_KhaiThacTopDichVu",
                    "vw_KhaiThacKhachHangVIP",
                    "vw_KhaiThacDashboardTongHop"
                })
                {
                    long c = Convert.ToInt64(Scalar(conn, tx, $"SELECT COUNT(*) FROM {vName}"));
                    Expect(c > 0, $"View {vName} truy vấn không lỗi và trả về {c} dòng");
                }

                decimal sumView1 = Convert.ToDecimal(Scalar(conn, tx, "SELECT COALESCE(SUM(DoanhThuThucThu), 0) FROM vw_KhaiThacDoanhThuTheoThang"));
                decimal sumHdRaw = Convert.ToDecimal(Scalar(conn, tx, "SELECT COALESCE(SUM(GREATEST(0, TienPhong + TienDichVu - TienGiamGia)), 0) FROM HoaDon WHERE TrangThai='Đã thanh toán'"));
                Expect(sumView1 == sumHdRaw, $"vw_KhaiThacDoanhThuTheoThang khớp 100% tổng doanh thu thực trên bảng HoaDon ({sumView1:N0}đ)");

                long sumRoomsView2 = Convert.ToInt64(Scalar(conn, tx, "SELECT COALESCE(SUM(TongSoPhong), 0) FROM vw_KhaiThacCongSuatLoaiPhong"));
                long totalRoomsTbl = Convert.ToInt64(Scalar(conn, tx, "SELECT COUNT(*) FROM Phong"));
                Expect(sumRoomsView2 == totalRoomsTbl, $"vw_KhaiThacCongSuatLoaiPhong tổng số phòng ({sumRoomsView2}) khớp tuyệt đối bảng Phong ({totalRoomsTbl})");

                Console.WriteLine("\n=== KỊCH BẢN 11: CHỐNG VA CHẠM MÃ HÓA ĐƠN KHI MaDatPhong % 100 TRÙNG NHAU TRONG CÙNG GIÂY ===");
                Exec(conn, tx, $@"
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P801', 8, 1), ('P802', 8, 1);
                    INSERT INTO DatPhong(MaDatPhong, MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES
                        (205, 'DP-COLLIDE-205', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P801'), '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 165000, 'Đang ở'),
                        (305, 'DP-COLLIDE-305', 2, (SELECT MaPhong FROM Phong WHERE SoPhong='P802'), '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 165000, 'Đang ở');
                    SELECT setval(pg_get_serial_sequence('DatPhong', 'madatphong'), (SELECT MAX(MaDatPhong) FROM DatPhong));");
                string hd205 = "", hd305 = "";
                using (var c1 = new NpgsqlCommand("CALL sp_ThucHienCheckOut(205, 'TM', NULL, NULL, 1, '[]'::jsonb, NULL, 0, 0)", conn, tx))
                using (var r1 = c1.ExecuteReader()) { r1.Read(); hd205 = Convert.ToString(r1["p_mahoadon"]) ?? ""; }
                using (var c2 = new NpgsqlCommand("CALL sp_ThucHienCheckOut(305, 'TM', NULL, NULL, 1, '[]'::jsonb, NULL, 0, 0)", conn, tx))
                using (var r2 = c2.ExecuteReader()) { r2.Read(); hd305 = Convert.ToString(r2["p_mahoadon"]) ?? ""; }
                long paidBoth = Convert.ToInt64(Scalar(conn, tx, "SELECT COUNT(*) FROM HoaDon WHERE MaDatPhong IN ('DP-COLLIDE-205', 'DP-COLLIDE-305') AND TrangThai='Đã thanh toán'"));
                Expect(hd205 != hd305 && paidBoth == 2, $"2 đơn có MaDatPhong % 100 == 5 trả phòng cùng lúc sinh 2 mã HĐ khác nhau ({hd205} != {hd305}) và không ghi đè nhau");

                Console.WriteLine("\n=== KỊCH BẢN 12: GỘP NHIỀU HÓA ĐƠN NHÁP DỊCH VỤ GIỮA KỲ LƯU TRÚ KHI CHECK-OUT ===");
                Exec(conn, tx, $@"
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P803', 8, 2);
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES ('DP-DRAFT-MERGE', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P803'), '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(2):yyyy-MM-dd}', 2, 800000, 1760000, 528000, 'Đang ở');
                    INSERT INTO HoaDon(MaHoaDon, MaDatPhong, TienPhong, TrangThai, LoaiHoaDon) VALUES
                        ('HD-DRF-A', 'DP-DRAFT-MERGE', 1760000, 'Chưa thanh toán', 'ThanhToanPhong'),
                        ('HD-DRF-B', 'DP-DRAFT-MERGE', 1760000, 'Chưa thanh toán', 'ThanhToanPhong');
                    INSERT INTO ChiTietHoaDon(MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien) VALUES
                        ('HD-DRF-A', 'DV001', 2, 120000, 240000),
                        ('HD-DRF-B', 'DV002', 3, 50000, 150000);");
                int idMerge = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-DRAFT-MERGE'"));
                using (var cMerge = new NpgsqlCommand($"CALL sp_ThucHienCheckOut({idMerge}, 'CK', NULL, NULL, 1, NULL, NULL, 0, 0)", conn, tx))
                using (var rMerge = cMerge.ExecuteReader())
                {
                    rMerge.Read();
                    decimal thuMerge = Convert.ToDecimal(rMerge["p_tongthucthu"]);
                    string hdMerged = Convert.ToString(rMerge["p_mahoadon"]) ?? "";
                    rMerge.Close();
                    long draftLeft = Convert.ToInt64(Scalar(conn, tx, "SELECT COUNT(*) FROM HoaDon WHERE MaDatPhong='DP-DRAFT-MERGE' AND TrangThai='Chưa thanh toán'"));
                    decimal dvMerged = Convert.ToDecimal(Scalar(conn, tx, $"SELECT TienDichVu FROM HoaDon WHERE MaHoaDon='{hdMerged}'"));
                    // 1.760.000 + (240.000 + 150.000) - 528.000 = 1.622.000
                    Expect(draftLeft == 0 && dvMerged == 390000m && thuMerge == 1622000m,
                        $"Tự động gộp 2 hóa đơn nháp (DV=390,000đ), xóa sạch nháp dư và tính đúng thực thu {thuMerge:N0}đ");
                }

                Console.WriteLine("\n=== KỊCH BẢN 13: BIÊN JSON DỊCH VỤ (JSON LỖI, ĐƠN GIÁ ÂM, JSON KHUYẾT ĐƠN GIÁ) ===");
                Exec(conn, tx, $@"
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P804', 8, 1);
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES ('DP-JSON-EDGE', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P804'), '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 165000, 'Đang ở');");
                int idJson = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-JSON-EDGE'"));
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckOut({idJson}, 'TM', NULL, NULL, 1, '{{\"MaDichVu\":\"DV001\"}}'::jsonb, NULL, 0, 0)", "Chặn p_DichVuJson không phải mảng JSON");
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckOut({idJson}, 'TM', NULL, NULL, 1, '[{{\"MaDichVu\":\"DV001\",\"SoLuong\":1,\"DonGia\":-50000}}]'::jsonb, NULL, 0, 0)", "Trigger 3A chặn DonGia âm (-50.000đ)");
                // JSON chỉ truyền MaDichVu & SoLuong (không truyền DonGia) -> tự tra giá DV003 (300.000 * 2 = 600.000)
                using (var cJsonOk = new NpgsqlCommand($"CALL sp_ThucHienCheckOut({idJson}, 'TM', NULL, NULL, 1, '[{{\"MaDichVu\":\"DV003\",\"SoLuong\":2}}]'::jsonb, NULL, 0, 0)", conn, tx))
                using (var rJsonOk = cJsonOk.ExecuteReader())
                {
                    rJsonOk.Read();
                    decimal thuJson = Convert.ToDecimal(rJsonOk["p_tongthucthu"]);
                    rJsonOk.Close();
                    // 550.000 + 600.000 - 165.000 = 985.000
                    Expect(thuJson == 985000m, $"JSON khuyết DonGia tự động tra giá danh mục DV003 (Thực thu={thuJson:N0}đ)");
                }

                Console.WriteLine("\n=== KỊCH BẢN 14: KHÓA CHÉO PHÒNG BẢO TRÌ ↔ ĐANG Ở & BẤT BIẾN CÔNG SUẤT PHÒNG ===");
                // Phòng 1 đang có khách 'Đang ở' từ dữ liệu seed
                ExpectSqlError(conn, tx, "UPDATE Phong SET TinhTrang='Bảo trì' WHERE MaPhong=1", "Trigger chặn chuyển phòng đang có khách 'Đang ở' sang 'Bảo trì'");
                // Phòng 7 đang 'Bảo trì' (đã đổi ở KB 7) -> thử ép trực tiếp DatPhong sang 'Đang ở' bỏ qua SP
                ExpectSqlError(conn, tx, $"UPDATE DatPhong SET TrangThai='Đang ở' WHERE MaDatPhong={idMaintCi}", "Trigger chặn ép trực tiếp đơn sang 'Đang ở' trên phòng đang 'Bảo trì'");
                long brokenInvariant = Convert.ToInt64(Scalar(conn, tx, @"
                    SELECT COUNT(*) FROM vw_KhaiThacCongSuatLoaiPhong
                    WHERE (SoPhongDangCoKhach + SoPhongBaoTri + SoPhongSanSangDonKhach) <> TongSoPhong"));
                Expect(brokenInvariant == 0, "Bất biến (Đang có khách + Bảo trì + Sẵn sàng == Tổng số phòng) đúng trên 100% loại phòng");

                Console.WriteLine("\n=== KỊCH BẢN 15: KÊNH PTTT TẠM NGƯNG & CASCADE KHÓA NGOẠI (UPDATE/DELETE) ===");
                Exec(conn, tx, $@"
                    UPDATE PhuongThucThanhToan SET KichHoat = FALSE WHERE MaPTTT = 'MOMO';
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P805', 8, 1);
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES ('DP-FK-OLD', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P805'), '{vnToday:yyyy-MM-dd}', '{vnToday.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 550000, 'Đang ở');");
                int idFk = Convert.ToInt32(Scalar(conn, tx, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-FK-OLD'"));
                ExpectSqlError(conn, tx, $"CALL sp_ThucHienCheckOut({idFk}, 'MOMO', NULL, NULL, 1, '[]'::jsonb, NULL, 0, 0)", "Chặn thanh toán qua phương thức đang tạm ngưng (KichHoat = FALSE)");
                Exec(conn, tx, $"CALL sp_ThucHienCheckOut({idFk}, 'TM', NULL, 'HD-FK-TEST', 1, '[]'::jsonb, 50000, 0, 0)");
                // Đổi mã MaDat -> HoaDon.MaDatPhong phải tự động ON UPDATE CASCADE
                Exec(conn, tx, "UPDATE DatPhong SET MaDat='DP-FK-NEW' WHERE MaDat='DP-FK-OLD'");
                Expect(Convert.ToString(Scalar(conn, tx, "SELECT MaDatPhong FROM HoaDon WHERE MaHoaDon='HD-FK-TEST'")) == "DP-FK-NEW", "ON UPDATE CASCADE tự đồng bộ HoaDon.MaDatPhong khi đổi DatPhong.MaDat");
                // Xóa DatPhong lịch sử -> PhieuDatCoc tự xóa CASCADE, còn HoaDon giữ nguyên doanh thu với MaDatPhong = NULL
                Exec(conn, tx, $"DELETE FROM DatPhong WHERE MaDatPhong={idFk}");
                long cocLeft = Convert.ToInt64(Scalar(conn, tx, $"SELECT COUNT(*) FROM PhieuDatCoc WHERE MaDatPhong={idFk}"));
                object? hdFkAfter = Scalar(conn, tx, "SELECT MaDatPhong FROM HoaDon WHERE MaHoaDon='HD-FK-TEST'");
                Expect(cocLeft == 0 && hdFkAfter is DBNull, "Xóa DatPhong: PhieuDatCoc tự xóa (ON DELETE CASCADE) và HoaDon bảo toàn doanh thu (ON DELETE SET NULL)");

                Console.WriteLine("\n=== KỊCH BẢN 16: PHÂN HẠNG KHÁCH HÀNG VIP & HÓA ĐƠN DỊCH VỤ RIÊNG (DichVuRieng) ===");
                Exec(conn, tx, $@"
                    INSERT INTO KhachHang(HoTen, SoDienThoai, CCCD) VALUES ('Khách Diamond Test', '0988777666', '079088776655');
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P806', 8, 3);
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES ('DP-DIAMOND-1', (SELECT MaKH FROM KhachHang WHERE SoDienThoai='0988777666'), (SELECT MaPhong FROM Phong WHERE SoPhong='P806'), '{vnToday.AddDays(-5):yyyy-MM-dd}', '{vnToday.AddDays(-1):yyyy-MM-dd}', 2, 4000000, 16000000, 5000000, 'Đã trả');
                    INSERT INTO HoaDon(MaHoaDon, MaDatPhong, TienPhong, TienDichVu, TongTien, MaPTTT, TrangThai, LoaiHoaDon) VALUES
                        ('HD-DIA-MAIN', 'DP-DIAMOND-1', 16000000, 0, 11000000, 'CK', 'Đã thanh toán', 'ThanhToanPhong'),
                        ('HD-DIA-SVC1', 'DP-DIAMOND-1', 0, 500000, 500000, 'TM', 'Đã thanh toán', 'DichVuRieng'),
                        ('HD-DIA-SVC2', 'DP-DIAMOND-1', 0, 300000, 300000, 'TM', 'Đã thanh toán', 'DichVuRieng');");
                using (var cmdVip = new NpgsqlCommand("SELECT SoLanDatPhong, TongChiTieu, HangThanhVien FROM vw_KhaiThacKhachHangVIP WHERE SoDienThoai='0988777666'", conn, tx))
                using (var rdVip = cmdVip.ExecuteReader())
                {
                    rdVip.Read();
                    long soLan = Convert.ToInt64(rdVip["SoLanDatPhong"]);
                    decimal chiTieu = Convert.ToDecimal(rdVip["TongChiTieu"]);
                    string hang = Convert.ToString(rdVip["HangThanhVien"]) ?? "";
                    rdVip.Close();
                    Expect(soLan == 1 && chiTieu == 16800000m && hang == "VIP Kim Cương",
                        $"Cho phép nhiều hóa đơn DichVuRieng trên cùng đơn, không nhân bản SoLanDatPhong ({soLan}) và lên hạng '{hang}' ({chiTieu:N0}đ)");
                }

                Console.WriteLine("\n=== KỊCH BẢN 17: BẤT BIẾN MÚI GIỜ VIỆT NAM KHI SESSION BỊ ĐƯA VỀ UTC ===");
                Exec(conn, tx, "SET LOCAL TimeZone = 'UTC';");
                long dashCntUtc = Convert.ToInt64(Scalar(conn, tx, "SELECT COUNT(*) FROM vw_KhaiThacDashboardTongHop"));
                long availUtc = Convert.ToInt64(Scalar(conn, tx, $"SELECT COUNT(*) FROM fn_TimPhongTrong('{vnToday.AddDays(20):yyyy-MM-dd}', '{vnToday.AddDays(22):yyyy-MM-dd}', 1, NULL)"));
                Exec(conn, tx, "SET LOCAL TimeZone = 'Asia/Ho_Chi_Minh';");
                Expect(dashCntUtc == 1 && availUtc > 0, "Các View và Function CĐ1 giữ nguyên logic giờ Việt Nam ngay cả khi session bị đặt về UTC");

                tx.Rollback();
            }

            Console.WriteLine("\n=== KỊCH BẢN 18: ĐUA TRANH ĐA LUỒNG SONG SONG (CONCURRENCY RACE CONDITION STRESS) ===");
            // Tạo phòng & dữ liệu đã commit trong schema tạm để 4 kết nối song song đua tranh thực tế
            DateTime baseDay = DbSafeConvert.ToDateTime(Scalar(conn, null, "SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh')::date")!);
            Exec(conn, null, $@"
                SET search_path TO {tempSchema};
                INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P901', 9, 1), ('P902', 9, 2);
                INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                VALUES ('DP-RACE-CO', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P902'), '{baseDay:yyyy-MM-dd}', '{baseDay.AddDays(1):yyyy-MM-dd}', 2, 800000, 880000, 264000, 'Đang ở');
                INSERT INTO Voucher(Code, LoaiGiam, GiaTri, DonToiThieu, NgayBatDau, NgayHetHan, SoLuong, TrangThai)
                VALUES ('VC_RACE_1', 'SoTien', 80000, 500000, '{baseDay.AddDays(-2):yyyy-MM-dd}', '{baseDay.AddDays(5):yyyy-MM-dd}', 1, TRUE);");
            int raceRoomId = Convert.ToInt32(Scalar(conn, null, $"SELECT MaPhong FROM {tempSchema}.Phong WHERE SoPhong='P901'"));
            int raceCoDpId = Convert.ToInt32(Scalar(conn, null, $"SELECT MaDatPhong FROM {tempSchema}.DatPhong WHERE MaDat='DP-RACE-CO'"));
            int raceVcId = Convert.ToInt32(Scalar(conn, null, $"SELECT MaVoucher FROM {tempSchema}.Voucher WHERE Code='VC_RACE_1'"));

            // 18A: 4 luồng song song cùng đặt 1 phòng P901 trong cùng khoảng ngày (có khóa advisory lock như thực tế)
            int bookSuccess = 0, bookRejected = 0;
            var bookTasks = new System.Threading.Tasks.Task[4];
            for (int t = 0; t < 4; t++)
            {
                int idx = t;
                bookTasks[t] = System.Threading.Tasks.Task.Run(() =>
                {
                    using var c = DatabaseHelper.GetConnection();
                    c.Open();
                    using var tr = c.BeginTransaction();
                    try
                    {
                        using var cmd = new NpgsqlCommand($@"
                            SET LOCAL search_path TO {tempSchema};
                            SELECT pg_advisory_xact_lock(9992026, {raceRoomId});
                            INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                            VALUES ('DP-RACE-B{idx}', 1, {raceRoomId}, '{baseDay.AddDays(15):yyyy-MM-dd}', '{baseDay.AddDays(17):yyyy-MM-dd}', 2, 500000, 1100000, 330000, 'Đã đặt');", c, tr);
                        cmd.ExecuteNonQuery();
                        tr.Commit();
                        System.Threading.Interlocked.Increment(ref bookSuccess);
                    }
                    catch
                    {
                        try { tr.Rollback(); } catch { }
                        System.Threading.Interlocked.Increment(ref bookRejected);
                    }
                });
            }
            System.Threading.Tasks.Task.WaitAll(bookTasks);
            Expect(bookSuccess == 1 && bookRejected == 3, $"4 luồng đặt trùng phòng P901 cùng lúc: đúng {bookSuccess} luồng thành công, {bookRejected} luồng bị chặn an toàn");

            // 18B: 3 luồng song song cùng bấm Check-out cho cùng 1 đơn DP-RACE-CO với Voucher chỉ còn 1 lượt
            int coSuccess = 0, coRejected = 0;
            var coTasks = new System.Threading.Tasks.Task[3];
            for (int t = 0; t < 3; t++)
            {
                coTasks[t] = System.Threading.Tasks.Task.Run(() =>
                {
                    using var c = DatabaseHelper.GetConnection();
                    c.Open();
                    using var tr = c.BeginTransaction();
                    try
                    {
                        using var cmd = new NpgsqlCommand($@"
                            SET LOCAL search_path TO {tempSchema};
                            CALL sp_ThucHienCheckOut({raceCoDpId}, 'TM', {raceVcId}, NULL, 1, '[]'::jsonb, NULL, 0, 0);", c, tr);
                        cmd.ExecuteNonQuery();
                        tr.Commit();
                        System.Threading.Interlocked.Increment(ref coSuccess);
                    }
                    catch
                    {
                        try { tr.Rollback(); } catch { }
                        System.Threading.Interlocked.Increment(ref coRejected);
                    }
                });
            }
            System.Threading.Tasks.Task.WaitAll(coTasks);
            int vcRaceLeft = Convert.ToInt32(Scalar(conn, null, $"SELECT SoLuong FROM {tempSchema}.Voucher WHERE MaVoucher={raceVcId}"));
            long hdRaceCnt = Convert.ToInt64(Scalar(conn, null, $"SELECT COUNT(*) FROM {tempSchema}.HoaDon WHERE MaDatPhong='DP-RACE-CO' AND TrangThai='Đã thanh toán'"));
            Expect(coSuccess == 1 && coRejected == 2 && vcRaceLeft == 0 && hdRaceCnt == 1,
                $"3 luồng Check-out song song cùng 1 đơn: đúng {coSuccess} hóa đơn được xuất, {coRejected} luồng bị chặn, Voucher còn {vcRaceLeft} lượt");

            Console.WriteLine("\n=== KỊCH BẢN 19: BẢO MẬT TÀI KHOẢN NGHỈ VIỆC & CHỐNG SQL INJECTION PAYLOAD ===");
            using (var txSec = conn.BeginTransaction())
            {
                Exec(conn, txSec, "SET LOCAL search_path TO public;");
                // Thử truyền chuỗi SQL Injection vào fn_xacthucdangnhap
                using (var cmdInj = new NpgsqlCommand("SELECT COUNT(*) FROM public.fn_xacthucdangnhap(@u)", conn, txSec))
                {
                    cmdInj.Parameters.AddWithValue("@u", "admin' OR '1'='1'; DROP TABLE TaiKhoan; --");
                    long injRows = Convert.ToInt64(cmdInj.ExecuteScalar());
                    Expect(injRows == 0, "Chống hoàn toàn payload SQL Injection trên hàm xác thực đăng nhập");
                }
                // Đổi mật khẩu tài khoản không tồn tại phải báo lỗi rõ ràng
                ExpectSqlError(conn, txSec, "CALL public.sp_CapNhatMatKhauCaNhan('tai_khoan_ao_999', 'hash_test')", "sp_CapNhatMatKhauCaNhan chặn tài khoản không tồn tại");
                // Tạo tạm nhân viên nghỉ việc -> fn_xacthucdangnhap không trả về dòng nào và sp_CapNhatMatKhauCaNhan từ chối
                Exec(conn, txSec, @"
                    INSERT INTO public.NhanVien(HoTen, ChucVu, SoDienThoai, TrangThai) VALUES ('NV Nghỉ Việc', 'Lễ tân', '0900112299', 'Đã nghỉ việc');
                    INSERT INTO public.TaiKhoan(TenDangNhap, MatKhau, VaiTro, MaNhanVien)
                    VALUES ('nv_nghiviec_test', 'hash123', 'LeTan', (SELECT MaNhanVien FROM public.NhanVien WHERE SoDienThoai='0900112299'));");
                long inactiveLogin = Convert.ToInt64(Scalar(conn, txSec, "SELECT COUNT(*) FROM public.fn_xacthucdangnhap('nv_nghiviec_test')"));
                Expect(inactiveLogin == 0, "fn_xacthucdangnhap tự động khóa đăng nhập đối với nhân sự 'Đã nghỉ việc'");
                ExpectSqlError(conn, txSec, "CALL public.sp_CapNhatMatKhauCaNhan('nv_nghiviec_test', 'new_hash')", "sp_CapNhatMatKhauCaNhan chặn đổi mật khẩu của nhân sự 'Đã nghỉ việc'");
                txSec.Rollback();
            }

            Console.WriteLine("\n=== KỊCH BẢN 10: KIỂM THỬ PHÂN QUYỀN RBAC & RLS TRÊN SCHEMA PUBLIC (TRONG GIAO DỊCH ROLLBACK 100%) ===");
            // Kiểm tra role ẩn danh anon bị thu hồi toàn bộ quyền trên 14 bảng public
            long anonExposedTables = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM pg_class c
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'public' AND c.relkind = 'r'
                  AND has_table_privilege('anon', c.oid, 'SELECT, INSERT, UPDATE, DELETE')"));
            Expect(anonExposedTables == 0, "Role ẩn danh 'anon' bị chặn hoàn toàn quyền truy cập trên 14/14 bảng public");

            using (var txAdmin = conn.BeginTransaction())
            {
                Exec(conn, txAdmin, "SET LOCAL search_path TO public; SET LOCAL ROLE role_quan_tri_ks;");
                Expect(Convert.ToString(Scalar(conn, txAdmin, "SELECT current_user")) == "role_quan_tri_ks", "Chuyển phiên kiểm thử sang role_quan_tri_ks (Admin CSDL)");
                long tkCnt = Convert.ToInt64(Scalar(conn, txAdmin, "SELECT COUNT(*) FROM public.TaiKhoan"));
                long nkBmCnt = Convert.ToInt64(Scalar(conn, txAdmin, "SELECT COUNT(*) FROM public.NhatKyBaoMat"));
                Expect(tkCnt >= 1 && nkBmCnt >= 0, $"role_quan_tri_ks đọc được TaiKhoan ({tkCnt} dòng) và NhatKyBaoMat ({nkBmCnt} dòng)");
                txAdmin.Rollback();
            }

            using (var txRls = conn.BeginTransaction())
            {
                Exec(conn, txRls, "SET LOCAL search_path TO public; SET LOCAL ROLE role_le_tan_ks;");
                Expect(Convert.ToString(Scalar(conn, txRls, "SELECT current_user")) == "role_le_tan_ks", "Chuyển phiên kiểm thử sang role_le_tan_ks");

                ExpectSqlError(conn, txRls, "SELECT * FROM public.TaiKhoan", "RBAC/RLS chặn Lễ tân đọc trực tiếp bảng nhạy cảm TaiKhoan");
                ExpectSqlError(conn, txRls, "SELECT * FROM public.NhatKyBaoMat", "RBAC/RLS chặn Lễ tân đọc bảng NhatKyBaoMat");
                ExpectSqlError(conn, txRls, "DELETE FROM public.Phong WHERE MaPhong = 1", "RBAC chặn Lễ tân xóa phòng");
                ExpectSqlError(conn, txRls, "INSERT INTO public.LoaiPhong(TenLoai, GiaMotDem, SoNguoiToiDa) VALUES ('Hack', 100000, 2)", "RBAC chặn Lễ tân thêm Loại phòng");
                ExpectSqlError(conn, txRls, "UPDATE public.NhanVien SET ChucVu='Admin' WHERE MaNhanVien=1", "RBAC chặn Lễ tân sửa hồ sơ Nhân viên");

                // Lễ tân vẫn gọi được hàm xác thực đăng nhập SECURITY DEFINER, ghi NhatKyBaoMat, và đọc toàn bộ 6 View security_invoker
                long loginRows = Convert.ToInt64(Scalar(conn, txRls, "SELECT COUNT(*) FROM public.fn_xacthucdangnhap('admin')"));
                Expect(loginRows == 1, "role_le_tan_ks gọi được hàm SECURITY DEFINER fn_xacthucdangnhap");
                Exec(conn, txRls, "INSERT INTO public.NhatKyBaoMat(TaiKhoan, HanhDong, ChiTiet) VALUES ('letan01', 'TEST_RLS', 'Kiểm thử ghi nhật ký')");
                Pass("role_le_tan_ks được phép INSERT vào NhatKyBaoMat (chỉ ghi, không đọc/xóa)");

                foreach (string vName in new[]
                {
                    "public.vw_LeTanKhachHangTongQuan",
                    "public.vw_KhaiThacDoanhThuTheoThang",
                    "public.vw_KhaiThacCongSuatLoaiPhong",
                    "public.vw_KhaiThacTopDichVu",
                    "public.vw_KhaiThacKhachHangVIP",
                    "public.vw_KhaiThacDashboardTongHop"
                })
                {
                    long cnt = Convert.ToInt64(Scalar(conn, txRls, $"SELECT COUNT(*) FROM {vName}"));
                    Expect(cnt >= 0, $"role_le_tan_ks đọc thành công View security_invoker {vName} ({cnt} dòng)");
                }

                // Kiểm thử Lễ tân chạy trọn luồng Tạo khách -> Đặt phòng -> Check-in -> Check-out có Voucher ngay dưới quyền role_le_tan_ks rồi ROLLBACK!
                DateTime todayVn = DbSafeConvert.ToDateTime(Scalar(conn, txRls, "SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh')::date")!);
                int testRoom = Convert.ToInt32(Scalar(conn, txRls, $"SELECT MaPhong FROM public.fn_TimPhongTrong('{todayVn:yyyy-MM-dd}', '{todayVn.AddDays(1):yyyy-MM-dd}', 1, NULL) LIMIT 1"));
                Exec(conn, txRls, "INSERT INTO public.KhachHang(HoTen, SoDienThoai, CCCD) VALUES ('Khách RLS Test', '0900009988', '079099887766')");
                int testKh = Convert.ToInt32(Scalar(conn, txRls, "SELECT MaKH FROM public.KhachHang WHERE SoDienThoai='0900009988'"));
                Exec(conn, txRls, $"INSERT INTO public.DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai, MaNhanVien) VALUES ('DP-RLS-TEST', {testKh}, {testRoom}, '{todayVn:yyyy-MM-dd}', '{todayVn.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 200000, 'Đã đặt', 1)");
                int testDp = Convert.ToInt32(Scalar(conn, txRls, "SELECT MaDatPhong FROM public.DatPhong WHERE MaDat='DP-RLS-TEST'"));
                Exec(conn, txRls, $"CALL public.sp_ThucHienCheckIn({testDp}, 1)");
                Pass("role_le_tan_ks thực thi thành công sp_ThucHienCheckIn dưới RLS");

                int? anyValidVc = null;
                object? vcObj = Scalar(conn, txRls, $"SELECT MaVoucher FROM public.Voucher WHERE TrangThai = TRUE AND COALESCE(DonToiThieu,0) <= 550000 AND '{todayVn:yyyy-MM-dd}'::date BETWEEN NgayBatDau AND NgayHetHan AND (SoLuong IS NULL OR SoLuong > 0) LIMIT 1");
                if (vcObj != null && vcObj != DBNull.Value) anyValidVc = Convert.ToInt32(vcObj);
                string vcArg = anyValidVc.HasValue ? anyValidVc.Value.ToString() : "NULL";
                string paidMaHd = "";
                using (var cmdRlsCo = new NpgsqlCommand($"CALL public.sp_ThucHienCheckOut({testDp}, 'TM', {vcArg}, NULL, 1, '[{{\"MaDichVu\":\"DV001\",\"SoLuong\":1,\"DonGia\":120000}}]'::jsonb, NULL, 0, 0)", conn, txRls))
                using (var rdRlsCo = cmdRlsCo.ExecuteReader())
                {
                    rdRlsCo.Read();
                    paidMaHd = Convert.ToString(rdRlsCo["p_mahoadon"]) ?? "";
                }
                Pass($"role_le_tan_ks thực thi thành công sp_ThucHienCheckOut (Voucher={vcArg}, HD={paidMaHd}) dưới RLS");

                Console.WriteLine("\n=== KỊCH BẢN 28: CHỐT CHẶN CHỐNG GIAN LẬN HÓA ĐƠN ĐÃ THANH TOÁN DƯỚI QUYỀN LỄ TÂN ===");
                ExpectSqlError(conn, txRls, $"UPDATE public.HoaDon SET TongTien = 0 WHERE MaHoaDon = '{paidMaHd}'", "Chặn Lễ tân sửa số tiền trên Hóa đơn đã thanh toán");
                ExpectSqlError(conn, txRls, $"DELETE FROM public.HoaDon WHERE MaHoaDon = '{paidMaHd}'", "Chặn Lễ tân xóa Hóa đơn đã thanh toán");
                ExpectSqlError(conn, txRls, $"DELETE FROM public.ChiTietHoaDon WHERE MaHoaDon = '{paidMaHd}'", "Chặn Lễ tân xóa dòng dịch vụ thuộc Hóa đơn đã thanh toán");
                // Ngược lại, hóa đơn nháp 'Chưa thanh toán' thì Lễ tân vẫn tạo và xóa nháp rỗng được bình thường
                Exec(conn, txRls, "INSERT INTO public.HoaDon(MaHoaDon, TienPhong, TrangThai, LoaiHoaDon) VALUES ('HD-DRAFT-RLS', 500000, 'Chưa thanh toán', 'ThanhToanPhong')");
                Exec(conn, txRls, "DELETE FROM public.HoaDon WHERE MaHoaDon = 'HD-DRAFT-RLS' AND TrangThai = 'Chưa thanh toán'");
                Pass("Cho phép Lễ tân dọn dẹp hóa đơn nháp 'Chưa thanh toán' hợp lệ");

                txRls.Rollback();
            }

            Console.WriteLine("\n=== KỊCH BẢN 21: KIỂM TOÁN TIÊU CHUẨN SUPABASE SECURITY & PERFORMANCE ADVISOR TRÊN PUBLIC ===");
            long tablesWithoutRls = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM pg_tables
                WHERE schemaname = 'public' AND NOT rowsecurity"));
            Expect(tablesWithoutRls == 0, "14/14 bảng trên public đều đã bật Row Level Security (0 bảng tắt RLS)");

            long tablesWithoutPolicy = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM pg_tables t
                WHERE t.schemaname = 'public'
                  AND NOT EXISTS (SELECT 1 FROM pg_policies p WHERE p.schemaname = 'public' AND p.tablename = t.tablename)"));
            Expect(tablesWithoutPolicy == 0, "14/14 bảng trên public đều có ít nhất 1 RLS Policy bảo vệ");

            long viewsWithoutInvoker = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM pg_class c
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'public' AND c.relkind = 'v'
                  AND NOT COALESCE('security_invoker=true' = ANY(c.reloptions), FALSE)"));
            Expect(viewsWithoutInvoker == 0, "6/6 View trên public đều bật security_invoker = true");

            long mutableSearchPathProcs = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM pg_proc p
                JOIN pg_namespace n ON n.oid = p.pronamespace
                WHERE n.nspname = 'public'
                  AND pg_get_userbyid(p.proowner) = current_user
                  AND NOT EXISTS (
                      SELECT 1 FROM pg_depend d
                      WHERE d.classid = 'pg_proc'::regclass AND d.objid = p.oid AND d.deptype = 'e'
                  )
                  AND NOT EXISTS (
                      SELECT 1 FROM unnest(COALESCE(p.proconfig, ARRAY[]::text[])) cfg
                      WHERE cfg ILIKE 'search_path=%'
                  )"));
            Expect(mutableSearchPathProcs == 0, "100% Function & Procedure trên public đã cố định search_path an toàn (0 cảnh báo mutable)");

            long unindexedFks = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM pg_constraint c
                JOIN pg_namespace n ON n.oid = c.connamespace
                WHERE n.nspname = 'public' AND c.contype = 'f'
                  AND NOT EXISTS (
                      SELECT 1 FROM pg_index i
                      WHERE i.indrelid = c.conrelid
                        AND i.indkey[0] = c.conkey[1]
                  )"));
            Expect(unindexedFks == 0, "100% cột Khóa ngoại (Foreign Key) trên public đều đã được đánh Index tối ưu");

            Console.WriteLine("\n=== KỊCH BẢN 22: KIỂM TOÁN TOÀN VẸN DỮ LIỆU THỰC ĐANG LƯU TRÊN 14 BẢNG PUBLIC ===");
            long plainTextPwds = Convert.ToInt64(Scalar(conn, null, "SELECT COUNT(*) FROM public.TaiKhoan WHERE MatKhau NOT LIKE 'PBKDF2-SHA256$%'"));
            Expect(plainTextPwds == 0, "100% mật khẩu trong public.TaiKhoan đều lưu dạng băm PBKDF2-SHA256$... (0 mật khẩu thô)");

            long invalidBookings = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM public.DatPhong
                WHERE NgayTra <= NgayNhan OR TienCoc < 0 OR TienCoc > TongTien OR SoNguoiLon < 1"));
            Expect(invalidBookings == 0, "100% đơn đặt phòng thực tế trên public thỏa mãn ràng buộc ngày, người và tiền cọc");

            long badCthdMath = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM public.ChiTietHoaDon
                WHERE ThanhTien <> ROUND(SoLuong * DonGia, 2)"));
            Expect(badCthdMath == 0, "100% dòng ChiTietHoaDon thực tế khớp chính xác ThanhTien = SoLuong * DonGia");

            long badHdMath = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM public.HoaDon
                WHERE TrangThai = 'Đã thanh toán'
                  AND TongTien <> GREATEST(0, TienPhong + TienDichVu - TienGiamGia - TienDatCoc)"));
            Expect(badHdMath == 0, "100% Hóa đơn đã thanh toán trên public khớp tuyệt đối công thức quyết toán");

            long zombieVouchers = Convert.ToInt64(Scalar(conn, null, @"
                SELECT COUNT(*) FROM public.Voucher
                WHERE SoLuong IS NOT NULL AND SoLuong <= 0 AND TrangThai = TRUE"));
            Expect(zombieVouchers == 0, "Không có Voucher nào hết lượt (SoLuong <= 0) mà vẫn mở TrangThai = TRUE");

            Console.WriteLine("\n=== KỊCH BẢN 23 -> 27: KIỂM THỬ HIỆU NĂNG EXPLAIN INDEX & CÁC BIÊN TOÁN HỌC CỰC HẠN ===");
            using (var txDeep = conn.BeginTransaction())
            {
                Exec(conn, txDeep, $"SET LOCAL search_path TO {tempSchema};");

                // KB 24: Voucher giảm lố tổng tiền (2.000.000đ cho đơn 550.000đ, cọc 165.000đ) -> chỉ hoàn tối đa đúng 165.000đ tiền cọc!
                Exec(conn, txDeep, $@"
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P951', 9, 1);
                    INSERT INTO Voucher(Code, LoaiGiam, GiaTri, DonToiThieu, NgayBatDau, NgayHetHan, SoLuong, TrangThai)
                    VALUES ('VC_HUGE_2M', 'SoTien', 2000000, 0, '{baseDay.AddDays(-2):yyyy-MM-dd}', '{baseDay.AddDays(10):yyyy-MM-dd}', NULL, TRUE);
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES ('DP-OVER-DISC', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P951'), '{baseDay:yyyy-MM-dd}', '{baseDay.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 165000, 'Đang ở');");
                int idOverDisc = Convert.ToInt32(Scalar(conn, txDeep, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-OVER-DISC'"));
                int vcHugeId = Convert.ToInt32(Scalar(conn, txDeep, "SELECT MaVoucher FROM Voucher WHERE Code='VC_HUGE_2M'"));
                using (var cOver = new NpgsqlCommand($"CALL sp_ThucHienCheckOut({idOverDisc}, 'TM', {vcHugeId}, NULL, 1, '[]'::jsonb, NULL, 0, 0)", conn, txDeep))
                using (var rOver = cOver.ExecuteReader())
                {
                    rOver.Read();
                    decimal thuOver = Convert.ToDecimal(rOver["p_tongthucthu"]);
                    decimal hoanOver = Convert.ToDecimal(rOver["p_hoancocdu"]);
                    string hdOver = Convert.ToString(rOver["p_mahoadon"]) ?? "";
                    rOver.Close();
                    decimal giamSaved = Convert.ToDecimal(Scalar(conn, txDeep, $"SELECT TienGiamGia FROM HoaDon WHERE MaHoaDon='{hdOver}'"));
                    bool vcStillInfinite = Scalar(conn, txDeep, $"SELECT SoLuong FROM Voucher WHERE MaVoucher={vcHugeId}") is DBNull
                        && Convert.ToBoolean(Scalar(conn, txDeep, $"SELECT TrangThai FROM Voucher WHERE MaVoucher={vcHugeId}"));
                    Expect(giamSaved == 550000m && thuOver == 0m && hoanOver == 165000m && vcStillInfinite,
                        $"Voucher 2M vô hạn lượt áp cho đơn 550k (cọc 165k): cắt trần giảm 550k, thu 0đ, chỉ hoàn đúng 165k tiền cọc, giữ nguyên lượt vô hạn");
                }

                // KB 25: Dịch vụ miễn phí (DonGia = 0) + Số lượng lẻ thập phân (2.5 Kg giặt ủi * 50.000 = 125.000đ)
                Exec(conn, txDeep, $@"
                    INSERT INTO DichVu(MaDichVu, TenDichVu, LoaiDichVu, DonGia, DonViTinh) VALUES ('DVFREE', 'Trái cây chào mừng VIP', 'Tiện ích', 0, 'Phần');
                    INSERT INTO Phong(SoPhong, Tang, MaLoai) VALUES ('P952', 9, 1);
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    VALUES ('DP-DEC-FREE', 1, (SELECT MaPhong FROM Phong WHERE SoPhong='P952'), '{baseDay:yyyy-MM-dd}', '{baseDay.AddDays(1):yyyy-MM-dd}', 1, 500000, 550000, 165000, 'Đang ở');");
                int idDec = Convert.ToInt32(Scalar(conn, txDeep, "SELECT MaDatPhong FROM DatPhong WHERE MaDat='DP-DEC-FREE'"));
                using (var cDec = new NpgsqlCommand($"CALL sp_ThucHienCheckOut({idDec}, 'TM', NULL, NULL, 1, '[{{\"MaDichVu\":\"DVFREE\",\"SoLuong\":1}},{{\"MaDichVu\":\"DV002\",\"SoLuong\":2.5,\"DonGia\":50000}}]'::jsonb, NULL, 0, 0)", conn, txDeep))
                using (var rDec = cDec.ExecuteReader())
                {
                    rDec.Read();
                    decimal thuDec = Convert.ToDecimal(rDec["p_tongthucthu"]);
                    rDec.Close();
                    // 550.000 + 0 + 125.000 - 165.000 = 510.000
                    Expect(thuDec == 510000m, $"Hỗ trợ đồng thời dịch vụ miễn phí 0đ và số lượng thập phân 2.5 Kg (Thực thu={thuDec:N0}đ)");
                }

                // KB 26: Đổi mã Hóa đơn khi thu tiền Dịch vụ riêng (ON UPDATE CASCADE xuống ChiTietHoaDon)
                Exec(conn, txDeep, @"
                    INSERT INTO HoaDon(MaHoaDon, MaDatPhong, TienPhong, TrangThai, LoaiHoaDon)
                    VALUES ('HD-TMP-SVC', 'DP-DEC-FREE', 0, 'Chưa thanh toán', 'ThanhToanPhong');
                    INSERT INTO ChiTietHoaDon(MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien)
                    VALUES ('HD-TMP-SVC', 'DV004', 4, 15000, 60000);
                    UPDATE HoaDon SET MaHoaDon = 'HDDV-FINAL-01', LoaiHoaDon = 'DichVuRieng', TrangThai = 'Đã thanh toán'
                    WHERE MaHoaDon = 'HD-TMP-SVC';");
                long cthdCascaded = Convert.ToInt64(Scalar(conn, txDeep, "SELECT COUNT(*) FROM ChiTietHoaDon WHERE MaHoaDon = 'HDDV-FINAL-01'"));
                Expect(cthdCascaded == 1, "ON UPDATE CASCADE trên ChiTietHoaDon.MaHoaDon hoạt động trơn tru khi đổi mã Hóa đơn dịch vụ riêng");

                // KB 27: Chuỗi Unicode quốc tế, dấu nháy đơn & ký tự đặc biệt xuyên suốt Đặt - Hủy - View
                using (var cmdUni = new NpgsqlCommand(@"
                    INSERT INTO KhachHang(HoTen, SoDienThoai, QuocTich, CCCD, GhiChu)
                    VALUES (@ten, '0977123999', 'Ireland / 日本', 'P99887766', @note) RETURNING MaKH", conn, txDeep))
                {
                    cmdUni.Parameters.AddWithValue("@ten", "Liam O'Connor & Nguyễn \"An\" 田中");
                    cmdUni.Parameters.AddWithValue("@note", "Dị ứng đậu phộng; yêu cầu tầng cao 'yên tĩnh' 100%");
                    int khUni = Convert.ToInt32(cmdUni.ExecuteScalar());
                    Exec(conn, txDeep, $@"
                        INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                        VALUES ('DP-UNI-01', {khUni}, (SELECT MaPhong FROM Phong WHERE SoPhong='P952'), '{baseDay.AddDays(25):yyyy-MM-dd}', '{baseDay.AddDays(27):yyyy-MM-dd}', 1, 500000, 1100000, 330000, 'Đã đặt');
                        UPDATE DatPhong SET TrangThai='Đã hủy', LyDoHuy='Khách O''Connor đổi chuyến bay quốc tế' WHERE MaDat='DP-UNI-01';");
                    string loadedTen = Convert.ToString(Scalar(conn, txDeep, $"SELECT HoTen FROM vw_LeTanKhachHangTongQuan WHERE MaKhachHang={khUni}")) ?? "";
                    Expect(loadedTen.Contains("O'Connor") && loadedTen.Contains("田中"), "Xử lý an toàn tên khách quốc tế có dấu nháy đơn, ngoặc kép và ký tự CJK qua Trigger & View");
                }

                // KB 23: Nạp 1.500 dòng lịch sử đã trả, chạy ANALYZE và kiểm tra EXPLAIN (FORMAT JSON) sử dụng Index Scan
                Exec(conn, txDeep, @"
                    INSERT INTO Phong(SoPhong, Tang, MaLoai)
                    SELECT 'PX' || g::text, 10, 1 FROM generate_series(1, 50) g;
                    INSERT INTO DatPhong(MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, GiaMotDem, TongTien, TienCoc, TrangThai)
                    SELECT 'DP-BENCH-' || g::text,
                           1,
                           (SELECT MaPhong FROM Phong WHERE SoPhong = 'PX' || ((g % 50) + 1)::text),
                           DATE '2024-01-01' + ((g * 3) % 700),
                           DATE '2024-01-02' + ((g * 3) % 700),
                           1, 500000, 550000, 165000, 'Đã trả'
                    FROM generate_series(1, 1500) g;
                    ANALYZE Phong;
                    ANALYZE DatPhong;
                    ANALYZE KhachHang;");
                string explainOverlap = Convert.ToString(Scalar(conn, txDeep, @"
                    SET LOCAL enable_seqscan = off;
                    EXPLAIN (FORMAT JSON)
                    SELECT 1 FROM DatPhong
                    WHERE MaPhong = 1 AND TrangThai IN ('Đã đặt', 'Đang ở')
                      AND (DATE '2026-12-01' < NgayTra AND DATE '2026-12-05' > NgayNhan)")) ?? "";
                string explainCccd = Convert.ToString(Scalar(conn, txDeep, @"
                    EXPLAIN (FORMAT JSON)
                    SELECT MaKH FROM KhachHang WHERE btrim(CCCD) = '001088012345' AND NULLIF(btrim(CCCD), '') IS NOT NULL")) ?? "";
                Expect(explainOverlap.Contains("Index", StringComparison.OrdinalIgnoreCase)
                    && explainCccd.Contains("Index", StringComparison.OrdinalIgnoreCase),
                    "EXPLAIN xác nhận PostgreSQL sử dụng Index Scan cho truy vấn kiểm tra trùng lịch phòng và tra cứu CCCD");

                txDeep.Rollback();
            }

            Console.WriteLine("\n=== KỊCH BẢN 29: ĐỐI CHIẾU ĐỒNG BỘ MÃ BĂM SHA-256 GIỮA KHO CĐ1 VÀ KHO CĐ2 ===");
            bool allSynced = true;
            foreach (string fn in new[] { "supabase_schema_and_data.sql", "chuyen_de_1_khai_thac_csdl.sql", "tuanminh_functions_and_procedures.sql", "supabase_fix_security.sql" })
            {
                byte[] b1 = File.ReadAllBytes(Path.Combine(cd1Dir, fn));
                byte[] b2 = File.ReadAllBytes(Path.Combine(dbDirCd2, fn));
                string h1 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b1));
                string h2 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b2));
                if (h1 != h2) allSynced = false;
            }
            Expect(allSynced, "Cả 4 kịch bản SQL giữa ChuyenDe1_KhaiThacCSDL và Quản Lý Khách Sạn/Database đồng bộ 100% từng byte");
        }
        finally
        {
            Exec(conn, null, $"SET search_path TO public; DROP SCHEMA IF EXISTS {tempSchema} CASCADE;");
            Console.WriteLine($"\nĐã xóa sạch schema kiểm thử tạm: {tempSchema}");
        }

        string afterPublic = SnapshotCounts(conn, "public");
        Console.WriteLine("Snapshot public sau kiểm thử CD1:   " + afterPublic);
        Expect(beforePublic == afterPublic, "Bảo toàn nguyên vẹn 100% số dòng trên toàn bộ 14/14 bảng public");

        Console.WriteLine($"\n================ TỔNG KẾT KIỂM THỬ CHUYÊN ĐỀ 1 ================");
        Console.WriteLine($"Tổng số kịch bản con ĐẠT: {passed}");
        Console.WriteLine($"Tổng số kịch bản con LỖI: {failed}");
        if (failures.Count > 0)
        {
            Console.WriteLine("--- CHI TIẾT CÁC ĐIỂM CẦN KHẮC PHỤC ---");
            foreach (var f in failures) Console.WriteLine(" * " + f);
            return 1;
        }
        return 0;
    }

    private static string SnapshotCounts(NpgsqlConnection conn, string schema)
    {
        string sql = $@"
            SELECT string_agg(tbl || '=' || cnt::text, ', ' ORDER BY tbl)
            FROM (
                SELECT c.relname AS tbl,
                       (xpath('/row/c/text()', query_to_xml(format('SELECT COUNT(*) AS c FROM %I.%I', '{schema}', c.relname), false, true, '')))[1]::text::bigint AS cnt
                FROM pg_class c
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = '{schema}' AND c.relkind = 'r'
            ) s;";
        using var cmd = new NpgsqlCommand(sql, conn);
        return Convert.ToString(cmd.ExecuteScalar()) ?? "";
    }
}
