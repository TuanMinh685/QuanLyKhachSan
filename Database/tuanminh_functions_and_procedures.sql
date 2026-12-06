-- ============================================================================
-- TRƯỜNG ĐẠI HỌC VĂN HIẾN - KHOA CÔNG NGHỆ THÔNG TIN
-- HỌC PHẦN: CHUYÊN ĐỀ 1 - KHAI THÁC HỆ CƠ SỞ DỮ LIỆU (MÃ HP: INT51309 - 6 TÍN CHỈ)
-- GIẢNG VIÊN HƯỚNG DẪN: ThS. LƯƠNG THÁI HIỀN (Email: hienlt@vhu.edu.vn)
-- ĐỀ TÀI: KHAI THÁC & QUẢN TRỊ CSDL HỆ THỐNG QUẢN LÝ KHÁCH SẠN AN NHIÊN
-- THÀNH VIÊN PHỤ TRÁCH: LÊ TRẦN TUẤN MINH (TRƯỞNG NHÓM - MSSV: 221A010993)
-- NHIỆM VỤ: THỦ TỤC & HÀM NGHIỆP VỤ XỬ LÝ GIAO DỊCH TRONG CSDL
-- HỆ QUẢN TRỊ CSDL: POSTGRESQL 15+ / SUPABASE CLOUD
-- ============================================================================

-- ============================================================================
-- PHẦN 0: ĐẢM BẢO BẢNG PHỤ TRỢ (NHẬT KÝ HỆ THỐNG & PHIẾU ĐẶT CỌC) TỒN TẠI
-- ============================================================================
CREATE TABLE IF NOT EXISTS NhatKyHeThong (
    MaNhatKy        SERIAL PRIMARY KEY,
    LoaiHanhDong    VARCHAR(50)   NOT NULL,
    BangTacDong     VARCHAR(50)   NOT NULL,
    KhoaChinh       VARCHAR(50)   NOT NULL,
    GiaTriCu        TEXT          NULL,
    GiaTriMoi       TEXT          NULL,
    NguoiThucHien   VARCHAR(100)  DEFAULT CURRENT_USER,
    ThoiGian        TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    MoTaChiTiet     TEXT          NULL
);

CREATE TABLE IF NOT EXISTS PhieuDatCoc (
    MaPhieu         SERIAL PRIMARY KEY,
    MaDatPhong      INT           NOT NULL REFERENCES DatPhong(MaDatPhong) ON DELETE CASCADE,
    LoaiGiaoDich    VARCHAR(10)   NOT NULL CHECK (LoaiGiaoDich IN ('Thu', 'Hoan')),
    SoTien          NUMERIC(18,2) NOT NULL,
    PhuongThuc      VARCHAR(10)   NOT NULL DEFAULT 'TM' CHECK (PhuongThuc IN ('TM', 'CK', 'POS')),
    NgayGiaoDich    TIMESTAMP     NOT NULL DEFAULT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh'),
    MaNhanVien      INT           NULL REFERENCES NhanVien(MaNhanVien),
    GhiChu          VARCHAR(200)  NULL,
    CONSTRAINT CK_PhieuDatCoc_SoTien CHECK ((LoaiGiaoDich = 'Thu' AND SoTien > 0) OR (LoaiGiaoDich = 'Hoan' AND SoTien >= 0)),
    CONSTRAINT uq_phieudatcoc_don_loai UNIQUE (MaDatPhong, LoaiGiaoDich)
);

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


-- ============================================================================
-- PHẦN 1: HÀM NGHIỆP VỤ (FUNCTIONS)
-- ============================================================================

-- ----------------------------------------------------------------------------
-- FUNCTION 1: Tìm kiếm phòng trống theo khoảng ngày & sức chứa
-- Nghiệp vụ:
--  - Chỉ lọc các phòng có trạng thái vận hành p.TinhTrang = 'Hoạt động' (không bảo trì).
--  - Kiểm tra không trùng khoảng thời gian với các đơn đặt phòng đang ở trạng thái
--    'Đã đặt' hoặc 'Đang ở' trong khoảng [p_NgayNhan, p_NgayTra).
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
-- FUNCTION 2: Tính toán chi tiết chi phí đặt phòng (Ước tính giá phòng & tiền cọc 30%)
-- Nghiệp vụ: Tính số đêm lưu trú thực tế, phụ thu người lớn/trẻ em, tính thuế VAT
-- và đề xuất mức cọc 30% làm tròn nghìn để thu cọc khách hàng.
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

    -- Phụ thu nếu trên 2 người lớn (150.000 đ/người/đêm)
    IF p_SoNguoiLon > 2 THEN
        v_PhuThu := v_PhuThu + ((p_SoNguoiLon - 2) * 150000 * v_SoDem);
    END IF;

    -- Phụ thu trẻ em (80.000 đ/bé/đêm)
    IF p_SoTreEm > 0 THEN
        v_PhuThu := v_PhuThu + (p_SoTreEm * 80000 * v_SoDem);
    END IF;

    -- Thuế và phí
    v_Thue := ROUND((v_TienGoc + v_PhuThu) * p_PhanTramVAT, 0);
    v_Tong := v_TienGoc + v_PhuThu + v_Thue;

    RETURN QUERY
    SELECT 
        v_SoDem,
        v_TienGoc,
        v_PhuThu,
        v_Thue,
        v_Tong,
        ROUND(v_Tong * 0.30, -3); -- Tiền cọc 30% làm tròn nghìn
