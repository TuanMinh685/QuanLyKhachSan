-- ============================================================================
-- SCRIPT BẢO MẬT MỨC DÒNG (RLS), VIEW SECURITY INVOKER & INDEX KHÓA NGOẠI
-- Đồ án Quản Lý Khách Sạn An Nhiên (PostgreSQL / Supabase)
-- ============================================================================

-- 0. Khởi tạo các Role nghiệp vụ nếu chưa có và cho phép tài khoản quản trị chuyển phiên kiểm thử (SET ROLE)
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'role_quan_tri_ks') THEN
        CREATE ROLE role_quan_tri_ks WITH LOGIN NOBYPASSRLS;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'role_le_tan_ks') THEN
        CREATE ROLE role_le_tan_ks WITH LOGIN NOBYPASSRLS;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'role_xac_thuc_ks') THEN
        CREATE ROLE role_xac_thuc_ks WITH LOGIN NOBYPASSRLS;
    END IF;
    EXECUTE format('GRANT role_quan_tri_ks, role_le_tan_ks, role_xac_thuc_ks TO %I', current_user);
END $$;

CREATE SCHEMA IF NOT EXISTS extensions;
GRANT USAGE ON SCHEMA extensions TO PUBLIC, role_quan_tri_ks, role_le_tan_ks;
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace
        WHERE e.extname = 'btree_gist' AND n.nspname = 'public'
    ) THEN
        ALTER EXTENSION btree_gist SET SCHEMA extensions;
    END IF;
END $$;

-- 1. Bật RLS (Row Level Security) và thiết lập Policy phân quyền theo Role xác thực
--    (Chặn truy cập trái phép từ role ẩn danh 'anon', chỉ cho phép kết nối xác thực của hệ thống)

-- 1.1 Bảng danh mục cấu hình (Admin toàn quyền; Lễ tân & Kết nối ứng dụng được phép đọc/tác nghiệp)
ALTER TABLE loaiphong ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap loaiphong" ON loaiphong;
DROP POLICY IF EXISTS "rls_loaiphong_role_policy" ON loaiphong;
CREATE POLICY "rls_loaiphong_role_policy" ON loaiphong FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'));

ALTER TABLE phong ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap phong" ON phong;
DROP POLICY IF EXISTS "rls_phong_role_policy" ON phong;
CREATE POLICY "rls_phong_role_policy" ON phong FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

ALTER TABLE dichvu ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap dichvu" ON dichvu;
DROP POLICY IF EXISTS "rls_dichvu_role_policy" ON dichvu;
CREATE POLICY "rls_dichvu_role_policy" ON dichvu FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'));

ALTER TABLE phuongthucthanhtoan ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap phuongthucthanhtoan" ON phuongthucthanhtoan;
DROP POLICY IF EXISTS "rls_phuongthucthanhtoan_role_policy" ON phuongthucthanhtoan;
CREATE POLICY "rls_phuongthucthanhtoan_role_policy" ON phuongthucthanhtoan FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'));

ALTER TABLE voucher ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap voucher" ON voucher;
DROP POLICY IF EXISTS "rls_voucher_role_policy" ON voucher;
CREATE POLICY "rls_voucher_role_policy" ON voucher FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

-- 1.2 Bảng giao dịch lễ tân (KhachHang, DatPhong, HoaDon, ChiTietHoaDon, PhieuDatCoc)
ALTER TABLE khachhang ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap khachhang" ON khachhang;
DROP POLICY IF EXISTS "rls_khachhang_role_policy" ON khachhang;
CREATE POLICY "rls_khachhang_role_policy" ON khachhang FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

ALTER TABLE datphong ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap datphong" ON datphong;
DROP POLICY IF EXISTS "rls_datphong_role_policy" ON datphong;
CREATE POLICY "rls_datphong_role_policy" ON datphong FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

ALTER TABLE hoadon ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap hoadon" ON hoadon;
DROP POLICY IF EXISTS "rls_hoadon_role_policy" ON hoadon;
CREATE POLICY "rls_hoadon_role_policy" ON hoadon FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

ALTER TABLE chitiethoadon ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap chitiethoadon" ON chitiethoadon;
DROP POLICY IF EXISTS "rls_chitiethoadon_role_policy" ON chitiethoadon;
CREATE POLICY "rls_chitiethoadon_role_policy" ON chitiethoadon FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

ALTER TABLE phieudatcoc ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "rls_phieudatcoc_role_policy" ON phieudatcoc;
CREATE POLICY "rls_phieudatcoc_role_policy" ON phieudatcoc FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

