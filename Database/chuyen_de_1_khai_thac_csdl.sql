-- ============================================================================
-- TRƯỜNG ĐẠI HỌC VĂN HIẾN - KHOA CÔNG NGHỆ THÔNG TIN
-- HỌC PHẦN: CHUYÊN ĐỀ 1: KHAI THÁC HỆ CƠ SỞ DỮ LIỆU (MÃ HP: INT51309 - 6 TÍN CHỈ)
-- GIẢNG VIÊN HƯỚNG DẪN: THẦY LƯƠNG THÁI HIỀN
-- ĐỀ TÀI: KHAI THÁC & QUẢN TRỊ CSDL HỆ THỐNG QUẢN LÝ KHÁCH SẠN AN NHIÊN
-- HỆ QUẢN TRỊ CSDL: POSTGRESQL 15+ / SUPABASE
-- ============================================================================

-- ============================================================================
-- PHẦN 1: BỔ SUNG CẤU TRÚC PHỤ TRỢ & CHUẨN HÓA RÀNG BUỘC TOÀN VẸN (SCHEMA FIXES)
-- ============================================================================
CREATE SCHEMA IF NOT EXISTS extensions;
CREATE EXTENSION IF NOT EXISTS btree_gist;
SELECT set_config('search_path', current_schema() || ', extensions', false);

-- 1.1 Bảng lưu lịch sử biến động nghiệp vụ
CREATE TABLE IF NOT EXISTS NhatKyHeThong (
    MaNhatKy        SERIAL PRIMARY KEY,
    LoaiHanhDong    VARCHAR(50)   NOT NULL, -- 'CHECK_IN', 'CHECK_OUT', 'DAT_PHONG', 'HUY_PHONG', 'AP_VOUCHER'
    BangTacDong     VARCHAR(50)   NOT NULL,
    KhoaChinh       VARCHAR(50)   NOT NULL,
    GiaTriCu        TEXT          NULL,
    GiaTriMoi       TEXT          NULL,
    NguoiThucHien   VARCHAR(100)  DEFAULT CURRENT_USER,
    ThoiGian        TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    MoTaChiTiet     TEXT          NULL
);

-- 1.2 Bảng nhật ký bảo mật phục vụ BaoMatHelper.GhiNhatKy trong ứng dụng C#
CREATE TABLE IF NOT EXISTS NhatKyBaoMat (
    MaNhatKy        SERIAL PRIMARY KEY,
    TaiKhoan        VARCHAR(50)   NOT NULL,
    HanhDong        VARCHAR(100)  NOT NULL,
    ChiTiet         TEXT          NULL,
    MayTram         VARCHAR(100)  NULL,
    ThoiGian        TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 1.3 Bảng quản lý sổ phiếu đặt cọc và hoàn cọc
CREATE TABLE IF NOT EXISTS PhieuDatCoc (
    MaPhieu         SERIAL PRIMARY KEY,
    MaDatPhong      INT           NOT NULL REFERENCES DatPhong(MaDatPhong) ON DELETE CASCADE,
    LoaiGiaoDich    VARCHAR(10)   NOT NULL CHECK (LoaiGiaoDich IN ('Thu', 'Hoan')),
    SoTien          NUMERIC(18,2) NOT NULL CHECK (SoTien >= 0),
    PhuongThuc      VARCHAR(10)   NOT NULL DEFAULT 'TM',
    MaNhanVien      INT           NULL REFERENCES NhanVien(MaNhanVien),
    NgayGiaoDich    TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    GhiChu          VARCHAR(200)  NULL,
    CONSTRAINT uq_phieudatcoc_don_loai UNIQUE (MaDatPhong, LoaiGiaoDich)
);

-- Đảm bảo bảng PhieuDatCoc hiện hữu cũng có ràng buộc UNIQUE (MaDatPhong, LoaiGiaoDich) cho ON CONFLICT
WITH dup_pdc AS (
    SELECT MaPhieu,
           ROW_NUMBER() OVER (PARTITION BY MaDatPhong, LoaiGiaoDich ORDER BY MaPhieu DESC) AS rn
    FROM PhieuDatCoc
)
DELETE FROM PhieuDatCoc p
USING dup_pdc d
WHERE p.MaPhieu = d.MaPhieu AND d.rn > 1;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_index i
        JOIN pg_class c ON c.oid = i.indrelid
        WHERE c.relnamespace = current_schema()::regnamespace
          AND c.relname = 'phieudatcoc'
          AND i.indisunique
          AND i.indnatts = 2
    ) THEN
        ALTER TABLE PhieuDatCoc ADD CONSTRAINT uq_phieudatcoc_don_loai UNIQUE (MaDatPhong, LoaiGiaoDich);
    END IF;
END $$;

-- 1.4 Bổ sung cột GioTraThucTe / GioNhanThucTe nếu bảng cũ chưa có
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'datphong' AND column_name = 'gionhanthucte') THEN
        ALTER TABLE DatPhong ADD COLUMN GioNhanThucTe TIMESTAMP NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'datphong' AND column_name = 'giotrathucte') THEN
        ALTER TABLE DatPhong ADD COLUMN GioTraThucTe TIMESTAMP NULL;
    END IF;
END $$;

-- 1.5 Chuẩn hóa từ điển trạng thái phòng (Phong.TinhTrang chỉ nhận 'Hoạt động' hoặc 'Bảo trì')
UPDATE Phong
SET TinhTrang = 'Hoạt động'
WHERE TinhTrang NOT IN ('Hoạt động', 'Bảo trì');

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        WHERE t.relnamespace = current_schema()::regnamespace
          AND t.relname = 'phong'
          AND LOWER(c.conname) = 'ck_phong_tinhtrang'
    ) THEN
        ALTER TABLE Phong ADD CONSTRAINT ck_phong_tinhtrang CHECK (TinhTrang IN ('Hoạt động', 'Bảo trì'));
    END IF;
END $$;

-- 1.6 Chuẩn hóa bảng PhuongThucThanhToan (thêm cột mã viết tắt MaPTTT) và tạo FK từ HoaDon
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'phuongthucthanhtoan' AND column_name = 'mapttt') THEN
        ALTER TABLE PhuongThucThanhToan ADD COLUMN MaPTTT VARCHAR(10);
    END IF;
END $$;

UPDATE PhuongThucThanhToan SET MaPTTT = 'TM'       WHERE TenPhuongThuc ILIKE '%Tiền mặt%' AND MaPTTT IS NULL;
UPDATE PhuongThucThanhToan SET MaPTTT = 'VNPAY'    WHERE TenPhuongThuc ILIKE '%VNPAY%' AND MaPTTT IS NULL;
UPDATE PhuongThucThanhToan SET MaPTTT = 'MOMO'     WHERE TenPhuongThuc ILIKE '%MoMo%' AND MaPTTT IS NULL;
UPDATE PhuongThucThanhToan SET MaPTTT = 'APPLEPAY' WHERE TenPhuongThuc ILIKE '%Apple%' AND MaPTTT IS NULL;
UPDATE PhuongThucThanhToan SET MaPTTT = 'CK'       WHERE TenPhuongThuc ILIKE '%Chuyển khoản%' AND MaPTTT IS NULL;
UPDATE PhuongThucThanhToan SET MaPTTT = 'POS'      WHERE TenPhuongThuc ILIKE '%Thẻ%' AND MaPTTT IS NULL;
UPDATE PhuongThucThanhToan SET MaPTTT = 'PT' || MaPhuongThuc::TEXT WHERE MaPTTT IS NULL;

-- Khử trùng MaPTTT nếu có nhiều dòng cùng loại trên CSDL hiện hành
WITH dup_pt AS (
    SELECT MaPhuongThuc, MaPTTT,
           ROW_NUMBER() OVER (PARTITION BY MaPTTT ORDER BY MaPhuongThuc) AS rn
    FROM PhuongThucThanhToan
)
UPDATE PhuongThucThanhToan pt
SET MaPTTT = 'PT' || pt.MaPhuongThuc::TEXT
FROM dup_pt d
WHERE pt.MaPhuongThuc = d.MaPhuongThuc AND d.rn > 1;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_index i
        JOIN pg_class c ON c.oid = i.indrelid
        JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = ANY(i.indkey)
        WHERE c.relnamespace = current_schema()::regnamespace
          AND c.relname = 'phuongthucthanhtoan'
          AND i.indisunique AND i.indnatts = 1 AND a.attname = 'mapttt'
    ) THEN
        ALTER TABLE PhuongThucThanhToan ADD CONSTRAINT uq_phuongthucthanhtoan_mapttt UNIQUE (MaPTTT);
    END IF;
END $$;

INSERT INTO PhuongThucThanhToan (MaPTTT, TenPhuongThuc, MoTa, KichHoat)
SELECT v.MaPTTT, v.TenPhuongThuc, v.MoTa, TRUE
FROM (VALUES
    ('TM',       'Tiền mặt',              'Thanh toán tiền mặt tại quầy lễ tân'),
    ('CK',       'Chuyển khoản',          'Chuyển khoản ngân hàng nội địa'),
    ('POS',      'Thẻ',                   'Quẹt thẻ ngân hàng qua máy POS'),
    ('VNPAY',    'VNPAY-QR',              'Quét mã QR cổng VNPAY chuẩn EMVCo'),
    ('MOMO',     'Ví MoMo',               'Thanh toán qua ví điện tử MoMo QR'),
    ('APPLEPAY', 'Apple Pay Contactless', 'Thanh toán chạm NFC Apple Pay')
) AS v(MaPTTT, TenPhuongThuc, MoTa)
WHERE NOT EXISTS (
    SELECT 1 FROM PhuongThucThanhToan pt
    WHERE pt.MaPTTT = v.MaPTTT OR pt.TenPhuongThuc = v.TenPhuongThuc
);