END;
$$;


-- ============================================================================
-- PHẦN 2: THỦ TỤC NGHIỆP VỤ (STORED PROCEDURES)
-- ============================================================================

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
        RAISE EXCEPTION 'Chưa đến ngày nhận phòng (Ngày nhận: %). Chỉ được nhận phòng từ ngày nhận trở đi!', v_NgayNhan;
    END IF;

    IF v_NgayTra <= v_HomNay THEN
        RAISE EXCEPTION 'Đơn đặt phòng đã quá hạn (Ngày trả: %). Vui lòng hủy đơn!', v_NgayTra;
    END IF;

    IF EXISTS (
        SELECT 1 FROM DatPhong
        WHERE MaPhong = v_MaPhong AND TrangThai = 'Đang ở' AND MaDatPhong <> p_MaDatPhong
    ) THEN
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
-- PROCEDURE 2: Quy trình Check-out, quyết toán hóa đơn và hoàn cọc dư
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_ThucHienCheckOut(INT, VARCHAR, INT, VARCHAR, INT);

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
    -- 0. Kiểm tra phương thức thanh toán phải tồn tại và đang kích hoạt
    IF NOT EXISTS (
        SELECT 1 FROM PhuongThucThanhToan
        WHERE MaPTTT = COALESCE(p_MaPTTT, 'TM') AND COALESCE(KichHoat, TRUE) = TRUE
    ) THEN
        RAISE EXCEPTION 'Phương thức thanh toán % không tồn tại hoặc đang tạm ngưng!', COALESCE(p_MaPTTT, 'TM');
    END IF;

    PERFORM pg_advisory_xact_lock(20261023, p_MaDatPhong);

    -- 1. Khóa dòng DatPhong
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

    -- 2. Sinh mã hóa đơn chuẩn HDYYYYMMDDXXXX chống trùng tuyệt đối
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

    -- 3. Đảm bảo bản ghi HoaDon đích tồn tại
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

    -- 4. Xử lý dịch vụ phát sinh: đối chiếu bảng DichVu để lấy đơn giá gốc & chặn dịch vụ tạm ngưng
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

    -- 5. Kiểm tra điều kiện và tính giảm giá Voucher (chặn giảm giá tự do đối với Lễ tân)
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

    -- 6. Tổng tiền thực tế cần thu và tiền hoàn cọc dư
    p_TongThucThu := GREATEST(0, (v_TienPhong + v_TienDV - v_TienGiam) - v_TienCoc);
    p_HoanCocDu   := LEAST(v_TienCoc, GREATEST(0, v_TienCoc - GREATEST(0, v_TienPhong + v_TienDV - v_TienGiam)));

    -- 7. Cập nhật chốt hóa đơn 'Đã thanh toán'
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

    -- 8. Ghi sổ hoàn cọc dư vào bảng PhieuDatCoc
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

    -- 9. Cập nhật đơn đặt phòng sang 'Đã trả' (Trigger 1 tự đồng bộ trạng thái phòng & ghi log CHECK_OUT)
    UPDATE DatPhong
    SET TrangThai = 'Đã trả',
        GioTraThucTe = COALESCE(GioTraThucTe, v_NowVN)
    WHERE MaDatPhong = p_MaDatPhong;

    RAISE NOTICE 'Đã Check-out và xuất hóa đơn % thành công cho phòng %. Tổng thu: % VNĐ (Hoàn cọc dư: % VNĐ)', 
        p_MaHoaDon, v_SoPhong, p_TongThucThu, p_HoanCocDu;
END;
$$;


-- ============================================================================
-- PHẦN 3: MỘT SỐ LỆNH KIỂM THỬ HÀM VÀ THỦ TỤC
-- ============================================================================

-- 1. Demo Hàm tìm phòng trống:
SELECT * FROM fn_TimPhongTrong(CURRENT_DATE + 1, CURRENT_DATE + 4, 2, NULL);

-- 2. Demo Hàm tính chi phí dự kiến & tiền cọc 30%:
SELECT * FROM fn_TinhToanChiPhiDatPhong(800000, CURRENT_DATE, CURRENT_DATE + 3, 2, 1, 0.10);
