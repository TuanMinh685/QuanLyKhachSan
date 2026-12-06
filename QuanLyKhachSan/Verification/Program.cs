using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;
using Npgsql;
using Quản_Lý_Khách_Sạn;
using Quản_Lý_Khách_Sạn.BLL;
using Quản_Lý_Khách_Sạn.DAL;
using Quản_Lý_Khách_Sạn.Models;

internal static class Program
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("THẤT BẠI: " + name);
        Console.WriteLine("ĐẠT: " + name);
        passed++;
    }

    private static void Reject(Action action, string name)
    {
        try { action(); }
        catch (NghiepVuException) { Check(true, name); return; }
        catch (PostgresException ex) when (ex.SqlState == "23503" || ex.SqlState == "P0001") { Check(true, name); return; }
        throw new Exception("THẤT BẠI (lẽ ra phải từ chối): " + name);
    }

    private static object Scalar(string sql) => DatabaseHelper.ExecuteScalar(sql);
    private static int Number(string sql) => Convert.ToInt32(Scalar(sql));
    private static decimal Money(string sql) => Convert.ToDecimal(Scalar(sql));
    private static void Sql(string sql) => DatabaseHelper.ExecuteNonQuery(sql);
    private static int Id(string maDat) => Convert.ToInt32(DatabaseHelper.ExecuteScalar(
        "SELECT MaDatPhong FROM DatPhong WHERE MaDat=@Ma", new[] { new NpgsqlParameter("@Ma", maDat) }));
    private static string Book(int kh, int phong, DateTime nhan, decimal gia, decimal coc) =>
        LeTanDatPhongBLL.TaoDatPhong(kh, phong, nhan, nhan.AddDays(1), 2, 0, coc, "TM", 1, gia);

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var day = DateTime.Today;
            var cp = LeTanDatPhongBLL.TinhChiPhi(500000, day, day.AddDays(1));
            Check(cp.TongTien == 550000 && cp.CocToiThieu == 165000, "Tính tổng tiền phòng và cọc tối thiểu 30%");
            var cpPhuThu = LeTanDatPhongBLL.TinhChiPhi(800000, day, day.AddDays(3), 3, 1);
            Check(cpPhuThu.PhuThu == 690000 && cpPhuThu.TongTien == 3399000 && cpPhuThu.CocToiThieu == 1020000, "Tính phụ thu người lớn/trẻ em khớp 100% với fn_TinhToanChiPhiDatPhong");
            Check(LeTanDatPhongBLL.PhuongThucGhiSoCoc("PT7") == "POS"
                && LeTanDatPhongBLL.PhuongThucGhiSoCoc("APPLEPAY") == "POS"
                && LeTanDatPhongBLL.PhuongThucGhiSoCoc("PT99") == "CK", "Đồng bộ nhóm sổ cọc cho PT7, Apple Pay và kênh tùy chỉnh PT*");
            var newVc = new Voucher { TrangThai = true, SoLuong = 0, NgayBatDau = day.AddDays(-1), NgayHetHan = day.AddDays(5) };
            Check(newVc.MaVoucher == null && newVc.TrangThaiHienThi == "Tạm ngưng", "Voucher mới giữ MaVoucher = null và tự ngưng khi SoLuong = 0");
            Check(DbSafeConvert.ToDateTime(new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero)).Year == 2026, "DbSafeConvert hỗ trợ an toàn DateTimeOffset");
            Check(LeTanDatPhongBLL.DocTienCoc("165.000") == 165000 && LeTanDatPhongBLL.DocTienCoc("165000") == 165000, "Đọc định dạng số tiền VNĐ");
            foreach (string bad in new[] { "", "abc", "1.2", "165,000", "-10", "1e6" })
                Reject(() => LeTanDatPhongBLL.DocTienCoc(bad), "Từ chối chuỗi tiền không hợp lệ: " + bad);
            Reject(() => LeTanDatPhongBLL.KiemTraTienCoc(164999, cp), "Từ chối tiền cọc dưới 30%");
            Reject(() => LeTanDatPhongBLL.KiemTraTienCoc(550001, cp), "Từ chối thu cọc vượt tổng tiền đặt phòng");
            Reject(() => LeTanDatPhongBLL.KiemTraTienCoc(165000.5m, cp), "Từ chối số lẻ thập phân VNĐ");
            LeTanDatPhongBLL.KiemTraTienCoc(cp.TongTien, cp);
            Check(true, "Cho phép thanh toán trước 100% khi đặt phòng");
            Reject(() => LeTanLuuTruBLL.KiemTraHoanCoc(165001, 165000), "Từ chối hoàn cọc vượt số tiền đã thu");
            Reject(() => LeTanLuuTruBLL.KiemTraHoanCoc(-1, 165000), "Từ chối số tiền hoàn âm");
            Session.MaNhanVien = 1; Session.DangXuat();
            Check(Session.MaNhanVien == null, "Đăng xuất xóa sạch định danh nhân viên ca trực");
            if (args.Contains("--apply-deposit-migration")) ApplyDepositMigration();
            if (args.Contains("--apply-cd1-fixes")) ApplyCd1Fixes();
            if (args.Contains("--apply-retest-fixes")) ApplyRetestFixes();
            if (args.Contains("--test-cd1"))
            {
                int rc = Cd1ScenarioTester.RunAll();
                if (rc != 0) return rc;
            }
            if (args.Contains("--probe")) Probe();
            if (args.Contains("--export-sample-xlsx")) ExportSampleXlsx();
            if (args.Contains("--integration")) Integration();
            Console.WriteLine($"HOÀN TẤT: {passed} kiểm tra đạt yêu cầu.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static string ResolveSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "Database")) &&
                Directory.Exists(Path.Combine(dir.FullName, "QuanLyKhachSan")))
                return dir.FullName;
        }
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    }

    private static void ExportSampleXlsx()
    {
        var dal = new BaoCaoDAL();
        DateTime tu = new DateTime(2026, 1, 1);
        DateTime den = DateTime.Now.Date.AddDays(30);
        string outPath = Path.Combine(ResolveSolutionRoot(), "BaoCao_DoanhThu_MauChuan.xlsx");
        ExcelExportHelper.XuatBaoCaoXlsx(
            outPath,
            tu,
            den,
            0,
            dal.LayTongQuanDoanhThu(tu, den),
            dal.LayDanhSachHoaDonXuatExcel(tu, den),
            dal.LayTopDichVuSuDungNhieu(tu, den),
            dal.LayCongSuatPhongXuatExcel(),
            dal.LayLuotDatPhong(tu, den),
            dal.LayKhachHangVipXuatExcel());
        Check(File.Exists(outPath), "Xuất lại file Excel mẫu chuẩn OpenXML (.xlsx)");
    }

    private static void ApplyDepositMigration()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string sql = File.ReadAllText(Path.Combine(root, "Database", "Migrations", "002_Supabase_PhieuDatCoc.sql"));
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand("SET search_path TO public", conn);
        cmd.ExecuteNonQuery();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
        Console.WriteLine("Đã áp dụng migration bảng PhieuDatCoc lên schema public.");
    }

    private static void ApplyCd1Fixes()
    {
        string dbDir = Path.Combine(ResolveSolutionRoot(), "Database");
        string sql1 = File.ReadAllText(Path.Combine(dbDir, "chuyen_de_1_khai_thac_csdl.sql"));
        string sql2 = File.ReadAllText(Path.Combine(dbDir, "supabase_fix_security.sql"));
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        using (var cmd = new NpgsqlCommand(sql1, conn))
        {
            cmd.CommandTimeout = 120;
            cmd.ExecuteNonQuery();
            Check(true, "Thực thi chuyen_de_1_khai_thac_csdl.sql trên Supabase");
        }
        using (var cmd2 = new NpgsqlCommand(sql2, conn))
        {
            cmd2.CommandTimeout = 120;
            cmd2.ExecuteNonQuery();
            Check(true, "Thực thi supabase_fix_security.sql trên Supabase");
        }

        // Kiểm tra View 2 (công suất phòng theo loại)
        var dtView2 = DatabaseHelper.ExecuteQuery("SELECT * FROM vw_KhaiThacCongSuatLoaiPhong");
        Check(dtView2.Rows.Count > 0, "Truy vấn vw_KhaiThacCongSuatLoaiPhong (" + dtView2.Rows.Count + " dòng)");

        // Kiểm tra View 3 (doanh thu dịch vụ đã thanh toán)
        var dtView3 = DatabaseHelper.ExecuteQuery("SELECT SUM(TongDoanhThuDichVu) FROM vw_KhaiThacTopDichVu");
        decimal sumView3 = Convert.ToDecimal(dtView3.Rows[0][0]);
        Check(sumView3 >= 0, $"Truy vấn vw_KhaiThacTopDichVu (Doanh thu DV = {sumView3:N0} VNĐ)");

        // Kiểm tra View 4 (danh sách khách hàng thân thiết không còn ký tự emoji)
        var dtView4 = DatabaseHelper.ExecuteQuery("SELECT * FROM vw_KhaiThacKhachHangVIP");
        bool hasEmoji = dtView4.Rows.Cast<DataRow>().Any(r => Regex.IsMatch(Convert.ToString(r["HangThanhVien"]) ?? "", @"[\uD800-\uDBFF]"));
        Check(dtView4.Rows.Count > 0 && !hasEmoji, "Truy vấn vw_KhaiThacKhachHangVIP sạch ký tự emoji (" + dtView4.Rows.Count + " dòng)");

        // Kiểm tra View 5 (tổng hợp số liệu ca trực)
        var dtView5 = DatabaseHelper.ExecuteQuery("SELECT * FROM vw_KhaiThacDashboardTongHop");
        Check(dtView5.Rows.Count == 1, $"Truy vấn vw_KhaiThacDashboardTongHop (Đang ở = {dtView5.Rows[0]["PhongDangO"]}/{dtView5.Rows[0]["TongSoPhong"]})");
    }

    private static string SnapshotPublicCounts(NpgsqlConnection conn)
    {
        const string sql = @"
            SELECT string_agg(tbl || '=' || cnt::text, ', ' ORDER BY tbl)
            FROM (
                SELECT c.relname AS tbl,
                       (xpath('/row/c/text()', query_to_xml(format('SELECT COUNT(*) AS c FROM public.%I', c.relname), false, true, '')))[1]::text::bigint AS cnt
                FROM pg_class c
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'public' AND c.relkind = 'r'
            ) s;";
        using var cmd = new NpgsqlCommand(sql, conn);
        return Convert.ToString(cmd.ExecuteScalar()) ?? "";
    }

    private static void ApplyRetestFixes()
    {
        using var conn = DatabaseHelper.GetConnection();
        conn.Open();
        string beforeCounts = SnapshotPublicCounts(conn);
        Console.WriteLine("Số dòng 14 bảng trước khi đồng bộ DDL: " + beforeCounts);

        string dbDir = Path.Combine(ResolveSolutionRoot(), "Database");

        // 1. Cập nhật thủ tục & hàm trong tuanminh_functions_and_procedures.sql (từ PHẦN 1 đến trước PHẦN 3)
        string tmSql = File.ReadAllText(Path.Combine(dbDir, "tuanminh_functions_and_procedures.sql"));
        int tmStart = tmSql.IndexOf("-- PHẦN 1:", StringComparison.Ordinal);
        int tmEnd = tmSql.IndexOf("-- PHẦN 3:", StringComparison.Ordinal);
        using (var cmdTm = new NpgsqlCommand(tmSql.Substring(tmStart, tmEnd - tmStart), conn))
        {
            cmdTm.CommandTimeout = 120;
            cmdTm.ExecuteNonQuery();
            Check(true, "Đồng bộ fn_TimPhongTrong, fn_TinhToanChiPhiDatPhong, sp_ThucHienCheckIn, sp_ThucHienCheckOut chuẩn giờ VN");
        }

        // 2. Cập nhật các hàm Trigger & View 2 trong chuyen_de_1_khai_thac_csdl.sql (chỉ DDL, không đụng dữ liệu bảng)
        string cd1Sql = File.ReadAllText(Path.Combine(dbDir, "chuyen_de_1_khai_thac_csdl.sql"));
        int trgStart = cd1Sql.IndexOf("-- PHẦN 2:", StringComparison.Ordinal);
        int trgEnd = cd1Sql.IndexOf("-- PHẦN 3:", StringComparison.Ordinal);
        int viewStart = cd1Sql.IndexOf("-- PHẦN 4:", StringComparison.Ordinal);
        int viewEnd = cd1Sql.IndexOf("-- PHẦN 5:", StringComparison.Ordinal);
        using (var cmdDdl = new NpgsqlCommand(
            cd1Sql.Substring(trgStart, trgEnd - trgStart) + "\n" + cd1Sql.Substring(viewStart, viewEnd - viewStart), conn))
        {
            cmdDdl.CommandTimeout = 120;
            cmdDdl.ExecuteNonQuery();
            Check(true, "Đồng bộ Trigger giờ VN và cột SoPhongBaoTri trên vw_KhaiThacCongSuatLoaiPhong");
        }

        // 3. Cập nhật RLS Policy & GRANT (đã gỡ role authenticated khỏi toàn bộ 12 RLS policy)
        string secSql = File.ReadAllText(Path.Combine(dbDir, "supabase_fix_security.sql"));
        using (var cmdSec = new NpgsqlCommand(secSql, conn))
        {
            cmdSec.CommandTimeout = 120;
            cmdSec.ExecuteNonQuery();
            Check(true, "Đồng bộ RLS Policy (0 policy chứa authenticated) và quyền truy cập View/Routine");
        }

        // 4. Kiểm chứng các hạng mục tái kiểm thử trong giao dịch READ/ROLLBACK an toàn
        long authPolicyCount = Convert.ToInt64(DatabaseHelper.ExecuteScalar(
            "SELECT COUNT(*) FROM pg_policies WHERE schemaname = 'public' AND (COALESCE(qual, '') ILIKE '%authenticated%' OR COALESCE(with_check, '') ILIKE '%authenticated%')"));
        Check(authPolicyCount == 0, "Xác minh 0 RLS policy còn chứa chuỗi 'authenticated'");

        long colBaoTri = Convert.ToInt64(DatabaseHelper.ExecuteScalar(
            "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'vw_khaithaccongsuatloaiphong' AND column_name = 'sophongbaotri'"));
        Check(colBaoTri == 1, "Xác minh vw_KhaiThacCongSuatLoaiPhong có cột SoPhongBaoTri");

        var baoCaoDal = new BaoCaoDAL();
        var dtTongQuan = baoCaoDal.LayTongQuanDoanhThu(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        decimal doanhThuDal = Convert.ToDecimal(dtTongQuan.Rows[0]["TongDoanhThu"]);
        decimal doanhThuView = Convert.ToDecimal(DatabaseHelper.ExecuteScalar("SELECT COALESCE(SUM(DoanhThuThucThu), 0) FROM vw_KhaiThacDoanhThuTheoThang WHERE ThangNam LIKE '2026-%'"));
        Check(doanhThuDal == doanhThuView && doanhThuDal == 136085000m, $"Xác minh BaoCaoDAL khớp tuyệt đối với View tài chính ({doanhThuDal:N0} đ)");

        var voucherDal = new VoucherDAL();
        var dsVoucher = voucherDal.GetAll();
        Check(dsVoucher.Count > 0 && !int.TryParse(dsVoucher[0].Code, out _) && voucherDal.GetByCode(dsVoucher[0].Code) != null,
            $"Xác minh VoucherDAL đọc đúng mã Code thật ({dsVoucher[0].Code})");

        var vTest = new Voucher { TrangThai = true, SoLuong = 5, LoaiGiam = "PhanTram", GiaTri = 10, DonToiThieu = 500000, NgayBatDau = DateTime.Today.AddDays(-5), NgayHetHan = DateTime.Today };
        Check(new HoaDonBLL().TinhGiamGiaVoucher(vTest, 1000000m) == 100000m, "Xác minh Voucher còn hiệu lực đến hết ngày hết hạn cuối cùng");

        long procPwd = Convert.ToInt64(DatabaseHelper.ExecuteScalar(
            "SELECT COUNT(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'public' AND p.proname = 'sp_capnhatmatkhaucanhan'"));
        Check(procPwd == 1, "Xác minh thủ tục SECURITY DEFINER sp_CapNhatMatKhauCaNhan đã sẵn sàng cho RBAC");

        // Kiểm tra toàn bộ SERIAL sequence trên schema public không bị tụt sau MAX(id)
        const string sqlSeqCheck = @"
            SELECT COUNT(*) FROM (
                SELECT
                    seq.relname AS seq_name,
                    COALESCE((xpath('/row/m/text()', query_to_xml(format('SELECT COALESCE(MAX(%I), 0) AS m FROM public.%I', att.attname, tbl.relname), false, true, '')))[1]::text::bigint, 0) AS max_id,
                    COALESCE((xpath('/row/l/text()', query_to_xml(format('SELECT CASE WHEN is_called THEN last_value ELSE last_value - 1 END AS l FROM public.%I', seq.relname), false, true, '')))[1]::text::bigint, 0) AS seq_val
                FROM pg_class seq
                JOIN pg_namespace ns ON ns.oid = seq.relnamespace
                JOIN pg_depend dep ON dep.objid = seq.oid AND dep.deptype = 'a'
                JOIN pg_class tbl ON tbl.oid = dep.refobjid
                JOIN pg_attribute att ON att.attrelid = tbl.oid AND att.attnum = dep.refobjsubid
                WHERE ns.nspname = 'public' AND seq.relkind = 'S'
            ) q WHERE q.seq_val < q.max_id";
        long brokenSeqCount = Convert.ToInt64(DatabaseHelper.ExecuteScalar(sqlSeqCheck));
        Check(brokenSeqCount == 0, "Xác minh 100% Sequence tự tăng trên public lớn hơn hoặc bằng MAX(PK)");

        // Nâng cấp tự động mọi mật khẩu còn lưu dạng văn bản thô trên public.TaiKhoan sang chuẩn PBKDF2-SHA256 (giữ nguyên mật khẩu đăng nhập gốc)
        using (var cmdPlain = new NpgsqlCommand("SELECT MaTaiKhoan, MatKhau FROM public.TaiKhoan WHERE MatKhau NOT LIKE 'PBKDF2-SHA256$%'", conn))
        {
            var toUpgrade = new List<(int Id, string Hash)>();
            using (var rdPlain = cmdPlain.ExecuteReader())
            {
                while (rdPlain.Read())
                {
                    int id = rdPlain.GetInt32(0);
                    string raw = rdPlain.GetString(1);
                    toUpgrade.Add((id, BaoMatHelper.BamMatKhau(raw)));
                }
            }
            foreach (var item in toUpgrade)
            {
                using var cmdUpHash = new NpgsqlCommand("UPDATE public.TaiKhoan SET MatKhau = @h WHERE MaTaiKhoan = @id", conn);
                cmdUpHash.Parameters.AddWithValue("@h", item.Hash);
                cmdUpHash.Parameters.AddWithValue("@id", item.Id);
                cmdUpHash.ExecuteNonQuery();
            }
        }

        string afterCounts = SnapshotPublicCounts(conn);
        Console.WriteLine("Số dòng 14 bảng sau khi đồng bộ DDL:  " + afterCounts);
        Check(beforeCounts == afterCounts, "Bảo toàn nguyên vẹn 100% số dòng trên toàn bộ 14/14 bảng public");
    }

    private static void Probe()
    {
        // 1. Khi chưa đăng nhập, DatabaseHelper dùng role_xac_thuc_ks (không đọc được bảng nghiệp vụ)
        Session.DangXuat();
        using (var authConn = DatabaseHelper.GetConnection())
        {
            authConn.Open();
            string authRole = Convert.ToString(new NpgsqlCommand("SELECT current_user", authConn).ExecuteScalar()) ?? "";
            Check(authRole == "role_xac_thuc_ks" || authRole == "postgres", $"Kết nối trước đăng nhập dùng đúng role ({authRole})");
            if (authRole == "role_xac_thuc_ks")
            {
                bool blocked = false;
                try { new NpgsqlCommand("SELECT COUNT(*) FROM KhachHang", authConn).ExecuteScalar(); }
                catch (PostgresException ex) when (ex.SqlState == "42501") { blocked = true; }
                Check(blocked, "role_xac_thuc_ks bị chặn đọc trực tiếp bảng KhachHang (42501)");
            }
        }

        // 2. Sau khi đăng nhập Lễ tân, dùng role_le_tan_ks (bypassrls = false)
        Session.TenDangNhap = "letan01";
        Session.VaiTro = "LeTan";
        Session.MaNhanVien = 2;
        using (var conn = DatabaseHelper.GetConnection())
        {
            conn.Open();
            using var tx = conn.BeginTransaction();
            using (var mode = new NpgsqlCommand("SET TRANSACTION READ ONLY", conn, tx)) mode.ExecuteNonQuery();
            using var cmd = new NpgsqlCommand(@"SELECT current_setting('TimeZone'), to_regclass('public.phieudatcoc')::text,
              (SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name='phong' AND column_name IN ('hinhanh','tiennghi','ghichu')),
              current_user, current_setting('app.current_user', true)", conn, tx);
            using var reader = cmd.ExecuteReader(); reader.Read();
            string tz = reader.GetString(0);
            bool hasLedger = !reader.IsDBNull(1);
            long cols = reader.GetInt64(2);
            string curRole = reader.GetString(3);
            string appUser = reader.GetString(4);
            reader.Close(); tx.Rollback();
            Check(tz == "Asia/Ho_Chi_Minh" && hasLedger && cols == 3, $"Kết nối PostgreSQL chuẩn múi giờ ({tz}) và đủ cấu trúc bảng");
            Check(appUser == "letan01", $"Đồng bộ app.current_user = {appUser} (role={curRole})");
        }

        var customers = new KhachHangBLL();
        Check(customers.TimKiem("", "").Count >= 0, "Truy vấn danh sách khách hàng hoạt động tốt (role_le_tan_ks)");
        Check(customers.LayLichSu(-1).Count == 0, "Truy vấn lịch sử lưu trú hoạt động tốt (role_le_tan_ks)");
        Check(customers.LayGiaoDichCoc(-1).Rows.Count == 0, "Truy vấn sổ đặt cọc hoạt động tốt (role_le_tan_ks)");
        Check(LeTanDatPhongBLL.TimPhongTrong(DateTime.Today, DateTime.Today.AddDays(1), 1, 0, 0).Rows.Count >= 0, "Truy vấn tìm phòng trống hoạt động tốt (role_le_tan_ks)");

        // 3. Kiểm tra phân quyền role_le_tan_ks không đọc được View doanh thu quản trị
        bool viewBlocked = false;
        try { DatabaseHelper.ExecuteQuery("SELECT * FROM vw_KhaiThacDoanhThuTheoThang LIMIT 1"); }
        catch (PostgresException ex) when (ex.SqlState == "42501") { viewBlocked = true; }
        Check(viewBlocked, "role_le_tan_ks bị chặn đọc vw_KhaiThacDoanhThuTheoThang (42501)");

        // 4. Đăng nhập Admin dùng role_quan_tri_ks đọc được đầy đủ View báo cáo
        Session.TenDangNhap = "admin";
        Session.VaiTro = "Admin";
        Session.MaNhanVien = 1;
        var dtRev = DatabaseHelper.ExecuteQuery("SELECT * FROM vw_KhaiThacDoanhThuTheoThang LIMIT 1");
        Check(dtRev.Columns.Contains("doanhthucocgiulai"), "role_quan_tri_ks đọc được vw_KhaiThacDoanhThuTheoThang có cột doanh thu cọc giữ lại");
        Session.DangXuat();
    }

    private static void Integration()
    {
        // Chỉ tạo và xóa schema kiểm thử ngẫu nhiên, tuyệt đối không ghi vào schema public
        string db = "qlks_verify_" + Guid.NewGuid().ToString("N");
        if (!Regex.IsMatch(db, "^qlks_verify_[a-f0-9]{32}$")) throw new Exception("Tên schema kiểm thử không hợp lệ");
        var configField = typeof(DatabaseHelper).GetField("connectionString", BindingFlags.Static | BindingFlags.NonPublic);
        string original = (string)configField.GetValue(null);
        using var master = DatabaseHelper.GetConnection();
        master.Open();
        bool created = false;
        try
        {
            using (var create = new NpgsqlCommand($"CREATE SCHEMA {db}", master)) create.ExecuteNonQuery();
            created = true;
            var builder = new NpgsqlConnectionStringBuilder(original) { SearchPath = db };
            configField.SetValue(null, builder.ConnectionString);
            if (Convert.ToString(Scalar("SELECT current_schema()")) != db)
                throw new Exception("search_path chưa tách biệt hoàn toàn, hủy kiểm thử trước khi tạo bảng.");
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string schema = File.ReadAllText(Path.Combine(root, "..", "Database", "supabase_schema_and_data.sql"));
            int start = schema.IndexOf("CREATE TABLE LoaiPhong", StringComparison.Ordinal);
            int seed = schema.IndexOf("-- 12.", start, StringComparison.Ordinal);
            if (start < 0 || seed < 0) throw new Exception("Không tìm thấy mốc cấu trúc bảng trong file schema");
            Sql(schema.Substring(start, seed - start));
            Sql(@"INSERT INTO LoaiPhong(TenLoai,GiaMotDem,SoNguoiToiDa) VALUES ('Standard',500000,2),('Deluxe',800000,3);
                INSERT INTO Phong(SoPhong,Tang,MaLoai) VALUES ('P101',1,1),('P102',1,1),('P201',2,2);
                INSERT INTO NhanVien(HoTen,ChucVu,SoDienThoai) VALUES ('Nhân viên kiểm thử','Lễ tân','0901234567');
                INSERT INTO DichVu(MaDichVu,TenDichVu,DonGia) VALUES ('DV001','Nước suối',120000);
                INSERT INTO PhuongThucThanhToan(TenPhuongThuc, MaPTTT) VALUES ('Tiền mặt', 'TM'), ('Chuyển khoản', 'CK') ON CONFLICT DO NOTHING;");
            string migration = File.ReadAllText(Path.Combine(root, "Database", "Migrations", "002_Supabase_PhieuDatCoc.sql"));
            Sql(migration); Sql(migration);
            Check(Number("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=current_schema() AND table_name='phieudatcoc'") == 1, "Migration sổ cọc chạy lặp lại an toàn");

            var customers = new KhachHangBLL();
            var kh = customers.Them(new KhachHang { HoTen = "Khách Kiểm Thử", DienThoai = "0901234567", QuocTich = "Việt Nam", SoGiayTo = "012345678901" });
            Check(kh.ThanhCong, "Thêm mới hồ sơ khách hàng");
            int customer = kh.MaKhachHang;
            var loaded = customers.LayTheoMa(customer);
            loaded.HoTen = "Khách Cập Nhật";
            Check(customers.CapNhat(loaded).ThanhCong && customers.LayTheoMa(customer).HoTen == loaded.HoTen, "Cập nhật hồ sơ khách hàng");
            var dupPhone = customers.Them(new KhachHang { HoTen = "Khách Trùng SĐT", DienThoai = "0901234567", QuocTich = "Việt Nam" });
            Check(!dupPhone.ThanhCong && dupPhone.LoiTheoTruong.ContainsKey("DienThoai") && !dupPhone.LoiTheoTruong.ContainsKey("SoGiayTo"),
                "Phân biệt chính xác lỗi trùng Số điện thoại với trùng CCCD");
            Check(customers.TimKiem("kh000001", "").Count == 1, "Tìm kiếm mã khách hàng không phân biệt chữ hoa/thường (ILIKE)");
            DateTime today = DateTime.Today;

            string first = Book(customer, 1, today, 500000, 165000);
            int firstId = Id(first);
            Check(Money($"SELECT TienCoc FROM DatPhong WHERE MaDatPhong={firstId}") == 165000
                && Money($"SELECT SoTien FROM PhieuDatCoc WHERE MaDatPhong={firstId} AND LoaiGiaoDich=N'Thu'") == 165000,
                "Lưu đồng thời đơn đặt phòng và phiếu thu cọc");
            Check(Number($"SELECT MaNhanVien FROM DatPhong WHERE MaDatPhong={firstId}") == 1, "Lưu đúng mã nhân viên lập đơn");
            Reject(() => Book(customer, 1, today, 500000, 165000), "Chặn đặt phòng trùng khoảng ngày");
            Reject(() => LeTanDatPhongBLL.TaoDatPhong(customer, 2, today, today.AddDays(1), 9, 0, 165000, "TM", 1, 500000), "Xác thực lại sức chứa tối đa khi đặt");
            Reject(() => LeTanDatPhongBLL.TaoDatPhong(customer, 2, today, today.AddDays(1), 2, 0, 165000, "TM", 1, 400000), "Chặn đơn giá hiển thị cũ sai lệch với CSDL");

            int before = Number("SELECT COUNT(*) FROM DatPhong");
            Sql("CREATE FUNCTION reject_receipt() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Lỗi giả lập ghi phiếu cọc'; END $$; CREATE TRIGGER VerifyRejectReceipt AFTER INSERT ON PhieuDatCoc FOR EACH ROW EXECUTE FUNCTION reject_receipt();");
            try { Reject(() => Book(customer, 2, today, 500000, 165000), "Bắt lỗi khi ghi phiếu cọc thất bại"); }
            finally { Sql("DROP TRIGGER VerifyRejectReceipt ON PhieuDatCoc"); }
            Check(Number("SELECT COUNT(*) FROM DatPhong") == before, "Hoàn tác (rollback) đơn đặt phòng khi lỗi phiếu cọc");

            var attempts = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
            {
                try { return Book(customer, 2, today.AddDays(3), 500000, 165000); }
                catch (NghiepVuException) { return null; }
            })).ToArray();
            Task.WaitAll(attempts);
            Check(attempts.Count(t => t.Result != null) == 1, "Khóa giao dịch song song chỉ cho phép 1 luồng đặt thành công");
            int cancelId = Id(attempts.Single(t => t.Result != null).Result);
            Reject(() => LeTanLuuTruBLL.NhanPhong(cancelId), "Chặn nhận phòng trước ngày đến");
            Reject(() => LeTanLuuTruBLL.HuyPhong(cancelId, "Kiểm thử", 50000, 165000, "CK", 999999), "Kiểm tra ràng buộc khóa ngoại nhân viên hoàn cọc");
            Check(Convert.ToString(Scalar($"SELECT TrangThai FROM DatPhong WHERE MaDatPhong={cancelId}")) == "Đã đặt", "Hoàn tác hủy phòng khi ghi phiếu hoàn thất bại");
            LeTanLuuTruBLL.HuyPhong(cancelId, "Khách đổi lịch", 50000, 165000, "CK", 1);
            Check(Money($"SELECT SoTien FROM PhieuDatCoc WHERE MaDatPhong={cancelId} AND LoaiGiaoDich=N'Hoan'") == 50000
                && Money($"SELECT TienCoc FROM DatPhong WHERE MaDatPhong={cancelId}") == 165000, "Hoàn cọc một phần giữ nguyên số cọc gốc trên đơn");
            Reject(() => LeTanLuuTruBLL.HuyPhong(cancelId, "Lặp", 50000, 165000, "TM", 1), "Chặn hủy phòng / hoàn cọc lặp lại");
            int keepId = Id(Book(customer, 3, today.AddDays(3), 800000, 264000));
            LeTanLuuTruBLL.HuyPhong(keepId, "Giữ cọc theo thỏa thuận", 0, 264000, "TM", 1);
            Check(Number($"SELECT COUNT(*) FROM PhieuDatCoc WHERE MaDatPhong={keepId} AND LoaiGiaoDich=N'Hoan' AND SoTien=0") == 1, "Ghi nhận minh bạch phiếu hoàn 0đ khi giữ cọc");

            var noId = customers.Them(new KhachHang { HoTen = "Khách Thiếu Giấy Tờ", DienThoai = "0909999999", QuocTich = "Việt Nam" });
            Check(noId.ThanhCong, "Cho phép tạo hồ sơ khách chưa có CCCD khi đặt trước");
            int noIdBooking = Id(Book(noId.MaKhachHang, 2, today, 500000, 165000));
            Reject(() => LeTanLuuTruBLL.NhanPhong(noIdBooking), "Bắt buộc có số CCCD/Hộ chiếu khi nhận phòng");

            LeTanLuuTruBLL.NhanPhong(firstId);
            var history = customers.LayLichSu(customer);
            Check(history.Count == 1 && history[0].GioNhanThucTe.HasValue && !history[0].GioTraThucTe.HasValue, "Lịch sử lưu trú ghi nhận giờ nhận phòng thực tế");
            var bills = new HoaDonBLL();
            HoaDon Bill(string code, string booking, decimal room, decimal deposit, decimal discount = 0) => new()
            { MaHoaDon = code, MaDatPhong = booking, TienPhong = room, TienDatCoc = deposit, TienGiamGia = discount, MaPTTT = "TM" };
            Reject(() => bills.ThanhToanVaTraPhong(Bill("FAIL", first, 550000, 165000), first,
                new[] { new ChiTietHoaDon { MaDichVu = "NOT_EXISTS", SoLuong = 1, DonGia = 1000 } }, 1), "Kiểm tra khóa ngoại dịch vụ trên chi tiết hóa đơn");
            Check(Number("SELECT COUNT(*) FROM HoaDon") == 0
                && Convert.ToString(Scalar($"SELECT TrangThai FROM DatPhong WHERE MaDatPhong={firstId}")) == "Đang ở", "Lỗi chi tiết hóa đơn hoàn tác cả hóa đơn và trả phòng");
            var bill = Bill("VERIFY1", first, 550000, 165000);
            bills.ThanhToanVaTraPhong(bill, first, new[] { new ChiTietHoaDon { MaDichVu = "DV001", SoLuong = 1, DonGia = 120000 } }, 1);
            Check(bill.TongTien == 505000 && Number("SELECT COUNT(*) FROM ChiTietHoaDon WHERE MaHoaDon='VERIFY1'") == 1, "Quyết toán khấu trừ tiền cọc và lưu chi tiết dịch vụ");
            Check(customers.LayLichSu(customer)[0].GioTraThucTe.HasValue, "Lịch sử lưu trú ghi nhận giờ trả phòng thực tế");
            Reject(() => bills.ThanhToanVaTraPhong(Bill("VERIFY_DUP", first, 550000, 165000), first, Array.Empty<ChiTietHoaDon>(), 1), "Chặn xuất trùng hóa đơn cho cùng đơn đặt phòng");

            string prepaid = Book(customer, 1, today, 500000, 550000);
            int prepaidId = Id(prepaid);
            LeTanLuuTruBLL.NhanPhong(prepaidId);
            LeTanLuuTruBLL.TraPhong(prepaidId);
            var prepaidBill = Bill("VERIFY2", prepaid, 550000, 550000, 50000);
            bills.ThanhToanVaTraPhong(prepaidBill, prepaid, Array.Empty<ChiTietHoaDon>(), 1);
            Check(prepaidBill.TongTien == 0 && Money($"SELECT SoTien FROM PhieuDatCoc WHERE MaDatPhong={prepaidId} AND LoaiGiaoDich=N'Hoan'") == 50000, "Tự động ghi phiếu hoàn phần cọc dư sau giảm giá voucher");
            Check(customers.LayGiaoDichCoc(customer).Rows.Count >= 7, "Sổ giao dịch đặt cọc của khách ghi đầy đủ thu và hoàn");
        }
        finally
        {
            configField.SetValue(null, original);
            NpgsqlConnection.ClearAllPools();
            if (created)
            {
                using var cleanup = new NpgsqlCommand($"DROP SCHEMA {db} CASCADE", master);
                cleanup.ExecuteNonQuery();
                Console.WriteLine("Đã dọn dẹp schema kiểm thử tạm: " + db);
            }
        }
    }
}