-- 1.7 Đồng bộ dữ liệu HoaDon.MaDatPhong sang mã chuẩn DatPhong.MaDat và tạo FOREIGN KEY vật lý
UPDATE HoaDon hd
SET MaDatPhong = dp.MaDat
FROM DatPhong dp
WHERE hd.MaDatPhong = dp.MaDatPhong::TEXT
  AND hd.MaDatPhong <> dp.MaDat;

UPDATE HoaDon hd
SET MaDatPhong = NULL
WHERE hd.MaDatPhong IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM DatPhong dp WHERE dp.MaDat = hd.MaDatPhong);

UPDATE HoaDon
SET MaPTTT = 'TM'
WHERE MaPTTT IS NULL
   OR NOT EXISTS (SELECT 1 FROM PhuongThucThanhToan pt WHERE pt.MaPTTT = HoaDon.MaPTTT);

-- Đồng bộ ThanhTien và TienDichVu giữa ChiTietHoaDon và HoaDon cho dữ liệu lịch sử
UPDATE ChiTietHoaDon
SET ThanhTien = COALESCE(SoLuong, 1) * COALESCE(DonGia, 0)
WHERE ThanhTien IS NULL OR ThanhTien <> COALESCE(SoLuong, 1) * COALESCE(DonGia, 0);

UPDATE HoaDon hd
SET TienDichVu = COALESCE((SELECT SUM(ct.ThanhTien) FROM ChiTietHoaDon ct WHERE ct.MaHoaDon = hd.MaHoaDon), 0),
    TongTien = GREATEST(0, TienPhong + COALESCE((SELECT SUM(ct.ThanhTien) FROM ChiTietHoaDon ct WHERE ct.MaHoaDon = hd.MaHoaDon), 0) - TienGiamGia - TienDatCoc);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        WHERE t.relnamespace = current_schema()::regnamespace
          AND t.relname = 'hoadon' AND c.contype = 'f'
          AND c.confrelid = (current_schema() || '.datphong')::regclass
    ) THEN
        ALTER TABLE HoaDon
        ADD CONSTRAINT fk_hoadon_datphong
        FOREIGN KEY (MaDatPhong) REFERENCES DatPhong(MaDat)
        ON UPDATE CASCADE ON DELETE SET NULL;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        WHERE t.relnamespace = current_schema()::regnamespace
          AND t.relname = 'hoadon' AND c.contype = 'f'
          AND c.confrelid = (current_schema() || '.phuongthucthanhtoan')::regclass
    ) THEN
        ALTER TABLE HoaDon
        ADD CONSTRAINT fk_hoadon_phuongthucthanhtoan
        FOREIGN KEY (MaPTTT) REFERENCES PhuongThucThanhToan(MaPTTT)
        ON UPDATE CASCADE;
    END IF;

    -- Đảm bảo khóa ngoại ChiTietHoaDon.MaHoaDon có đầy đủ ON UPDATE CASCADE ON DELETE CASCADE (phục vụ đổi mã HĐ dịch vụ riêng)
    IF EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        WHERE t.relnamespace = current_schema()::regnamespace
          AND t.relname = 'chitiethoadon' AND c.contype = 'f'
          AND c.confrelid = (current_schema() || '.hoadon')::regclass
          AND c.confupdtype <> 'c'
    ) THEN
        EXECUTE (
            SELECT 'ALTER TABLE ChiTietHoaDon DROP CONSTRAINT ' || quote_ident(c.conname)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            WHERE t.relnamespace = current_schema()::regnamespace
              AND t.relname = 'chitiethoadon' AND c.contype = 'f'
              AND c.confrelid = (current_schema() || '.hoadon')::regclass
            LIMIT 1
        );
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        WHERE t.relnamespace = current_schema()::regnamespace
          AND t.relname = 'chitiethoadon' AND c.contype = 'f'
          AND c.confrelid = (current_schema() || '.hoadon')::regclass
    ) THEN
        ALTER TABLE ChiTietHoaDon
        ADD CONSTRAINT fk_chitiethoadon_hoadon
        FOREIGN KEY (MaHoaDon) REFERENCES HoaDon(MaHoaDon)
        ON UPDATE CASCADE ON DELETE CASCADE;
    END IF;
END $$;

-- 1.8 Làm sạch dữ liệu trùng và thiết lập ràng buộc UNIQUE trên Voucher.Code, TaiKhoan.MaNhanVien, KhachHang.SoDienThoai
WITH dup_kh AS (
    SELECT MaKH, SoDienThoai,
           ROW_NUMBER() OVER (PARTITION BY SoDienThoai ORDER BY MaKH) AS rn
    FROM KhachHang
)
UPDATE KhachHang kh
SET SoDienThoai = LEFT(kh.SoDienThoai, 14) || '_' || kh.MaKH::TEXT
FROM dup_kh d
WHERE kh.MaKH = d.MaKH AND d.rn > 1;

WITH dup_vc AS (
    SELECT MaVoucher, Code,
           ROW_NUMBER() OVER (PARTITION BY Code ORDER BY MaVoucher) AS rn
    FROM Voucher
)
UPDATE Voucher vc
SET Code = LEFT(vc.Code, 22) || '_' || vc.MaVoucher::TEXT
FROM dup_vc d
WHERE vc.MaVoucher = d.MaVoucher AND d.rn > 1;

WITH dup_tk AS (
    SELECT MaTaiKhoan, MaNhanVien,
           ROW_NUMBER() OVER (PARTITION BY MaNhanVien ORDER BY MaTaiKhoan) AS rn
    FROM TaiKhoan
)
DELETE FROM TaiKhoan tk
USING dup_tk d
WHERE tk.MaTaiKhoan = d.MaTaiKhoan AND d.rn > 1;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_index i JOIN pg_class c ON c.oid = i.indrelid
        JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = ANY(i.indkey)
        WHERE c.relnamespace = current_schema()::regnamespace
          AND c.relname = 'voucher' AND i.indisunique AND i.indnatts = 1 AND a.attname = 'code'
    ) THEN
        ALTER TABLE Voucher ADD CONSTRAINT uq_voucher_code UNIQUE (Code);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_index i JOIN pg_class c ON c.oid = i.indrelid
        JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = ANY(i.indkey)
        WHERE c.relnamespace = current_schema()::regnamespace
          AND c.relname = 'taikhoan' AND i.indisunique AND i.indnatts = 1 AND a.attname = 'manhanvien'
    ) THEN
        ALTER TABLE TaiKhoan ADD CONSTRAINT uq_taikhoan_manhanvien UNIQUE (MaNhanVien);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_index i JOIN pg_class c ON c.oid = i.indrelid
        JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = ANY(i.indkey)
        WHERE c.relnamespace = current_schema()::regnamespace
          AND c.relname = 'khachhang' AND i.indisunique AND i.indnatts = 1 AND a.attname = 'sodienthoai'
    ) THEN
        ALTER TABLE KhachHang ADD CONSTRAINT uq_khachhang_sodienthoai UNIQUE (SoDienThoai);
    END IF;
END $$;


-- ============================================================================
-- PHẦN 2: LẬP TRÌNH TRIGGER TỰ ĐỘNG HÓA & TOÀN VẸN DỮ LIỆU (TRIGGERS)
-- ============================================================================