-- 1.3 Bảng nhân sự, tài khoản & nhật ký bảo mật (Phân quyền chặt cho Quản trị hệ thống)
ALTER TABLE nhanvien ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap nhanvien" ON nhanvien;
DROP POLICY IF EXISTS "rls_nhanvien_role_policy" ON nhanvien;
CREATE POLICY "rls_nhanvien_role_policy" ON nhanvien FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'));

ALTER TABLE taikhoan ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Cho phep tat ca truy cap taikhoan" ON taikhoan;
DROP POLICY IF EXISTS "rls_taikhoan_admin_policy" ON taikhoan;
CREATE POLICY "rls_taikhoan_admin_policy" ON taikhoan FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'));

ALTER TABLE nhatkyhethong ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "rls_nhatkyhethong_role_policy" ON nhatkyhethong;
CREATE POLICY "rls_nhatkyhethong_role_policy" ON nhatkyhethong FOR ALL
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'))
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks'));

ALTER TABLE nhatkybaomat ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "rls_nhatkybaomat_role_policy" ON nhatkybaomat;
DROP POLICY IF EXISTS "rls_nhatkybaomat_insert_policy" ON nhatkybaomat;
CREATE POLICY "rls_nhatkybaomat_role_policy" ON nhatkybaomat FOR SELECT
    USING (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks'));
CREATE POLICY "rls_nhatkybaomat_insert_policy" ON nhatkybaomat FOR INSERT
    WITH CHECK (current_user IN ('postgres', 'service_role', 'role_quan_tri_ks', 'role_le_tan_ks', 'role_xac_thuc_ks'));

-- 2. Thiết lập Security Invoker cho toàn bộ View để thực thi đúng quyền RLS của người gọi
ALTER VIEW IF EXISTS vw_letankhachhangtongquan SET (security_invoker = true);
ALTER VIEW IF EXISTS vw_khaithacdoanhthutheothang SET (security_invoker = true);
ALTER VIEW IF EXISTS vw_khaithaccongsuatloaiphong SET (security_invoker = true);
ALTER VIEW IF EXISTS vw_khaithactopdichvu SET (security_invoker = true);
ALTER VIEW IF EXISTS vw_khaithackhachhangvip SET (security_invoker = true);
ALTER VIEW IF EXISTS vw_khaithacdashboardtonghop SET (security_invoker = true);

-- 3. Tạo chỉ mục cho các cột khóa ngoại
DROP INDEX IF EXISTS public.ux_voucher_code;
DROP INDEX IF EXISTS public.ix_chitiethoadon_mahoadon;
DROP INDEX IF EXISTS public.ix_datphong_maphong;
DROP INDEX IF EXISTS public.ix_phieudatcoc_madatphong;
DROP INDEX IF EXISTS public.ix_taikhoan_manhanvien;

CREATE INDEX IF NOT EXISTS ix_khachhang_sdt_hoten ON khachhang(sodienthoai, hoten);

CREATE INDEX IF NOT EXISTS ix_chitiethoadon_madichvu ON chitiethoadon(madichvu);
CREATE INDEX IF NOT EXISTS ix_datphong_makh ON datphong(makh);
CREATE INDEX IF NOT EXISTS ix_datphong_manhanvien ON datphong(manhanvien);
CREATE INDEX IF NOT EXISTS ix_hoadon_madatphong ON hoadon(madatphong);
CREATE INDEX IF NOT EXISTS ix_hoadon_mapttt ON hoadon(mapttt);
CREATE INDEX IF NOT EXISTS ix_hoadon_mavoucher ON hoadon(mavoucher);
CREATE INDEX IF NOT EXISTS ix_phong_maloai ON phong(maloai);
CREATE INDEX IF NOT EXISTS ix_phieudatcoc_manhanvien ON phieudatcoc(manhanvien);

-- 4. Phân quyền truy cập theo vai trò nghiệp vụ
REVOKE ALL PRIVILEGES ON ALL TABLES IN SCHEMA public FROM anon, authenticated;
REVOKE ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA public FROM anon, authenticated;
REVOKE EXECUTE ON ALL ROUTINES IN SCHEMA public FROM PUBLIC, anon, authenticated;

GRANT USAGE ON SCHEMA public TO role_quan_tri_ks;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA public TO role_quan_tri_ks;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA public TO role_quan_tri_ks;
GRANT EXECUTE ON ALL ROUTINES IN SCHEMA public TO role_quan_tri_ks;

REVOKE ALL ON ALL TABLES IN SCHEMA public FROM role_le_tan_ks;
GRANT USAGE ON SCHEMA public TO role_le_tan_ks;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO role_le_tan_ks;
GRANT SELECT ON LoaiPhong, DichVu, PhuongThucThanhToan, NhanVien TO role_le_tan_ks;
GRANT SELECT, UPDATE (TinhTrang) ON Phong TO role_le_tan_ks;
GRANT SELECT, INSERT, UPDATE ON DatPhong, KhachHang, PhieuDatCoc TO role_le_tan_ks;
GRANT SELECT, INSERT, UPDATE ON HoaDon TO role_le_tan_ks;
GRANT SELECT, INSERT, UPDATE, DELETE ON ChiTietHoaDon TO role_le_tan_ks;
GRANT SELECT, UPDATE (SoLuong, TrangThai) ON Voucher TO role_le_tan_ks;
GRANT SELECT, INSERT ON NhatKyHeThong TO role_le_tan_ks;
GRANT INSERT ON NhatKyBaoMat TO role_le_tan_ks;
GRANT SELECT ON vw_LeTanKhachHangTongQuan, vw_KhaiThacDashboardTongHop TO role_le_tan_ks;
GRANT EXECUTE ON FUNCTION fn_TimPhongTrong(DATE, DATE, INT, INT), fn_TinhToanChiPhiDatPhong(NUMERIC, DATE, DATE, INT, INT, NUMERIC) TO role_le_tan_ks;
GRANT EXECUTE ON PROCEDURE sp_ThucHienCheckIn(INT, INT), sp_ThucHienCheckOut(INT, VARCHAR, INT, VARCHAR, INT, JSONB, NUMERIC, NUMERIC, NUMERIC) TO role_le_tan_ks;

CREATE OR REPLACE FUNCTION public.fn_xacthucdangnhap(p_tendangnhap VARCHAR)
RETURNS TABLE(matkhau VARCHAR, vaitro VARCHAR, manhanvien INT)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    RETURN QUERY
    SELECT tk.MatKhau, tk.VaiTro, tk.MaNhanVien
    FROM public.TaiKhoan tk
    JOIN public.NhanVien nv ON nv.MaNhanVien = tk.MaNhanVien
    WHERE tk.TenDangNhap = btrim(p_tendangnhap)
      AND nv.TrangThai = 'Đang làm việc'
    LIMIT 1;
END;
$$;

REVOKE ALL ON FUNCTION public.fn_xacthucdangnhap(VARCHAR) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.fn_xacthucdangnhap(VARCHAR) TO role_xac_thuc_ks, role_le_tan_ks, role_quan_tri_ks;

CREATE OR REPLACE FUNCTION public.fn_kiemtrakhoataikhoan(p_tendangnhap VARCHAR)
RETURNS TABLE(bikhoa BOOLEAN, conlaigiay INT)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_NowVN TIMESTAMP := (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh');
    v_LastLock TIMESTAMP;
    v_LastSuccess TIMESTAMP;
    v_Rem INT;
BEGIN
    IF p_tendangnhap IS NULL OR btrim(p_tendangnhap) = '' THEN
        RETURN QUERY SELECT FALSE, 0;
        RETURN;
    END IF;

    SELECT MAX(ThoiGian) INTO v_LastSuccess
    FROM public.NhatKyBaoMat
    WHERE lower(TaiKhoan) = lower(btrim(p_tendangnhap))
      AND HanhDong IN ('DANG_NHAP_THANH_CONG', 'MO_KHOA_CA_TRUC');

    SELECT MAX(ThoiGian) INTO v_LastLock
    FROM public.NhatKyBaoMat
    WHERE lower(TaiKhoan) = lower(btrim(p_tendangnhap))
      AND HanhDong IN ('KHOA_TAM_THOI', 'KHOA_TAI_KHOAN_TAM_THOI')
      AND ThoiGian >= v_NowVN - INTERVAL '5 minutes'
      AND (v_LastSuccess IS NULL OR ThoiGian > v_LastSuccess);

    IF v_LastLock IS NOT NULL THEN
        v_Rem := GREATEST(1, CEIL(EXTRACT(EPOCH FROM ((v_LastLock + INTERVAL '5 minutes') - v_NowVN)))::INT);
        RETURN QUERY SELECT TRUE, v_Rem;
    ELSE
        RETURN QUERY SELECT FALSE, 0;
    END IF;
END;
$$;

REVOKE ALL ON FUNCTION public.fn_kiemtrakhoataikhoan(VARCHAR) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.fn_kiemtrakhoataikhoan(VARCHAR) TO role_xac_thuc_ks, role_le_tan_ks, role_quan_tri_ks;

REVOKE ALL ON ALL TABLES IN SCHEMA public FROM role_xac_thuc_ks;
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM role_xac_thuc_ks;
GRANT USAGE ON SCHEMA public TO role_xac_thuc_ks;
GRANT INSERT ON public.NhatKyBaoMat TO role_xac_thuc_ks;
GRANT USAGE, SELECT ON SEQUENCE public.nhatkybaomat_manhatky_seq TO role_xac_thuc_ks;

CREATE OR REPLACE PROCEDURE public.sp_CapNhatMatKhauCaNhan(
    p_TenDangNhap VARCHAR,
    p_MatKhauBam  VARCHAR
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    IF p_TenDangNhap IS NULL OR btrim(p_TenDangNhap) = '' OR p_MatKhauBam IS NULL OR btrim(p_MatKhauBam) = '' THEN
        RAISE EXCEPTION 'Thông tin cập nhật mật khẩu không hợp lệ!';
    END IF;

    UPDATE public.TaiKhoan tk
    SET MatKhau = p_MatKhauBam
    FROM public.NhanVien nv
    WHERE tk.MaNhanVien = nv.MaNhanVien
      AND tk.TenDangNhap = btrim(p_TenDangNhap)
      AND nv.TrangThai = 'Đang làm việc';

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Tài khoản "%" không tồn tại hoặc nhân sự đã ngừng làm việc!', btrim(p_TenDangNhap);
    END IF;
END;
$$;

REVOKE ALL ON PROCEDURE public.sp_CapNhatMatKhauCaNhan(VARCHAR, VARCHAR) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON PROCEDURE public.sp_CapNhatMatKhauCaNhan(VARCHAR, VARCHAR) TO role_le_tan_ks, role_quan_tri_ks;

ALTER ROLE role_xac_thuc_ks SET TimeZone = 'Asia/Ho_Chi_Minh';
ALTER ROLE role_le_tan_ks   SET TimeZone = 'Asia/Ho_Chi_Minh';
ALTER ROLE role_quan_tri_ks SET TimeZone = 'Asia/Ho_Chi_Minh';

-- 5. Cố định search_path = public, pg_temp cho toàn bộ Function & Procedure trên schema public (đạt 0 cảnh báo Supabase Security Advisor)
DO $$
DECLARE
    r RECORD;
BEGIN
    FOR r IN
        SELECT p.oid::regprocedure AS sig, p.prokind
        FROM pg_proc p
        JOIN pg_namespace n ON n.oid = p.pronamespace
        WHERE n.nspname = 'public'
          AND pg_get_userbyid(p.proowner) = current_user
          AND NOT EXISTS (
              SELECT 1 FROM pg_depend d
              WHERE d.classid = 'pg_proc'::regclass AND d.objid = p.oid AND d.deptype = 'e'
          )
    LOOP
        IF r.prokind = 'p' THEN
            EXECUTE format('ALTER PROCEDURE %s SET search_path = public, pg_temp', r.sig);
        ELSE
            EXECUTE format('ALTER FUNCTION %s SET search_path = public, pg_temp', r.sig);
        END IF;
    END LOOP;
END $$;

-- 6. Đảm bảo ChiTietHoaDon.MaHoaDon có ON UPDATE CASCADE ON DELETE CASCADE trên public
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        WHERE t.relnamespace = 'public'::regnamespace
          AND t.relname = 'chitiethoadon' AND c.contype = 'f'
          AND c.confrelid = 'public.hoadon'::regclass
          AND c.confupdtype <> 'c'
    ) THEN
        EXECUTE (
            SELECT 'ALTER TABLE public.ChiTietHoaDon DROP CONSTRAINT ' || quote_ident(c.conname)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            WHERE t.relnamespace = 'public'::regnamespace
              AND t.relname = 'chitiethoadon' AND c.contype = 'f'
              AND c.confrelid = 'public.hoadon'::regclass
            LIMIT 1
        );
        ALTER TABLE public.ChiTietHoaDon
        ADD CONSTRAINT fk_chitiethoadon_hoadon
        FOREIGN KEY (MaHoaDon) REFERENCES public.HoaDon(MaHoaDon)
        ON UPDATE CASCADE ON DELETE CASCADE;
    END IF;
END $$;