-- ----------------------------------------------------------------------------
-- TRIGGER 1: Tự động ghi nhận mốc thời gian lưu trú & nhật ký khi đổi trạng thái đơn
-- Nghiệp vụ:
--  - Giữ Phong.TinhTrang = 'Hoạt động' để đồng bộ trạng thái phòng với ứng dụng.
--  - Tự động ghi nhận GioNhanThucTe, GioTraThucTe, NgayHuy và lưu vết NhatKyHeThong.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_trg_DongBoTrangThaiPhong()
RETURNS TRIGGER
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_NowVN TIMESTAMP := (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh');
    v_Actor VARCHAR(100) := COALESCE(NULLIF(current_setting('app.current_user', true), ''), current_user);
BEGIN
    -- 1. Khách nhận phòng (Check-in)
    IF (NEW.TrangThai = 'Đang ở' AND (OLD.TrangThai IS NULL OR OLD.TrangThai <> 'Đang ở')) THEN
        UPDATE Phong 
        SET TinhTrang = 'Hoạt động'
        WHERE MaPhong = NEW.MaPhong AND TinhTrang <> 'Bảo trì';

        NEW.GioNhanThucTe := COALESCE(NEW.GioNhanThucTe, v_NowVN);

        INSERT INTO NhatKyHeThong (LoaiHanhDong, BangTacDong, KhoaChinh, GiaTriCu, GiaTriMoi, NguoiThucHien, ThoiGian, MoTaChiTiet)
        VALUES ('CHECK_IN', 'DatPhong', NEW.MaDatPhong::TEXT, OLD.TrangThai, NEW.TrangThai, v_Actor, v_NowVN,
                'Khách đã nhận phòng thành công tại phòng mã ' || NEW.MaPhong);
    END IF;

    -- 2. Khách trả phòng (Check-out)
    IF (NEW.TrangThai = 'Đã trả' AND (OLD.TrangThai IS NULL OR OLD.TrangThai <> 'Đã trả')) THEN
        UPDATE Phong 
        SET TinhTrang = 'Hoạt động'
        WHERE MaPhong = NEW.MaPhong AND TinhTrang <> 'Bảo trì';

        NEW.GioTraThucTe := COALESCE(NEW.GioTraThucTe, v_NowVN);

        INSERT INTO NhatKyHeThong (LoaiHanhDong, BangTacDong, KhoaChinh, GiaTriCu, GiaTriMoi, NguoiThucHien, ThoiGian, MoTaChiTiet)
        VALUES ('CHECK_OUT', 'DatPhong', NEW.MaDatPhong::TEXT, OLD.TrangThai, NEW.TrangThai, v_Actor, v_NowVN,
                'Khách đã hoàn tất trả phòng, phòng sẵn sàng đón khách tiếp theo.');
    END IF;

    -- 3. Hủy đơn đặt phòng
    IF (NEW.TrangThai = 'Đã hủy' AND (OLD.TrangThai IS NULL OR OLD.TrangThai <> 'Đã hủy')) THEN
        UPDATE Phong 
        SET TinhTrang = 'Hoạt động'
        WHERE MaPhong = NEW.MaPhong AND TinhTrang <> 'Bảo trì';

        NEW.NgayHuy := COALESCE(NEW.NgayHuy, v_NowVN);

        INSERT INTO NhatKyHeThong (LoaiHanhDong, BangTacDong, KhoaChinh, GiaTriCu, GiaTriMoi, NguoiThucHien, ThoiGian, MoTaChiTiet)
        VALUES ('HUY_PHONG', 'DatPhong', NEW.MaDatPhong::TEXT, OLD.TrangThai, NEW.TrangThai, v_Actor, v_NowVN,
                'Hủy đơn đặt phòng. Lý do: ' || COALESCE(NEW.LyDoHuy, 'Không nêu'));
    END IF;

    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_DongBoTrangThaiPhong ON DatPhong;
CREATE TRIGGER trg_DongBoTrangThaiPhong
BEFORE UPDATE OF TrangThai ON DatPhong
FOR EACH ROW
EXECUTE FUNCTION fn_trg_DongBoTrangThaiPhong();


-- ----------------------------------------------------------------------------
-- TRIGGER 2: Tự động kiểm tra điều kiện và trừ số lượng Voucher
-- Nghiệp vụ:
--  - Chỉ thực thi khi Hóa đơn ở trạng thái 'Đã thanh toán' và có MaVoucher.
--  - Kiểm tra trong NhatKyHeThong để đảm bảo mỗi hóa đơn chỉ trừ đúng 1 lượt.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_trg_XuLyVoucherHoaDon()
RETURNS TRIGGER AS $$
DECLARE
    v_SoLuong INT;
    v_NgayBatDau DATE;
    v_HetHan DATE;
    v_DonToiThieu NUMERIC(18,2);
    v_TrangThai BOOLEAN;
    v_NowVN TIMESTAMP := (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh');
    v_HomNay DATE := v_NowVN::date;
BEGIN
    IF NEW.MaVoucher IS NOT NULL AND NEW.TrangThai = 'Đã thanh toán' THEN
        -- Nếu hóa đơn này đã được trừ Voucher rồi thì bỏ qua
        IF EXISTS (
            SELECT 1 FROM NhatKyHeThong
            WHERE LoaiHanhDong = 'AP_VOUCHER' AND KhoaChinh = NEW.MaHoaDon
        ) THEN
            RETURN NEW;
        END IF;

        SELECT SoLuong, NgayBatDau, NgayHetHan, COALESCE(DonToiThieu, 0), TrangThai 
        INTO v_SoLuong, v_NgayBatDau, v_HetHan, v_DonToiThieu, v_TrangThai
        FROM Voucher 
        WHERE MaVoucher = NEW.MaVoucher
        FOR UPDATE;

        IF NOT FOUND THEN
            RAISE EXCEPTION 'Mã voucher không tồn tại trong hệ thống!';
        END IF;

        IF v_TrangThai = FALSE THEN
            RAISE EXCEPTION 'Mã voucher này hiện đang bị tạm khóa hoặc đã hết hiệu lực!';
        END IF;

        IF v_HomNay < v_NgayBatDau OR v_HomNay > v_HetHan THEN
            RAISE EXCEPTION 'Mã voucher nằm ngoài thời hạn sử dụng (% đến %)!', v_NgayBatDau, v_HetHan;
        END IF;

        IF v_SoLuong IS NOT NULL AND v_SoLuong <= 0 THEN
            RAISE EXCEPTION 'Mã voucher này đã hết lượt sử dụng!';
        END IF;

        IF (COALESCE(NEW.TienPhong, 0) + COALESCE(NEW.TienDichVu, 0)) < v_DonToiThieu THEN
            RAISE EXCEPTION 'Tổng tiền hóa đơn chưa đạt mức tối thiểu (%) để áp dụng voucher!', v_DonToiThieu;
        END IF;

        -- Trừ đúng 1 lượt sử dụng
        IF v_SoLuong IS NOT NULL THEN
            UPDATE Voucher
            SET SoLuong = SoLuong - 1,
                TrangThai = CASE WHEN (SoLuong - 1) <= 0 THEN FALSE ELSE TRUE END
            WHERE MaVoucher = NEW.MaVoucher;
        END IF;

        INSERT INTO NhatKyHeThong (LoaiHanhDong, BangTacDong, KhoaChinh, GiaTriCu, GiaTriMoi, ThoiGian, MoTaChiTiet)
        VALUES ('AP_VOUCHER', 'HoaDon', NEW.MaHoaDon, NULL, NEW.MaVoucher::TEXT, v_NowVN,
                'Đã áp dụng voucher cho hóa đơn ' || NEW.MaHoaDon || '. Số lượng còn lại: ' || COALESCE((v_SoLuong - 1)::TEXT, 'Vô hạn'));
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_XuLyVoucherHoaDon ON HoaDon;
CREATE TRIGGER trg_XuLyVoucherHoaDon
AFTER INSERT OR UPDATE OF TrangThai, MaVoucher ON HoaDon
FOR EACH ROW
EXECUTE FUNCTION fn_trg_XuLyVoucherHoaDon();


-- ----------------------------------------------------------------------------
-- TRIGGER 3A & 3B: Tự động tính Thành tiền ChiTietHoaDon và cập nhật HoaDon
-- Nghiệp vụ:
--  - BEFORE INSERT OR UPDATE: Tự điền DonGia từ DichVu (nếu thiếu) và tính ThanhTien.
--  - AFTER INSERT OR UPDATE OR DELETE: Tính lại tổng TienDichVu và TongTien trên HoaDon.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_trg_BeforeChiTietHoaDon()
RETURNS TRIGGER
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_DonGiaNiemYet NUMERIC(18,2);
    v_DangPhucVu    BOOLEAN;
BEGIN
    IF NEW.SoLuong IS NULL OR NEW.SoLuong <= 0 THEN
        RAISE EXCEPTION 'Số lượng dịch vụ phải lớn hơn 0 (giá trị nhận được: %)!', NEW.SoLuong;
    END IF;

    IF NEW.DonGia IS NOT NULL AND NEW.DonGia < 0 THEN
        RAISE EXCEPTION 'Đơn giá dịch vụ không được âm (giá trị nhận được: %)!', NEW.DonGia;
    END IF;

    SELECT DonGia, COALESCE(TrangThai, FALSE)
    INTO v_DonGiaNiemYet, v_DangPhucVu
    FROM DichVu
    WHERE MaDichVu = NEW.MaDichVu;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Mã dịch vụ [%] không tồn tại trong danh mục!', NEW.MaDichVu;
    END IF;

    IF TG_OP = 'INSERT' OR (TG_OP = 'UPDATE' AND (NEW.MaDichVu IS DISTINCT FROM OLD.MaDichVu OR NEW.DonGia IS DISTINCT FROM OLD.DonGia)) THEN
        IF NOT v_DangPhucVu THEN
            RAISE EXCEPTION 'Dịch vụ [%] hiện đang tạm ngưng phục vụ!', NEW.MaDichVu;
        END IF;
        NEW.DonGia := v_DonGiaNiemYet;
    END IF;

    NEW.ThanhTien := ROUND(NEW.SoLuong * NEW.DonGia, 2);
    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_BeforeChiTietHoaDon ON ChiTietHoaDon;
CREATE TRIGGER trg_BeforeChiTietHoaDon
BEFORE INSERT OR UPDATE ON ChiTietHoaDon
FOR EACH ROW
EXECUTE FUNCTION fn_trg_BeforeChiTietHoaDon();

CREATE OR REPLACE FUNCTION fn_trg_CapNhatTienDichVuHoaDon()
RETURNS TRIGGER AS $$
DECLARE
    v_MaHD VARCHAR(20);
    v_TongTienDV NUMERIC(18,2);
BEGIN
    v_MaHD := COALESCE(NEW.MaHoaDon, OLD.MaHoaDon);

    -- Tính lại tổng tiền dịch vụ của hóa đơn
    SELECT COALESCE(SUM(ThanhTien), 0) INTO v_TongTienDV
    FROM ChiTietHoaDon
    WHERE MaHoaDon = v_MaHD;

    -- Cập nhật ngược lại bảng HoaDon
    UPDATE HoaDon
    SET TienDichVu = v_TongTienDV,
        TongTien = GREATEST(0, (TienPhong + v_TongTienDV - TienGiamGia - TienDatCoc))
    WHERE MaHoaDon = v_MaHD;

    IF TG_OP = 'DELETE' THEN
        RETURN OLD;
    ELSE
        RETURN NEW;
    END IF;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_CapNhatTienDichVuHoaDon ON ChiTietHoaDon;
CREATE TRIGGER trg_CapNhatTienDichVuHoaDon
AFTER INSERT OR UPDATE OR DELETE ON ChiTietHoaDon
FOR EACH ROW
EXECUTE FUNCTION fn_trg_CapNhatTienDichVuHoaDon();


-- ----------------------------------------------------------------------------
-- TRIGGER 4: Ngăn chặn đặt phòng trùng lịch và bảo vệ trạng thái Bảo trì ↔ Đang ở
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_trg_KiemTraTrungLichDatPhong()
RETURNS TRIGGER AS $$
BEGIN
    IF NEW.TrangThai = 'Đang ở' THEN
        IF EXISTS (
            SELECT 1 FROM Phong
            WHERE MaPhong = NEW.MaPhong AND TinhTrang = 'Bảo trì'
        ) THEN
            RAISE EXCEPTION 'Phòng % hiện đang Bảo trì, không thể chuyển sang trạng thái Đang ở!', NEW.MaPhong;
        END IF;

        IF EXISTS (
            SELECT 1 FROM DatPhong
            WHERE MaPhong = NEW.MaPhong
              AND TrangThai = 'Đang ở'
              AND MaDatPhong <> COALESCE(NEW.MaDatPhong, 0)
        ) THEN
            RAISE EXCEPTION 'Xung đột lưu trú: Phòng % hiện đang có khách lưu trú chưa trả phòng!', NEW.MaPhong;
        END IF;
    END IF;

    IF NEW.TrangThai IN ('Đã đặt', 'Đang ở') AND EXISTS (
        SELECT 1 FROM DatPhong
        WHERE MaPhong = NEW.MaPhong
          AND TrangThai IN ('Đã đặt', 'Đang ở')
          AND MaDatPhong <> COALESCE(NEW.MaDatPhong, 0)
          AND (NEW.NgayNhan < NgayTra AND NEW.NgayTra > NgayNhan)
    ) THEN
        RAISE EXCEPTION 'Xung đột lịch: Phòng % đã có đơn đặt trong khoảng từ % đến %!', 
            NEW.MaPhong, NEW.NgayNhan, NEW.NgayTra;
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_KiemTraTrungLichDatPhong ON DatPhong;
CREATE TRIGGER trg_KiemTraTrungLichDatPhong
BEFORE INSERT OR UPDATE OF MaPhong, NgayNhan, NgayTra, TrangThai ON DatPhong
FOR EACH ROW
EXECUTE FUNCTION fn_trg_KiemTraTrungLichDatPhong();

CREATE OR REPLACE FUNCTION fn_trg_KiemTraBaoTriPhongDangO()
RETURNS TRIGGER AS $$
BEGIN
    IF NEW.TinhTrang = 'Bảo trì' AND COALESCE(OLD.TinhTrang, '') <> 'Bảo trì' THEN
        IF EXISTS (
            SELECT 1 FROM DatPhong
            WHERE MaPhong = NEW.MaPhong AND TrangThai = 'Đang ở'
        ) THEN
            RAISE EXCEPTION 'Phòng % hiện đang có khách lưu trú (Đang ở), không thể chuyển sang Bảo trì!', NEW.SoPhong;
        END IF;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_KiemTraBaoTriPhongDangO ON Phong;
CREATE TRIGGER trg_KiemTraBaoTriPhongDangO
BEFORE UPDATE OF TinhTrang ON Phong
FOR EACH ROW
EXECUTE FUNCTION fn_trg_KiemTraBaoTriPhongDangO();

-- Bảo vệ tính toàn vẹn tài chính: Chặn vai trò Lễ tân sửa đổi hoặc xóa Hóa đơn đã chốt thanh toán
CREATE OR REPLACE FUNCTION fn_trg_BaoVeHoaDonDaChot()
RETURNS TRIGGER AS $$
BEGIN
    IF current_user = 'role_le_tan_ks' AND COALESCE(OLD.TrangThai, '') = 'Đã thanh toán' THEN
        RAISE EXCEPTION 'Nhân viên lễ tân không được phép sửa hoặc xóa hóa đơn đã thanh toán (%)!', OLD.MaHoaDon;
    END IF;
    IF TG_OP = 'DELETE' THEN
        RETURN OLD;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_BaoVeHoaDonDaChot ON HoaDon;
CREATE TRIGGER trg_BaoVeHoaDonDaChot
BEFORE UPDATE OR DELETE ON HoaDon
FOR EACH ROW
EXECUTE FUNCTION fn_trg_BaoVeHoaDonDaChot();


-- ============================================================================
-- PHẦN 3: HÀM VÀ THỦ TỤC NGHIỆP VỤ (FUNCTIONS & STORED PROCEDURES)
-- ============================================================================

-- ----------------------------------------------------------------------------
-- FUNCTION 1: Tìm kiếm phòng khả dụng theo khoảng ngày & tiêu chí lọc
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_TimPhongTrong(
    p_NgayNhan DATE,
    p_NgayTra  DATE,
    p_SoNguoi  INT DEFAULT 1,
    p_MaLoai   INT DEFAULT NULL
)
RETURNS TABLE (
    MaPhong       INT,
    SoPhong       VARCHAR(20),
    Tang          INT,
    MaLoai        INT,
    TenLoai       VARCHAR(50),
    GiaMotDem     NUMERIC(18,2),
    SoNguoiToiDa  INT,
    MoTaGiuong    VARCHAR(100),
    DienTich      NUMERIC(6,2),
    TinhTrang     VARCHAR(30)
)
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_HomNay DATE := (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh')::date;
BEGIN
    IF p_NgayNhan IS NULL OR p_NgayTra IS NULL OR p_NgayNhan >= p_NgayTra THEN
        RAISE EXCEPTION 'Ngày nhận phòng (%) phải trước ngày trả phòng (%)!', p_NgayNhan, p_NgayTra;
    END IF;

    IF COALESCE(p_SoNguoi, 0) < 1 THEN
        RAISE EXCEPTION 'Số lượng khách lưu trú phải từ 1 người trở lên!';
    END IF;

    RETURN QUERY
    SELECT 
        p.MaPhong,
        p.SoPhong,
        p.Tang,
        p.MaLoai,
        lp.TenLoai,
        lp.GiaMotDem,
        lp.SoNguoiToiDa,
        p.MoTaGiuong,
        p.DienTich,
        p.TinhTrang
    FROM Phong p
    JOIN LoaiPhong lp ON p.MaLoai = lp.MaLoai
    WHERE p.TinhTrang = 'Hoạt động'
      AND (p_MaLoai IS NULL OR p.MaLoai = p_MaLoai)
      AND (lp.SoNguoiToiDa >= p_SoNguoi)
      AND NOT EXISTS (
          SELECT 1 
          FROM DatPhong dp
          WHERE dp.MaPhong = p.MaPhong
            AND dp.TrangThai IN ('Đã đặt', 'Đang ở')
            AND (
                (p_NgayNhan < dp.NgayTra AND p_NgayTra > dp.NgayNhan)
                OR (dp.TrangThai = 'Đang ở' AND p_NgayNhan <= v_HomNay)
            )
      )
    ORDER BY p.Tang, p.SoPhong;
END;
$$;


-- ----------------------------------------------------------------------------
-- FUNCTION 2: Tính toán chi tiết chi phí đặt phòng (Ước tính giá & Tiền cọc 30%)
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_TinhToanChiPhiDatPhong(
    p_GiaMotDem   NUMERIC(18,2),
    p_NgayNhan    DATE,
    p_NgayTra     DATE,
    p_SoNguoiLon  INT DEFAULT 1,
    p_SoTreEm     INT DEFAULT 0,
    p_PhanTramVAT NUMERIC DEFAULT 0.10
)
RETURNS TABLE (
    SoDem         INT,
    TienPhongGoc  NUMERIC(18,2),
    PhuThuNguoi   NUMERIC(18,2),
    ThueVAT       NUMERIC(18,2),
    TongChiPhi    NUMERIC(18,2),
    TienCocDeXuat NUMERIC(18,2)
)
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_SoDem INT;
    v_TienGoc NUMERIC(18,2);
    v_PhuThu NUMERIC(18,2) := 0;
    v_Thue NUMERIC(18,2) := 0;
    v_Tong NUMERIC(18,2) := 0;
BEGIN
    IF p_NgayNhan IS NULL OR p_NgayTra IS NULL OR p_NgayNhan >= p_NgayTra THEN
        RAISE EXCEPTION 'Khoảng ngày lưu trú không hợp lệ: Ngày trả (%) phải sau ngày nhận (%)!', p_NgayTra, p_NgayNhan;
    END IF;

    IF COALESCE(p_GiaMotDem, 0) <= 0 THEN
        RAISE EXCEPTION 'Đơn giá phòng mỗi đêm phải lớn hơn 0!';
    END IF;

    IF COALESCE(p_SoNguoiLon, 0) < 1 OR COALESCE(p_SoTreEm, 0) < 0 THEN
        RAISE EXCEPTION 'Số lượng khách không hợp lệ (Người lớn >= 1, Trẻ em >= 0)!';
    END IF;

    IF COALESCE(p_PhanTramVAT, 0) < 0 OR p_PhanTramVAT > 1 THEN
        RAISE EXCEPTION 'Tỷ lệ thuế VAT không hợp lệ (%)!', p_PhanTramVAT;
    END IF;

    v_SoDem := (p_NgayTra - p_NgayNhan);
    v_TienGoc := p_GiaMotDem * v_SoDem;

    IF p_SoNguoiLon > 2 THEN
        v_PhuThu := v_PhuThu + ((p_SoNguoiLon - 2) * 150000 * v_SoDem);
    END IF;

    IF p_SoTreEm > 0 THEN
        v_PhuThu := v_PhuThu + (p_SoTreEm * 80000 * v_SoDem);
    END IF;

    v_Thue := ROUND((v_TienGoc + v_PhuThu) * p_PhanTramVAT, 0);
    v_Tong := v_TienGoc + v_PhuThu + v_Thue;

    RETURN QUERY
    SELECT 
        v_SoDem,
        v_TienGoc,
        v_PhuThu,
        v_Thue,
        v_Tong,
        ROUND(v_Tong * 0.30, -3);
END;
$$;


-- ----------------------------------------------------------------------------
-- PROCEDURE 1: Quy trình Check-in nhận phòng
-- ----------------------------------------------------------------------------
CREATE OR REPLACE PROCEDURE sp_ThucHienCheckIn(
    p_MaDatPhong INT,
    p_MaNhanVien INT DEFAULT NULL
)
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_TrangThai VARCHAR(20);
    v_NgayNhan DATE;
    v_NgayTra DATE;
    v_MaPhong INT;
    v_SoPhong VARCHAR(20);
    v_TinhTrangPhong VARCHAR(30);
    v_CCCD VARCHAR(50);
    v_NowVN TIMESTAMP := (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh');
    v_HomNay DATE := v_NowVN::date;
BEGIN
    PERFORM pg_advisory_xact_lock(20261023, p_MaDatPhong);

    SELECT dp.TrangThai, dp.NgayNhan, dp.NgayTra, dp.MaPhong, p.SoPhong, p.TinhTrang, kh.CCCD
    INTO v_TrangThai, v_NgayNhan, v_NgayTra, v_MaPhong, v_SoPhong, v_TinhTrangPhong, v_CCCD
    FROM DatPhong dp
    JOIN Phong p ON dp.MaPhong = p.MaPhong
    LEFT JOIN KhachHang kh ON dp.MaKH = kh.MaKH
    WHERE dp.MaDatPhong = p_MaDatPhong
    FOR UPDATE OF dp;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Không tìm thấy đơn đặt phòng có mã: %', p_MaDatPhong;
    END IF;

    PERFORM pg_advisory_xact_lock(20261025, v_MaPhong);

    IF v_TrangThai <> 'Đã đặt' THEN
        RAISE EXCEPTION 'Đơn phòng đang ở trạng thái "%", không thể thực hiện nhận phòng!', v_TrangThai;
    END IF;

    IF v_TinhTrangPhong = 'Bảo trì' THEN
        RAISE EXCEPTION 'Phòng % hiện đang Bảo trì, không thể nhận phòng!', v_SoPhong;
    END IF;

    IF v_CCCD IS NULL OR btrim(v_CCCD) = '' THEN
        RAISE EXCEPTION 'Khách chưa có CCCD/hộ chiếu. Hãy cập nhật hồ sơ khách hàng trước khi nhận phòng.';
    END IF;

    IF v_NgayNhan > v_HomNay THEN
        RAISE EXCEPTION 'Chưa đến ngày nhận phòng (Ngày nhận: %). Chỉ nhận phòng từ ngày nhận trở đi!', v_NgayNhan;
    END IF;

    IF v_NgayTra <= v_HomNay THEN
        RAISE EXCEPTION 'Đơn đặt phòng đã quá hạn (Ngày trả: %). Vui lòng hủy đơn!', v_NgayTra;
    END IF;

    IF EXISTS (SELECT 1 FROM DatPhong WHERE MaPhong = v_MaPhong AND TrangThai = 'Đang ở' AND MaDatPhong <> p_MaDatPhong) THEN
        RAISE EXCEPTION 'Phòng % hiện đang có khách lưu trú chưa trả phòng!', v_SoPhong;
    END IF;

    UPDATE DatPhong
    SET TrangThai = 'Đang ở',
        GioNhanThucTe = COALESCE(GioNhanThucTe, v_NowVN),
        MaNhanVien = COALESCE(p_MaNhanVien, MaNhanVien)
    WHERE MaDatPhong = p_MaDatPhong;

    RAISE NOTICE 'Đã thực hiện Check-in thành công cho đơn đặt phòng % (Phòng %)', p_MaDatPhong, v_SoPhong;
END;
$$;


-- ----------------------------------------------------------------------------
-- PROCEDURE 2: Quy trình Check-out, tính toán hóa đơn, kiểm tra Voucher & hoàn cọc dư
-- ----------------------------------------------------------------------------
ALTER TABLE HoaDon ADD COLUMN IF NOT EXISTS LoaiHoaDon VARCHAR(20) NOT NULL DEFAULT 'ThanhToanPhong';

DROP PROCEDURE IF EXISTS sp_ThucHienCheckOut(INT, VARCHAR, INT, VARCHAR, INT);
DROP PROCEDURE IF EXISTS sp_ThucHienCheckOut(INT, VARCHAR, INT, VARCHAR, INT, JSONB, NUMERIC, NUMERIC, NUMERIC);

CREATE OR REPLACE PROCEDURE sp_ThucHienCheckOut(
    p_MaDatPhong        INT,
    p_MaPTTT            VARCHAR(10) DEFAULT 'TM',
    p_MaVoucher         INT DEFAULT NULL,
    INOUT p_MaHoaDon    VARCHAR(20) DEFAULT NULL,
    p_MaNhanVien        INT DEFAULT 1,
    p_DichVuJson        JSONB DEFAULT NULL,
    p_TienGiamGia       NUMERIC(18,2) DEFAULT NULL,
    INOUT p_TongThucThu NUMERIC(18,2) DEFAULT 0,
    INOUT p_HoanCocDu   NUMERIC(18,2) DEFAULT 0
)
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_MaDat VARCHAR(20);
    v_MaPhong INT;
    v_SoPhong VARCHAR(20);
    v_MaNV INT;
    v_TienPhong NUMERIC(18,2);
    v_TienCoc NUMERIC(18,2);
    v_TienDV NUMERIC(18,2) := 0;
    v_TienGiam NUMERIC(18,2) := 0;
    v_LoaiGiam VARCHAR(10);
    v_GiaTriVoucher NUMERIC(18,2);
    v_DonToiThieu NUMERIC(18,2);
    v_NgayBD DATE;
    v_NgayKT DATE;
    v_SoLuongVC INT;
    v_TrangThaiVC BOOLEAN;
    v_PhuongThucCoc VARCHAR(10);
    v_MaDVKhongHopLe TEXT;
    v_NguoiThucHien VARCHAR(100);
    v_DemTrung INT := 0;
    v_NowVN TIMESTAMP := (clock_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh');
    v_HomNay DATE := v_NowVN::date;
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM PhuongThucThanhToan
        WHERE MaPTTT = COALESCE(p_MaPTTT, 'TM') AND COALESCE(KichHoat, TRUE) = TRUE
    ) THEN
        RAISE EXCEPTION 'Phương thức thanh toán % không tồn tại hoặc đang tạm ngưng!', COALESCE(p_MaPTTT, 'TM');
    END IF;

    PERFORM pg_advisory_xact_lock(20261023, p_MaDatPhong);

    SELECT dp.MaDat, dp.MaPhong, p.SoPhong, COALESCE(dp.TongTien, 0), COALESCE(dp.TienCoc, 0), COALESCE(p_MaNhanVien, dp.MaNhanVien, 1)
    INTO v_MaDat, v_MaPhong, v_SoPhong, v_TienPhong, v_TienCoc, v_MaNV
    FROM DatPhong dp
    JOIN Phong p ON dp.MaPhong = p.MaPhong
    WHERE dp.MaDatPhong = p_MaDatPhong AND dp.TrangThai IN ('Đang ở', 'Đã trả')
    FOR UPDATE OF dp;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Không tìm thấy đơn đặt phòng đang lưu trú có mã: %!', p_MaDatPhong;
    END IF;

    IF EXISTS (
        SELECT 1 FROM HoaDon
        WHERE (MaDatPhong = v_MaDat OR MaDatPhong = p_MaDatPhong::TEXT)
          AND TrangThai = 'Đã thanh toán'
          AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'
          AND (p_MaHoaDon IS NULL OR MaHoaDon <> p_MaHoaDon)
    ) THEN
        RAISE EXCEPTION 'Đơn đặt phòng % đã được thanh toán trước đó!', v_MaDat;
    END IF;

    IF p_MaHoaDon IS NULL OR btrim(p_MaHoaDon) = '' OR EXISTS (
        SELECT 1 FROM HoaDon
        WHERE MaHoaDon = p_MaHoaDon
          AND (COALESCE(MaDatPhong, '') NOT IN (v_MaDat, p_MaDatPhong::TEXT) OR TrangThai = 'Đã thanh toán')
    ) THEN
        LOOP
            IF v_DemTrung = 0 THEN
                p_MaHoaDon := 'HD' || TO_CHAR(v_NowVN, 'YYYYMMDD') || LPAD(((p_MaDatPhong * 10 + EXTRACT(SECOND FROM v_NowVN)::INT) % 10000)::TEXT, 4, '0');
            ELSE
                p_MaHoaDon := 'HD' || TO_CHAR(v_NowVN, 'YYYYMMDD') || LPAD(((p_MaDatPhong + v_DemTrung * 37) % 10000)::TEXT, 4, '0');
            END IF;
            EXIT WHEN NOT EXISTS (SELECT 1 FROM HoaDon WHERE MaHoaDon = p_MaHoaDon);
            v_DemTrung := v_DemTrung + 1;
            IF v_DemTrung > 99 THEN
                p_MaHoaDon := 'HD' || SUBSTRING(UPPER(MD5(random()::text || clock_timestamp()::text)), 1, 12);
                EXIT WHEN NOT EXISTS (SELECT 1 FROM HoaDon WHERE MaHoaDon = p_MaHoaDon);
            END IF;
        END LOOP;
    END IF;

    INSERT INTO HoaDon (
        MaHoaDon, MaDatPhong, NgayLap, NgayThanhToan,
        TienPhong, TienDichVu, TienGiamGia, TienDatCoc, TongTien,
        MaPTTT, MaVoucher, TrangThai, LoaiHoaDon
    )
    VALUES (
        p_MaHoaDon, v_MaDat, v_NowVN, NULL,
        v_TienPhong, 0, 0, v_TienCoc, 0,
        COALESCE(p_MaPTTT, 'TM'), NULL, 'Chưa thanh toán', 'ThanhToanPhong'
    )
    ON CONFLICT (MaHoaDon) DO NOTHING;

    IF p_DichVuJson IS NOT NULL THEN
        IF jsonb_typeof(p_DichVuJson) <> 'array' THEN
            RAISE EXCEPTION 'Tham số p_DichVuJson phải là mảng JSON hợp lệ!';
        END IF;

        DELETE FROM ChiTietHoaDon WHERE MaHoaDon = p_MaHoaDon;

        IF jsonb_array_length(p_DichVuJson) > 0 THEN
            SELECT x->>'MaDichVu'
            INTO v_MaDVKhongHopLe
            FROM jsonb_array_elements(p_DichVuJson) AS x
            LEFT JOIN DichVu dv ON dv.MaDichVu = (x->>'MaDichVu')
            WHERE dv.MaDichVu IS NULL
               OR COALESCE(dv.TrangThai, FALSE) = FALSE
               OR COALESCE((x->>'SoLuong')::NUMERIC(10,2), 0) <= 0
               OR COALESCE((x->>'DonGia')::NUMERIC(18,2), 0) < 0
            LIMIT 1;

            IF v_MaDVKhongHopLe IS NOT NULL THEN
                RAISE EXCEPTION 'Dịch vụ [%] không tồn tại, đang tạm ngưng phục vụ hoặc có số lượng không hợp lệ!', v_MaDVKhongHopLe;
            END IF;

            INSERT INTO ChiTietHoaDon (MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien)
            SELECT
                p_MaHoaDon,
                dv.MaDichVu,
                SUM((x->>'SoLuong')::NUMERIC(10,2)),
                dv.DonGia,
                ROUND(SUM((x->>'SoLuong')::NUMERIC(10,2)) * dv.DonGia, 0)
            FROM jsonb_array_elements(p_DichVuJson) AS x
            JOIN DichVu dv ON dv.MaDichVu = (x->>'MaDichVu')
            GROUP BY dv.MaDichVu, dv.DonGia;
        END IF;
    ELSE
        UPDATE ChiTietHoaDon
        SET MaHoaDon = p_MaHoaDon
        WHERE MaHoaDon IN (
            SELECT MaHoaDon FROM HoaDon
            WHERE (MaDatPhong = v_MaDat OR MaDatPhong = p_MaDatPhong::TEXT)
              AND TrangThai = 'Chưa thanh toán'
              AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'
              AND MaHoaDon <> p_MaHoaDon
        );
    END IF;

    UPDATE HoaDon
    SET TrangThai = 'Đã hủy',
        TienDichVu = 0,
        TongTien = 0
    WHERE (MaDatPhong = v_MaDat OR MaDatPhong = p_MaDatPhong::TEXT)
      AND TrangThai = 'Chưa thanh toán'
      AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'
      AND MaHoaDon <> p_MaHoaDon;

    SELECT COALESCE(SUM(ThanhTien), 0) INTO v_TienDV
    FROM ChiTietHoaDon
    WHERE MaHoaDon = p_MaHoaDon;

    IF p_MaVoucher IS NOT NULL THEN
        PERFORM pg_advisory_xact_lock(20261024, p_MaVoucher);

        SELECT LoaiGiam, GiaTri, COALESCE(DonToiThieu, 0), NgayBatDau, NgayHetHan, SoLuong, TrangThai
        INTO v_LoaiGiam, v_GiaTriVoucher, v_DonToiThieu, v_NgayBD, v_NgayKT, v_SoLuongVC, v_TrangThaiVC
        FROM Voucher
        WHERE MaVoucher = p_MaVoucher;

        IF NOT FOUND THEN
            RAISE EXCEPTION 'Mã khuyến mãi (Voucher %) không tồn tại!', p_MaVoucher;
        END IF;

        IF v_TrangThaiVC = FALSE THEN
            RAISE EXCEPTION 'Mã khuyến mãi hiện đang bị khóa hoặc ngừng áp dụng!';
        END IF;

        IF v_HomNay < v_NgayBD OR v_HomNay > v_NgayKT THEN
            RAISE EXCEPTION 'Mã khuyến mãi nằm ngoài thời hạn áp dụng (% đến %)!', v_NgayBD, v_NgayKT;
        END IF;

        IF v_SoLuongVC IS NOT NULL AND v_SoLuongVC <= 0 THEN
            RAISE EXCEPTION 'Mã khuyến mãi đã hết lượt sử dụng!';
        END IF;

        IF (v_TienPhong + v_TienDV) < v_DonToiThieu THEN
            RAISE EXCEPTION 'Tổng tiền phòng & dịch vụ (%) chưa đạt mức đơn tối thiểu (%) của Voucher!',
                (v_TienPhong + v_TienDV), v_DonToiThieu;
        END IF;

        IF v_LoaiGiam = 'PhanTram' THEN
            v_TienGiam := ROUND(LEAST((v_TienPhong + v_TienDV) * (v_GiaTriVoucher / 100.0), (v_TienPhong + v_TienDV)), 0);
        ELSE
            v_TienGiam := LEAST(v_GiaTriVoucher, (v_TienPhong + v_TienDV));
        END IF;
    ELSIF COALESCE(p_TienGiamGia, 0) > 0 THEN
        IF current_user = 'role_le_tan_ks' THEN
            RAISE EXCEPTION 'Nhân viên lễ tân chỉ được áp dụng giảm giá thông qua mã Voucher hợp lệ!';
        END IF;

        v_TienGiam := LEAST(GREATEST(0, p_TienGiamGia), (v_TienPhong + v_TienDV));
        v_NguoiThucHien := COALESCE(NULLIF(current_setting('app.current_user', true), ''), current_user);

        INSERT INTO NhatKyHeThong (LoaiHanhDong, BangTacDong, KhoaChinh, GiaTriCu, GiaTriMoi, NguoiThucHien, ThoiGian, MoTaChiTiet)
        VALUES ('GIAM_GIA_THU_CONG', 'HoaDon', p_MaHoaDon, '0', v_TienGiam::TEXT, v_NguoiThucHien, v_NowVN,
                'Quản trị viên áp dụng giảm giá trực tiếp không qua Voucher cho đơn ' || v_MaDat);
    END IF;

    p_TongThucThu := GREATEST(0, (v_TienPhong + v_TienDV - v_TienGiam) - v_TienCoc);
    p_HoanCocDu   := LEAST(v_TienCoc, GREATEST(0, v_TienCoc - GREATEST(0, v_TienPhong + v_TienDV - v_TienGiam)));

    UPDATE HoaDon
    SET MaDatPhong    = v_MaDat,
        NgayThanhToan = v_NowVN,
        TienPhong     = v_TienPhong,
        TienDichVu    = v_TienDV,
        TienGiamGia   = v_TienGiam,
        TienDatCoc    = v_TienCoc,
        TongTien      = p_TongThucThu,
        MaPTTT        = COALESCE(p_MaPTTT, 'TM'),
        MaVoucher     = p_MaVoucher,
        TrangThai     = 'Đã thanh toán',
        LoaiHoaDon    = 'ThanhToanPhong'
    WHERE MaHoaDon = p_MaHoaDon
      AND TrangThai <> 'Đã thanh toán';

    IF p_HoanCocDu > 0 THEN
        v_PhuongThucCoc := CASE
            WHEN COALESCE(p_MaPTTT, 'TM') IN ('CK', 'VNPAY', 'MOMO') THEN 'CK'
            WHEN COALESCE(p_MaPTTT, 'TM') IN ('POS', 'APPLEPAY') THEN 'POS'
            ELSE 'TM'
        END;

        INSERT INTO PhieuDatCoc (MaDatPhong, LoaiGiaoDich, SoTien, PhuongThuc, MaNhanVien, NgayGiaoDich, GhiChu)
        VALUES (
            p_MaDatPhong,
            'Hoan',
            p_HoanCocDu,
            v_PhuongThucCoc,
            v_MaNV,
            v_NowVN,
            'Hoàn cọc dư khi thanh toán ' || p_MaHoaDon || ' qua ' || COALESCE(p_MaPTTT, 'TM')
        )
        ON CONFLICT (MaDatPhong, LoaiGiaoDich) DO UPDATE
        SET SoTien       = EXCLUDED.SoTien,
            PhuongThuc   = EXCLUDED.PhuongThuc,
            MaNhanVien   = EXCLUDED.MaNhanVien,
            NgayGiaoDich = v_NowVN,
            GhiChu       = EXCLUDED.GhiChu;
    END IF;

    UPDATE DatPhong
    SET TrangThai = 'Đã trả',
        GioTraThucTe = COALESCE(GioTraThucTe, v_NowVN)
    WHERE MaDatPhong = p_MaDatPhong;

    RAISE NOTICE 'Đã Check-out và xuất hóa đơn % thành công cho phòng %. Tổng thu: % VNĐ (Hoàn cọc dư: % VNĐ)', 
        p_MaHoaDon, v_SoPhong, p_TongThucThu, p_HoanCocDu;
END;
$$;


-- ============================================================================
-- PHẦN 4: CÁC VIEW THỐNG KÊ VÀ BÁO CÁO
-- ============================================================================

-- ----------------------------------------------------------------------------
-- VIEW 1: Doanh thu kinh doanh theo tháng & cơ cấu thu chi (kèm tiền cọc giữ lại từ đơn hủy)
-- ----------------------------------------------------------------------------
DROP VIEW IF EXISTS vw_KhaiThacDoanhThuTheoThang;
CREATE VIEW vw_KhaiThacDoanhThuTheoThang
WITH (security_invoker = true) AS
WITH hd_thang AS (
    SELECT
        TO_CHAR(COALESCE(hd.NgayThanhToan, hd.NgayLap), 'YYYY-MM')                     AS ThangNam,
        COUNT(hd.MaHoaDon)                                                             AS TongSoHoaDon,
        COALESCE(SUM(hd.TienPhong), 0)                                                 AS DoanhThuTienPhong,
        COALESCE(SUM(hd.TienDichVu), 0)                                                AS DoanhThuDichVu,
        COALESCE(SUM(hd.TienGiamGia), 0)                                               AS TongTienUuDai,
        COALESCE(SUM(GREATEST(0, hd.TienPhong + hd.TienDichVu - hd.TienGiamGia)), 0)   AS DoanhThuThucThu,
        COALESCE(ROUND(AVG(GREATEST(0, hd.TienPhong + hd.TienDichVu - hd.TienGiamGia)), 2), 0) AS GiaTriHoaDonTrungBinh,
        COUNT(CASE WHEN COALESCE(hd.MaPTTT, 'TM') <> 'TM' THEN 1 END)                  AS SoGiaoDichKhongTienMat,
        COALESCE(SUM(hd.TienDatCoc), 0)                                                AS TongTienDatCocDaKhauTru,
        COALESCE(SUM(hd.TongTien), 0)                                                  AS ConThuTaiQuay
    FROM HoaDon hd
    WHERE hd.TrangThai = 'Đã thanh toán'
    GROUP BY TO_CHAR(COALESCE(hd.NgayThanhToan, hd.NgayLap), 'YYYY-MM')
),
coc_huy_don AS (
    SELECT
        dp.MaDatPhong,
        TO_CHAR(COALESCE(dp.NgayHuy, MAX(CASE WHEN pc.LoaiGiaoDich = 'Thu' THEN pc.NgayGiaoDich END), dp.NgayTra::timestamp), 'YYYY-MM') AS ThangNam,
        GREATEST(0, COALESCE(SUM(CASE WHEN pc.LoaiGiaoDich = 'Thu' THEN pc.SoTien ELSE 0 END), 0)
                  - COALESCE(SUM(CASE WHEN pc.LoaiGiaoDich = 'Hoan' THEN pc.SoTien ELSE 0 END), 0)) AS TienCocGiuLai
    FROM DatPhong dp
    JOIN PhieuDatCoc pc ON pc.MaDatPhong = dp.MaDatPhong
    WHERE dp.TrangThai = 'Đã hủy'
    GROUP BY dp.MaDatPhong, dp.NgayHuy, dp.NgayTra
),
coc_huy_thang AS (
    SELECT ThangNam, COALESCE(SUM(TienCocGiuLai), 0) AS DoanhThuCocGiuLai
    FROM coc_huy_don
    WHERE TienCocGiuLai > 0
    GROUP BY ThangNam
)
SELECT
    COALESCE(h.ThangNam, c.ThangNam)                                        AS ThangNam,
    COALESCE(h.TongSoHoaDon, 0)                                             AS TongSoHoaDon,
    COALESCE(h.DoanhThuTienPhong, 0)                                        AS DoanhThuTienPhong,
    COALESCE(h.DoanhThuDichVu, 0)                                           AS DoanhThuDichVu,
    COALESCE(h.TongTienUuDai, 0)                                            AS TongTienUuDai,
    COALESCE(h.DoanhThuThucThu, 0)                                          AS DoanhThuThucThu,
    COALESCE(h.GiaTriHoaDonTrungBinh, 0)                                    AS GiaTriHoaDonTrungBinh,
    COALESCE(h.SoGiaoDichKhongTienMat, 0)                                   AS SoGiaoDichKhongTienMat,
    COALESCE(h.TongTienDatCocDaKhauTru, 0)                                  AS TongTienDatCocDaKhauTru,
    COALESCE(h.ConThuTaiQuay, 0)                                            AS ConThuTaiQuay,
    COALESCE(c.DoanhThuCocGiuLai, 0)                                        AS DoanhThuCocGiuLai,
    COALESCE(h.DoanhThuThucThu, 0) + COALESCE(c.DoanhThuCocGiuLai, 0)       AS TongDoanhThuKinhDoanh
FROM hd_thang h
FULL JOIN coc_huy_thang c ON c.ThangNam = h.ThangNam
ORDER BY COALESCE(h.ThangNam, c.ThangNam) DESC;


-- ----------------------------------------------------------------------------
-- VIEW 2: Tỷ lệ lấp đầy phòng theo từng Loại phòng (chỉ tính trên phòng khả dụng, ẩn loại 0 phòng)
-- ----------------------------------------------------------------------------
DROP VIEW IF EXISTS vw_KhaiThacCongSuatLoaiPhong;
CREATE VIEW vw_KhaiThacCongSuatLoaiPhong
WITH (security_invoker = true) AS
SELECT 
    lp.MaLoai,
    lp.TenLoai,
    lp.GiaMotDem,
    COUNT(DISTINCT p.MaPhong) AS TongSoPhong,
    COUNT(DISTINCT CASE WHEN dp_active.MaPhong IS NOT NULL THEN p.MaPhong END) AS SoPhongDangCoKhach,
    COUNT(DISTINCT CASE WHEN p.TinhTrang = 'Bảo trì' THEN p.MaPhong END) AS SoPhongBaoTri,
    COUNT(DISTINCT CASE WHEN p.TinhTrang = 'Hoạt động' AND dp_active.MaPhong IS NULL THEN p.MaPhong END) AS SoPhongSanSangDonKhach,
    COALESCE(ROUND(
        COUNT(DISTINCT CASE WHEN dp_active.MaPhong IS NOT NULL THEN p.MaPhong END)::NUMERIC / 
        NULLIF(COUNT(DISTINCT CASE WHEN p.TinhTrang = 'Hoạt động' THEN p.MaPhong END), 0) * 100, 
        2
    ), 0.00) AS TyLeLapDayPhanTram,
    COUNT(DISTINCT CASE WHEN p.TinhTrang = 'Hoạt động' THEN p.MaPhong END) AS SoPhongKhaDung
FROM LoaiPhong lp
JOIN Phong p ON lp.MaLoai = p.MaLoai
LEFT JOIN (
    SELECT DISTINCT MaPhong
    FROM DatPhong
    WHERE TrangThai = 'Đang ở'
) dp_active ON dp_active.MaPhong = p.MaPhong
GROUP BY lp.MaLoai, lp.TenLoai, lp.GiaMotDem
ORDER BY lp.MaLoai;


-- ----------------------------------------------------------------------------
-- VIEW 3: Xếp hạng Dịch vụ phụ trợ được sử dụng nhiều nhất
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_KhaiThacTopDichVu
WITH (security_invoker = true) AS
SELECT 
    dv.MaDichVu,
    dv.TenDichVu,
    dv.LoaiDichVu,
    dv.DonGia,
    COALESCE(SUM(ct.SoLuong), 0)                             AS TongSoLuongDaBan,
    COALESCE(SUM(ct.ThanhTien), 0)                           AS TongDoanhThuDichVu,
    DENSE_RANK() OVER (ORDER BY COALESCE(SUM(ct.ThanhTien), 0) DESC) AS XepHangDoanhThu
FROM DichVu dv
LEFT JOIN (
    ChiTietHoaDon ct
    INNER JOIN HoaDon hd ON ct.MaHoaDon = hd.MaHoaDon AND hd.TrangThai = 'Đã thanh toán'
) ON dv.MaDichVu = ct.MaDichVu
GROUP BY dv.MaDichVu, dv.TenDichVu, dv.LoaiDichVu, dv.DonGia
ORDER BY TongDoanhThuDichVu DESC;


-- ----------------------------------------------------------------------------
-- VIEW 4: Phân khúc khách hàng VIP và Thân thiết (đồng bộ chuẩn với vw_LeTanKhachHangTongQuan)
-- ----------------------------------------------------------------------------
DROP VIEW IF EXISTS vw_KhaiThacKhachHangVIP;
CREATE VIEW vw_KhaiThacKhachHangVIP
WITH (security_invoker = true) AS
WITH kh_thongke AS (
    SELECT
        dp.MaKH,
        COUNT(DISTINCT dp.MaDatPhong) AS SoLanDatPhong,
        MAX(dp.NgayNhan) AS LanDatPhongGanNhat,
        COALESCE(SUM(GREATEST(0, COALESCE(hd.TienPhong, 0) + COALESCE(hd.TienDichVu, 0) - COALESCE(hd.TienGiamGia, 0))), 0) AS TongChiTieu
    FROM DatPhong dp
    LEFT JOIN HoaDon hd ON (hd.MaDatPhong = dp.MaDat OR hd.MaDatPhong = dp.MaDatPhong::TEXT)
                       AND hd.TrangThai = 'Đã thanh toán'
    WHERE dp.TrangThai IN ('Đang ở', 'Đã trả')
    GROUP BY dp.MaKH
)
SELECT 
    kh.MaKH,
    kh.MaKHHienThi,
    kh.HoTen,
    kh.SoDienThoai,
    kh.QuocTich,
    COALESCE(tk.SoLanDatPhong, 0) AS SoLanDatPhong,
    tk.LanDatPhongGanNhat,
    COALESCE(tk.TongChiTieu, 0)   AS TongChiTieu,
    CASE 
        WHEN COALESCE(tk.TongChiTieu, 0) >= 15000000 THEN 'VIP Kim Cương'
        WHEN COALESCE(tk.TongChiTieu, 0) >= 7000000 OR COALESCE(tk.SoLanDatPhong, 0) >= 10 THEN 'VIP Vàng'
        WHEN COALESCE(tk.SoLanDatPhong, 0) >= 3 THEN 'Thân thiết'
        ELSE 'Khách mới'
    END AS HangThanhVien,
    CASE
        WHEN COALESCE(tk.TongChiTieu, 0) >= 7000000 OR COALESCE(tk.SoLanDatPhong, 0) >= 10 THEN 'VIP'
        WHEN COALESCE(tk.SoLanDatPhong, 0) >= 3 THEN 'Thân thiết'
        ELSE 'Mới'
    END AS NhomKhach
FROM KhachHang kh
LEFT JOIN kh_thongke tk ON tk.MaKH = kh.MaKH
ORDER BY COALESCE(tk.TongChiTieu, 0) DESC, COALESCE(tk.SoLanDatPhong, 0) DESC;


-- ----------------------------------------------------------------------------
-- VIEW 5: Bảng tổng quan Dashboard cho Quản lý / Lễ tân ca trực
-- ----------------------------------------------------------------------------
DROP VIEW IF EXISTS vw_KhaiThacDashboardTongHop;
CREATE VIEW vw_KhaiThacDashboardTongHop
WITH (security_invoker = true) AS
WITH vn AS (
    SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh') AS now_vn
),
coc_huy_don AS (
    SELECT
        dp.MaDatPhong,
        COALESCE(dp.NgayHuy, MAX(CASE WHEN pc.LoaiGiaoDich = 'Thu' THEN pc.NgayGiaoDich END), dp.NgayTra::timestamp) AS ThoiDiemHuy,
        GREATEST(0, COALESCE(SUM(CASE WHEN pc.LoaiGiaoDich = 'Thu' THEN pc.SoTien ELSE 0 END), 0)
                  - COALESCE(SUM(CASE WHEN pc.LoaiGiaoDich = 'Hoan' THEN pc.SoTien ELSE 0 END), 0)) AS TienCocGiuLai
    FROM DatPhong dp
    JOIN PhieuDatCoc pc ON pc.MaDatPhong = dp.MaDatPhong
    WHERE dp.TrangThai = 'Đã hủy'
    GROUP BY dp.MaDatPhong, dp.NgayHuy, dp.NgayTra
)
SELECT 
    (SELECT COUNT(*) FROM Phong)                                                                                AS TongSoPhong,
    (SELECT COUNT(DISTINCT MaPhong) FROM DatPhong WHERE TrangThai = 'Đang ở')                                   AS PhongDangO,
    (SELECT COUNT(*) FROM Phong WHERE TinhTrang = 'Bảo trì')                                                    AS PhongBaoTri,
    (SELECT COUNT(*) FROM DatPhong, vn WHERE TrangThai = 'Đã đặt' AND NgayNhan = vn.now_vn::date)               AS CheckInHomNay,
    (SELECT COUNT(*) FROM DatPhong, vn WHERE TrangThai = 'Đang ở' AND NgayTra  = vn.now_vn::date)               AS CheckOutHomNay,
    (SELECT COALESCE(SUM(GREATEST(0, TienPhong + TienDichVu - TienGiamGia)), 0)
     FROM HoaDon, vn
     WHERE TrangThai = 'Đã thanh toán'
       AND COALESCE(NgayThanhToan, NgayLap)::date = vn.now_vn::date)                                            AS DoanhThuHomNay,
    (SELECT COALESCE(SUM(GREATEST(0, TienPhong + TienDichVu - TienGiamGia)), 0)
     FROM HoaDon, vn
     WHERE TrangThai = 'Đã thanh toán'
       AND DATE_TRUNC('month', COALESCE(NgayThanhToan, NgayLap)) = DATE_TRUNC('month', vn.now_vn))              AS DoanhThuThangNay,
    (SELECT COUNT(*) FROM Phong WHERE TinhTrang = 'Hoạt động')                                                  AS PhongKhaDung,
    (SELECT COALESCE(SUM(c.TienCocGiuLai), 0)
     FROM coc_huy_don c, vn
     WHERE c.TienCocGiuLai > 0 AND DATE_TRUNC('month', c.ThoiDiemHuy) = DATE_TRUNC('month', vn.now_vn))         AS DoanhThuCocGiuLaiThangNay,
    (SELECT COALESCE(SUM(c.TienCocGiuLai), 0)
     FROM coc_huy_don c
     WHERE c.TienCocGiuLai > 0)                                                                                 AS TongDoanhThuCocGiuLai;


-- ============================================================================
-- PHẦN 5: TẠO CHỈ MỤC TỐI ƯU TRUY VẤN (INDEX)
-- ============================================================================

DROP INDEX IF EXISTS IX_DatPhong_Phong_Ngay;

CREATE INDEX IF NOT EXISTS IX_DatPhong_NgayNhan_NgayTra 
    ON DatPhong (NgayNhan, NgayTra, TrangThai);

CREATE INDEX IF NOT EXISTS IX_DatPhong_Phong_TrangThai 
    ON DatPhong (MaPhong, TrangThai, NgayNhan, NgayTra);

CREATE INDEX IF NOT EXISTS IX_KhachHang_SDT_HoTen
    ON KhachHang (SoDienThoai, HoTen);

CREATE INDEX IF NOT EXISTS IX_HoaDon_NgayThanhToan_TrangThai 
    ON HoaDon (NgayThanhToan, TrangThai, TongTien);

CREATE INDEX IF NOT EXISTS IX_ChiTietHoaDon_MaHD 
    ON ChiTietHoaDon (MaHoaDon, MaDichVu);

CREATE INDEX IF NOT EXISTS IX_Voucher_Code_HieuLuc 
    ON Voucher (Code, TrangThai, NgayHetHan);


-- ============================================================================
-- PHẦN 6: PHÂN QUYỀN TRUY CẬP CƠ SỞ DỮ LIỆU
-- ============================================================================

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

REVOKE ALL ON ALL TABLES IN SCHEMA public FROM role_xac_thuc_ks;
GRANT USAGE ON SCHEMA public TO role_xac_thuc_ks;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO role_xac_thuc_ks;
GRANT INSERT ON NhatKyBaoMat TO role_xac_thuc_ks;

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
