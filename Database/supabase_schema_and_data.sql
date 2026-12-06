-- ============================================================================
-- SCRIPT TẠO DATABASE VÀ DỮ LIỆU MẪU CHO SUPABASE (POSTGRESQL)
-- Đồ án Quản Lý Khách Sạn
-- ============================================================================

CREATE SCHEMA IF NOT EXISTS extensions;
CREATE EXTENSION IF NOT EXISTS btree_gist;
SELECT set_config('search_path', current_schema() || ', extensions', false);

-- 0. Xóa bảng cũ nếu tồn tại (theo thứ tự khóa ngoại)
DROP VIEW IF EXISTS vw_LeTanKhachHangTongQuan CASCADE;
DROP TABLE IF EXISTS NhatKyBaoMat CASCADE;
DROP TABLE IF EXISTS NhatKyHeThong CASCADE;
DROP TABLE IF EXISTS PhieuDatCoc CASCADE;
DROP TABLE IF EXISTS ChiTietHoaDon CASCADE;
DROP TABLE IF EXISTS HoaDon CASCADE;
DROP TABLE IF EXISTS Voucher CASCADE;
DROP TABLE IF EXISTS PhuongThucThanhToan CASCADE;
DROP TABLE IF EXISTS DichVu CASCADE;
DROP TABLE IF EXISTS DatPhong CASCADE;
DROP TABLE IF EXISTS KhachHang CASCADE;
DROP TABLE IF EXISTS TaiKhoan CASCADE;
DROP TABLE IF EXISTS NhanVien CASCADE;
DROP TABLE IF EXISTS Phong CASCADE;
DROP TABLE IF EXISTS LoaiPhong CASCADE;

-- ============================================================================
-- 1. LOẠI PHÒNG
-- ============================================================================
CREATE TABLE LoaiPhong (
    MaLoai          SERIAL PRIMARY KEY,
    TenLoai         VARCHAR(50)   NOT NULL UNIQUE,
    GiaMotDem       NUMERIC(18,2) NOT NULL,
    SoNguoiToiDa    INT           NOT NULL DEFAULT 2,
    CONSTRAINT ck_loaiphong_giatri CHECK (GiaMotDem > 0 AND SoNguoiToiDa >= 1)
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_loaiphong_tenloai ON LoaiPhong (LOWER(btrim(TenLoai)));

-- ============================================================================
-- 2. PHÒNG
-- ============================================================================
CREATE TABLE Phong (
    MaPhong         SERIAL PRIMARY KEY,
    SoPhong         VARCHAR(20)   NOT NULL UNIQUE,
    Tang            INT           NOT NULL,
    MaLoai          INT           NOT NULL REFERENCES LoaiPhong(MaLoai),
    MoTaGiuong      VARCHAR(100)  NULL,
    DienTich        NUMERIC(6,2)  NULL,
    TinhTrang       VARCHAR(30)   NOT NULL DEFAULT 'Hoạt động',
    HinhAnh         TEXT          NULL,
    TienNghi        TEXT          NULL,
    GhiChu          TEXT          NULL,
    CONSTRAINT CK_Phong_TinhTrang CHECK (TinhTrang IN ('Hoạt động', 'Bảo trì')),
    CONSTRAINT ck_phong_tang_dientich CHECK (Tang >= 1 AND (DienTich IS NULL OR DienTich > 0))
);

-- ============================================================================
-- 3. NHÂN VIÊN & TÀI KHOẢN
-- ============================================================================
CREATE TABLE NhanVien (
    MaNhanVien      SERIAL PRIMARY KEY,
    HoTen           VARCHAR(100)  NOT NULL,
    ChucVu          VARCHAR(50)   NOT NULL,
    SoDienThoai     VARCHAR(20)   NOT NULL,
    TrangThai       VARCHAR(20)   NOT NULL DEFAULT 'Đang làm việc',
    CONSTRAINT ck_nhanvien_trangthai CHECK (TrangThai IN ('Đang làm việc', 'Đã nghỉ việc', 'Tạm nghỉ'))
);

CREATE TABLE TaiKhoan (
    MaTaiKhoan      SERIAL PRIMARY KEY,
    TenDangNhap     VARCHAR(50)   NOT NULL UNIQUE,
    MatKhau         VARCHAR(255)  NOT NULL,
    VaiTro          VARCHAR(20)   NOT NULL,
    MaNhanVien      INT           NOT NULL UNIQUE REFERENCES NhanVien(MaNhanVien),
    CONSTRAINT ck_taikhoan_vaitro CHECK (VaiTro IN ('Admin', 'LeTan'))
);

-- ============================================================================
-- 4. KHÁCH HÀNG
-- ============================================================================
CREATE TABLE KhachHang (
    MaKH            SERIAL PRIMARY KEY,
    MaKHHienThi     VARCHAR(20) GENERATED ALWAYS AS ('KH' || LPAD(MaKH::TEXT, 6, '0')) STORED,
    HoTen           VARCHAR(100)  NOT NULL,
    SoDienThoai     VARCHAR(20)   NOT NULL UNIQUE,
    GioiTinh        VARCHAR(10)   NULL,
    NgaySinh        DATE          NULL,
    QuocTich        VARCHAR(50)   NOT NULL DEFAULT 'Việt Nam',
    Email           VARCHAR(100)  NULL,
    DiaChi          VARCHAR(255)  NULL,
    CCCD            VARCHAR(30)   NULL,
    GhiChu          VARCHAR(500)  NULL,
    DongYNhanUuDai  BOOLEAN       NOT NULL DEFAULT FALSE,
    NgayTao         TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    NgayCapNhat     TIMESTAMP     NULL,
    CONSTRAINT ck_khachhang_gioitinh CHECK (GioiTinh IS NULL OR GioiTinh IN ('Nam', 'Nữ', 'Khác'))
);
CREATE UNIQUE INDEX UX_KhachHang_CCCD ON KhachHang (btrim(CCCD)) WHERE NULLIF(btrim(CCCD), '') IS NOT NULL;

-- ============================================================================
-- 5. ĐẶT PHÒNG
-- ============================================================================
CREATE TABLE DatPhong (
    MaDatPhong      SERIAL PRIMARY KEY,
    MaDat           VARCHAR(20)   NOT NULL UNIQUE,
    MaKH            INT           NOT NULL REFERENCES KhachHang(MaKH),
    MaPhong         INT           NOT NULL REFERENCES Phong(MaPhong),
    NgayNhan        DATE          NOT NULL,
    NgayTra         DATE          NOT NULL,
    SoDem           INT GENERATED ALWAYS AS (GREATEST(1, (NgayTra - NgayNhan))) STORED,
    SoNguoiLon      INT           NOT NULL DEFAULT 1,
    SoTreEm         INT           NOT NULL DEFAULT 0,
    GiaMotDem       NUMERIC(18,2) NOT NULL,
    PhuThu          NUMERIC(18,2) NOT NULL DEFAULT 0,
    ThueVaPhi       NUMERIC(18,2) NOT NULL DEFAULT 0,
    TongTien        NUMERIC(18,2) NOT NULL,
    TienCoc         NUMERIC(18,2) NOT NULL DEFAULT 0,
    TrangThai       VARCHAR(20)   NOT NULL DEFAULT 'Đã đặt',
    MaNhanVien      INT           NULL REFERENCES NhanVien(MaNhanVien),
    GioNhanThucTe   TIMESTAMP     NULL,
    GioTraThucTe    TIMESTAMP     NULL,
    NgayHuy         TIMESTAMP     NULL,
    LyDoHuy         VARCHAR(200)  NULL,
    NgayTao         TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT CK_DatPhong_TrangThai CHECK (TrangThai IN ('Đã đặt', 'Đang ở', 'Đã trả', 'Đã hủy')),
    CONSTRAINT ck_datphong_ngay CHECK (NgayTra > NgayNhan),
    CONSTRAINT ck_datphong_songuoi CHECK (SoNguoiLon >= 1 AND SoTreEm >= 0),
    CONSTRAINT ck_datphong_tien CHECK (GiaMotDem >= 0 AND PhuThu >= 0 AND ThueVaPhi >= 0 AND TongTien >= 0 AND TienCoc >= 0 AND TienCoc <= TongTien),
    CONSTRAINT ex_datphong_khong_trung_lich EXCLUDE USING gist (MaPhong WITH =, daterange(NgayNhan, NgayTra, '[)') WITH &&) WHERE (TrangThai IN ('Đã đặt', 'Đang ở'))
);
CREATE INDEX IX_DatPhong_Phong_Ngay ON DatPhong(MaPhong, NgayNhan, NgayTra);
CREATE UNIQUE INDEX IF NOT EXISTS ux_datphong_mot_khach_dang_o ON DatPhong(MaPhong) WHERE TrangThai = 'Đang ở';

-- ============================================================================
-- 6. DỊCH VỤ
-- ============================================================================
CREATE TABLE DichVu (
    MaDichVu        VARCHAR(20)   NOT NULL PRIMARY KEY,
    TenDichVu       VARCHAR(100)  NOT NULL,
    LoaiDichVu      VARCHAR(30)   NOT NULL DEFAULT 'Ăn uống',
    DonGia          NUMERIC(18,2) NOT NULL,
    DonViTinh       VARCHAR(20)   NOT NULL DEFAULT 'Lần',
    TrangThai       BOOLEAN       NOT NULL DEFAULT TRUE,
    CONSTRAINT ck_dichvu_dongia CHECK (DonGia >= 0)
);

-- ============================================================================
-- 7. PHƯƠNG THỨC THANH TOÁN
-- ============================================================================
CREATE TABLE PhuongThucThanhToan (
    MaPhuongThuc    SERIAL PRIMARY KEY,
    MaPTTT          VARCHAR(10)   NOT NULL UNIQUE,
    TenPhuongThuc   VARCHAR(50)   NOT NULL UNIQUE,
    MoTa            VARCHAR(200)  NULL,
    KichHoat        BOOLEAN       NOT NULL DEFAULT TRUE
);

-- ============================================================================
-- 8. VOUCHER KHUYẾN MÃI
-- ============================================================================
CREATE TABLE Voucher (
    MaVoucher       SERIAL PRIMARY KEY,
    Code            VARCHAR(30)   NOT NULL UNIQUE,
    TenChuongTrinh  VARCHAR(100)  NOT NULL DEFAULT 'Khuyến mãi',
    LoaiGiam        VARCHAR(10)   NOT NULL CHECK (LoaiGiam IN ('PhanTram', 'SoTien')),
    GiaTri          NUMERIC(18,2) NOT NULL,
    DonToiThieu     NUMERIC(18,2) NOT NULL DEFAULT 0,
    NgayBatDau      DATE          NOT NULL,
    NgayHetHan      DATE          NOT NULL,
    SoLuong         INT           NULL,
    TrangThai       BOOLEAN       NOT NULL DEFAULT TRUE,
    CONSTRAINT ck_voucher_ngay CHECK (NgayHetHan >= NgayBatDau),
    CONSTRAINT ck_voucher_giatri CHECK (GiaTri > 0 AND DonToiThieu >= 0 AND (SoLuong IS NULL OR SoLuong >= 0) AND (LoaiGiam <> 'PhanTram' OR GiaTri <= 100))
);

-- ============================================================================
-- 9. HÓA ĐƠN
-- ============================================================================
CREATE TABLE HoaDon (
    MaHoaDon        VARCHAR(20)   NOT NULL PRIMARY KEY,
    MaDatPhong      VARCHAR(30)   NULL REFERENCES DatPhong(MaDat) ON UPDATE CASCADE ON DELETE SET NULL,
    NgayLap         TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    NgayThanhToan   TIMESTAMP     NULL,
    TienPhong       NUMERIC(18,2) NOT NULL DEFAULT 0,
    TienDichVu      NUMERIC(18,2) NOT NULL DEFAULT 0,
    TienGiamGia     NUMERIC(18,2) NOT NULL DEFAULT 0,
    TienDatCoc      NUMERIC(18,2) NOT NULL DEFAULT 0,
    TongTien        NUMERIC(18,2) NOT NULL DEFAULT 0,
    MaPTTT          VARCHAR(10)   NOT NULL DEFAULT 'TM' REFERENCES PhuongThucThanhToan(MaPTTT) ON UPDATE CASCADE,
    MaVoucher       INT           NULL REFERENCES Voucher(MaVoucher),
    TrangThai       VARCHAR(30)   NOT NULL DEFAULT 'Đã thanh toán',
    LoaiHoaDon      VARCHAR(20)   NOT NULL DEFAULT 'ThanhToanPhong',
    CONSTRAINT ck_hoadon_loaihoadon CHECK (LoaiHoaDon IN ('ThanhToanPhong', 'DichVuRieng')),
    CONSTRAINT ck_hoadon_trangthai CHECK (TrangThai IN ('Chưa thanh toán', 'Đã thanh toán', 'Đã hủy')),
    CONSTRAINT ck_hoadon_tien CHECK (TienPhong >= 0 AND TienDichVu >= 0 AND TienGiamGia >= 0 AND TienDatCoc >= 0 AND TongTien >= 0)
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_hoadon_da_thanh_toan_don ON HoaDon(MaDatPhong) WHERE TrangThai = 'Đã thanh toán' AND LoaiHoaDon = 'ThanhToanPhong' AND MaDatPhong IS NOT NULL;

-- ============================================================================
-- 10. CHI TIẾT HÓA ĐƠN
-- ============================================================================
CREATE TABLE ChiTietHoaDon (
    MaCTHD          SERIAL PRIMARY KEY,
    MaHoaDon        VARCHAR(20)   NOT NULL REFERENCES HoaDon(MaHoaDon) ON UPDATE CASCADE ON DELETE CASCADE,
    MaDichVu        VARCHAR(20)   NOT NULL REFERENCES DichVu(MaDichVu),
    SoLuong         NUMERIC(10,2) NOT NULL DEFAULT 1,
    DonGia          NUMERIC(18,2) NOT NULL,
    ThanhTien       NUMERIC(18,2) NOT NULL,
    CONSTRAINT ck_cthd_giatri CHECK (SoLuong > 0 AND DonGia >= 0 AND ThanhTien >= 0)
);

-- ============================================================================
-- 10B. SỔ PHIẾU ĐẶT CỌC & NHẬT KÝ HỆ THỐNG / BẢO MẬT
-- ============================================================================
CREATE TABLE PhieuDatCoc (
    MaPhieu         SERIAL PRIMARY KEY,
    MaDatPhong      INT           NOT NULL REFERENCES DatPhong(MaDatPhong) ON DELETE CASCADE,
    LoaiGiaoDich    VARCHAR(10)   NOT NULL CHECK (LoaiGiaoDich IN ('Thu', 'Hoan')),
    SoTien          NUMERIC(18,2) NOT NULL,
    PhuongThuc      VARCHAR(10)   NOT NULL DEFAULT 'TM' CHECK (PhuongThuc IN ('TM', 'CK', 'POS')),
    MaNhanVien      INT           NULL REFERENCES NhanVien(MaNhanVien),
    NgayGiaoDich    TIMESTAMP     NOT NULL DEFAULT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh'),
    GhiChu          VARCHAR(200)  NULL,
    CONSTRAINT CK_PhieuDatCoc_SoTien CHECK ((LoaiGiaoDich = 'Thu' AND SoTien > 0) OR (LoaiGiaoDich = 'Hoan' AND SoTien >= 0)),
    CONSTRAINT UQ_PhieuDatCoc_Don_Loai UNIQUE (MaDatPhong, LoaiGiaoDich)
);

CREATE TABLE NhatKyHeThong (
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

CREATE TABLE NhatKyBaoMat (
    MaNhatKy        SERIAL PRIMARY KEY,
    TaiKhoan        VARCHAR(50)   NOT NULL,
    HanhDong        VARCHAR(100)  NOT NULL,
    ChiTiet         TEXT          NULL,
    MayTram         VARCHAR(100)  NULL,
    ThoiGian        TIMESTAMP     NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- ============================================================================
-- 11. VIEW CHO LỄ TÂN & KHÁCH HÀNG
-- ============================================================================
CREATE OR REPLACE VIEW vw_LeTanKhachHangTongQuan
WITH (security_invoker = true) AS
WITH kh_thongke AS (
    SELECT dp.MaKH,
           COUNT(DISTINCT dp.MaDatPhong) AS SoLan,
           MAX(dp.NgayNhan) AS GanNhat,
           COALESCE(SUM(GREATEST(0, COALESCE(hd.TienPhong, 0) + COALESCE(hd.TienDichVu, 0) - COALESCE(hd.TienGiamGia, 0))), 0) AS TongChiTieu
    FROM DatPhong dp
    LEFT JOIN HoaDon hd ON (hd.MaDatPhong = dp.MaDat OR hd.MaDatPhong = dp.MaDatPhong::TEXT)
                       AND hd.TrangThai = 'Đã thanh toán'
    WHERE dp.TrangThai IN ('Đang ở', 'Đã trả')
    GROUP BY dp.MaKH
)
SELECT  k.MaKH                AS MaKhachHang,
        k.MaKHHienThi         AS MaKH,
        k.HoTen,
        k.SoDienThoai         AS DienThoai,
        k.GioiTinh, k.NgaySinh, k.QuocTich, k.Email, k.DiaChi,
        k.CCCD                AS SoGiayTo,
        k.GhiChu, k.DongYNhanUuDai, k.NgayTao, k.NgayCapNhat,
        COALESCE(t.SoLan, 0)  AS SoLanLuuTru,
        t.GanNhat             AS LanLuuTruGanNhat,
        CASE WHEN COALESCE(t.TongChiTieu, 0) >= 7000000 OR COALESCE(t.SoLan, 0) >= 10 THEN 'VIP'
             WHEN COALESCE(t.SoLan, 0) >= 3 THEN 'Thân thiết'
             ELSE 'Mới' END   AS NhomKhach,
        COALESCE(t.TongChiTieu, 0) AS TongChiTieu,
        CASE WHEN COALESCE(t.TongChiTieu, 0) >= 15000000 THEN 'VIP Kim Cương'
             WHEN COALESCE(t.TongChiTieu, 0) >= 7000000 OR COALESCE(t.SoLan, 0) >= 10 THEN 'VIP Vàng'
             WHEN COALESCE(t.SoLan, 0) >= 3 THEN 'Thân thiết'
             ELSE 'Khách mới' END AS HangThanhVien
FROM KhachHang k
LEFT JOIN kh_thongke t ON t.MaKH = k.MaKH;


-- ============================================================================
-- 12. DỮ LIỆU MẪU (SEED DATA)
-- ============================================================================

-- Loại phòng & Phòng
INSERT INTO LoaiPhong (TenLoai, GiaMotDem, SoNguoiToiDa) VALUES
 ('Standard', 500000, 2),
 ('Deluxe', 800000, 3),
 ('Suite', 1500000, 4);

INSERT INTO Phong (SoPhong, Tang, MaLoai, MoTaGiuong, DienTich, HinhAnh, TienNghi, GhiChu) VALUES
 ('P101', 1, 1, '1 giường đôi', 22, 'https://images.unsplash.com/photo-1590490360182-c33d57733427?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 43 inch, Điều hòa 2 chiều, Bình đun siêu tốc', 'Phòng tầng 1 yên tĩnh'),
 ('P102', 1, 1, '2 giường đơn', 22, 'https://images.unsplash.com/photo-1566665797739-1674de7a421a?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 43 inch, Điều hòa 2 chiều, Tủ lạnh mini', 'Phòng Twin tiện nghi'),
 ('P201', 2, 2, '1 giường king', 30, 'https://images.unsplash.com/photo-1582719478250-c89cae4dc85b?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 55 inch, Minibar, Ban công thoáng mát', 'Phòng Deluxe tầng 2'),
 ('P202', 2, 2, '2 giường đôi', 32, 'https://images.unsplash.com/photo-1618773928121-c32242e63f39?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 55 inch, Bồn tắm nằm, Minibar', 'Phù hợp nhóm bạn'),
 ('P301', 3, 3, '1 giường king + sofa', 45, 'https://images.unsplash.com/photo-1578683010236-d716f9a3f461?auto=format&fit=crop&w=800&q=80', 'Phòng khách riêng, Bồn tắm Jacuzzi, Smart TV 65 inch, Máy pha cà phê', 'Phòng Suite cao cấp'),
 ('P103', 1, 1, '1 giường đôi', 22, 'https://images.unsplash.com/photo-1590490360182-c33d57733427?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 43 inch, Điều hòa 2 chiều, Minibar', 'Gần sảnh lễ tân'),
 ('P104', 1, 1, '2 giường đơn', 22, 'https://images.unsplash.com/photo-1566665797739-1674de7a421a?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 43 inch, Tủ lạnh mini, Két sắt an toàn', 'Hướng sân vườn'),
 ('P203', 2, 2, '1 giường king', 30, 'https://images.unsplash.com/photo-1582719478250-c89cae4dc85b?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 55 inch, Ban công, Bàn làm việc rộng', 'Phù hợp khách công tác'),
 ('P204', 2, 2, '2 giường đôi', 32, 'https://images.unsplash.com/photo-1618773928121-c32242e63f39?auto=format&fit=crop&w=800&q=80', 'Wifi 6, Smart TV 55 inch, Bồn tắm đứng & nằm, Minibar', 'Hướng hồ bơi'),
 ('P302', 3, 3, '1 giường king view biển', 48, 'https://images.unsplash.com/photo-1611892440504-42a792e24d32?auto=format&fit=crop&w=800&q=80', 'Ban công toàn cảnh, Bồn tắm massage, Smart TV 65 inch, Sofa cao cấp', 'Suite tầng cao thoáng rộng');

-- Nhân viên & Tài khoản (mật khẩu băm chuẩn PBKDF2-SHA256 + Salt ngẫu nhiên 210.000 vòng)
INSERT INTO NhanVien (HoTen, ChucVu, SoDienThoai) VALUES
 ('Quản trị hệ thống', 'Quản lý', '0901234567'),
 ('Trần Thị Lễ Tân', 'Lễ tân', '0907654321');

INSERT INTO TaiKhoan (TenDangNhap, MatKhau, VaiTro, MaNhanVien) VALUES
 ('admin', 'PBKDF2-SHA256$210000$sLusnVi7YPii9csHrdrbdQ==$2ZwmbmPvpNx/UmfnAM0oxhczZTFuaAKNQPkidJ+GPOg=', 'Admin', 1),
 ('letan01', 'PBKDF2-SHA256$210000$IAc3mF+pRiJKtLvkuU5DlA==$xcpSwQyWOt1QtNTcyYKL+cUWEoKogGOkNXM5oSeLvj0=', 'LeTan', 2);

-- Phương thức thanh toán
INSERT INTO PhuongThucThanhToan (MaPTTT, TenPhuongThuc, MoTa) VALUES
 ('TM',       'Tiền mặt',              'Thanh toán tiền mặt tại quầy lễ tân'),
 ('CK',       'Chuyển khoản',          'Chuyển khoản ngân hàng nội địa'),
 ('POS',      'Thẻ',                   'Quẹt thẻ ngân hàng qua máy POS'),
 ('VNPAY',    'VNPAY-QR',              'Quét mã QR cổng VNPAY chuẩn EMVCo'),
 ('MOMO',     'Ví MoMo',               'Thanh toán qua ví điện tử MoMo QR'),
 ('APPLEPAY', 'Apple Pay Contactless', 'Thanh toán chạm NFC Apple Pay');

-- Dịch vụ
INSERT INTO DichVu (MaDichVu, TenDichVu, LoaiDichVu, DonGia, DonViTinh) VALUES
 ('DV001', 'Ăn sáng buffet', 'Ăn uống', 120000, 'Suất'),
 ('DV002', 'Giặt ủi', 'Tiện ích', 50000, 'Kg'),
 ('DV003', 'Đưa đón sân bay', 'Di chuyển', 300000, 'Lượt'),
 ('DV004', 'Nước suối khoáng', 'Đồ uống', 15000, 'Chai'),
 ('DV005', 'Bia Tiger lon', 'Đồ uống', 35000, 'Lon'),
 ('DV006', 'Spa massage trị liệu', 'Thư giãn', 350000, 'Suất'),
 ('DV007', 'Thuê xe máy Honda', 'Di chuyển', 150000, 'Ngày'),
 ('DV008', 'Phụ thu check-out muộn', 'Phụ thu', 200000, 'Giờ');

-- Voucher
INSERT INTO Voucher (Code, TenChuongTrinh, LoaiGiam, GiaTri, DonToiThieu, NgayBatDau, NgayHetHan, SoLuong, TrangThai) VALUES
 ('SUMMER2026', 'Mùa hè rực rỡ', 'PhanTram', 10, 1000000, '2026-01-01', '2026-12-31', 100, TRUE),
 ('VIPGUEST', 'Tri ân khách VIP', 'PhanTram', 15, 2000000, '2026-01-01', '2026-12-31', 50, TRUE),
 ('GIAM100K', 'Ưu đãi đặt sớm', 'SoTien', 100000, 500000, '2026-01-01', '2026-12-31', 200, TRUE);

-- Khách hàng
INSERT INTO KhachHang (HoTen, SoDienThoai, GioiTinh, NgaySinh, QuocTich, Email, DiaChi, CCCD, DongYNhanUuDai) VALUES
 ('Nguyễn Văn Hùng', '0912345678', 'Nam', '1988-05-12', 'Việt Nam', 'hung.nguyen@gmail.com', 'Ba Đình, Hà Nội', '001088012345', TRUE),
 ('Đỗ Thu Trang', '0987654321', 'Nữ', '1993-09-20', 'Việt Nam', 'trang.dothu@gmail.com', 'Quận 1, TP. Hồ Chí Minh', '079193005678', TRUE),
 ('Phạm Minh Tuấn', '0903112233', 'Nam', '1985-11-04', 'Việt Nam', 'tuan.pham@outlook.com', 'Hải Châu, Đà Nẵng', '048085009876', FALSE),
 ('Lê Hoàng Yến', '0934556677', 'Nữ', '1996-03-15', 'Việt Nam', 'yen.le@gmail.com', 'Ninh Kiều, Cần Thơ', '092196001234', TRUE),
 ('Trần Bảo Long', '0978998877', 'Nam', '1980-08-28', 'Việt Nam', 'long.tran@corp.vn', 'Ngô Quyền, Hải Phòng', '031080004567', TRUE),
 ('Vũ Thanh Thảo', '0945667788', 'Nữ', '1999-12-01', 'Việt Nam', 'thao.vu@gmail.com', 'Nha Trang, Khánh Hòa', '056199003456', FALSE);

-- Đặt phòng (3 Đang ở + 6 Đã trả + 2 Đã hủy, đầy đủ phụ thu, VAT 10%, nhân viên & giờ thực tế)
INSERT INTO DatPhong (MaDat, MaKH, MaPhong, NgayNhan, NgayTra, SoNguoiLon, SoTreEm, GiaMotDem, PhuThu, ThueVaPhi, TongTien, TienCoc, TrangThai, MaNhanVien, GioNhanThucTe, GioTraThucTe, NgayHuy, LyDoHuy, NgayTao) VALUES
 ('DP-261020-001', 1, 1, '2026-10-20', '2026-10-24', 2, 0, 500000, 0, 200000, 2200000, 660000, 'Đang ở', 2, '2026-10-20 14:05:00', NULL, NULL, NULL, '2026-10-20 09:00:00'),
 ('DP-261021-002', 2, 3, '2026-10-21', '2026-10-25', 2, 1, 800000, 320000, 352000, 3872000, 1162000, 'Đang ở', 2, '2026-10-21 14:15:00', NULL, NULL, NULL, '2026-10-21 14:00:00'),
 ('DP-261022-003', 3, 5, '2026-10-22', '2026-10-26', 2, 2, 1500000, 640000, 664000, 7304000, 2191000, 'Đang ở', 2, '2026-10-22 14:10:00', NULL, NULL, NULL, '2026-10-22 10:30:00'),
 ('DP-261001-004', 1, 3, '2026-10-01', '2026-10-03', 2, 0, 800000, 0, 160000, 1760000, 528000, 'Đã trả', 2, '2026-10-01 14:00:00', '2026-10-03 11:50:00', NULL, NULL, '2026-10-01 08:00:00'),
 ('DP-261005-005', 4, 1, '2026-10-05', '2026-10-07', 1, 0, 500000, 0, 100000, 1100000, 330000, 'Đã trả', 2, '2026-10-05 14:10:00', '2026-10-07 11:25:00', NULL, NULL, '2026-10-05 11:00:00'),
 ('DP-261008-006', 5, 5, '2026-10-08', '2026-10-11', 2, 0, 1500000, 0, 450000, 4950000, 1500000, 'Đã trả', 2, '2026-10-08 14:00:00', '2026-10-11 12:05:00', NULL, NULL, '2026-10-08 15:00:00'),
 ('DP-261012-007', 2, 2, '2026-10-12', '2026-10-14', 2, 0, 500000, 0, 100000, 1100000, 330000, 'Đã trả', 2, '2026-10-12 14:00:00', '2026-10-14 09:55:00', NULL, NULL, '2026-10-12 12:00:00'),
 ('DP-261015-008', 3, 4, '2026-10-15', '2026-10-17', 2, 1, 800000, 160000, 176000, 1936000, 581000, 'Đã trả', 2, '2026-10-15 14:20:00', '2026-10-17 12:15:00', NULL, NULL, '2026-10-15 09:30:00'),
 ('DP-261018-009', 5, 5, '2026-10-18', '2026-10-20', 3, 0, 1500000, 300000, 330000, 3630000, 1089000, 'Đã trả', 2, '2026-10-18 14:05:00', '2026-10-20 11:35:00', NULL, NULL, '2026-10-18 16:00:00'),
 ('DP-261010-010', 6, 2, '2026-10-10', '2026-10-12', 1, 0, 500000, 0, 100000, 1100000, 0, 'Đã hủy', 2, NULL, NULL, '2026-10-09 15:00:00', 'Khách báo dời lịch bay', '2026-10-09 10:00:00'),
 ('DP-261016-011', 4, 3, '2026-10-16', '2026-10-18', 2, 0, 800000, 0, 160000, 1760000, 0, 'Đã hủy', 2, NULL, NULL, '2026-10-15 09:00:00', 'Khách thay đổi kế hoạch cá nhân', '2026-10-14 08:00:00');

-- Sổ phiếu đặt cọc đồng bộ cho các đơn đã thu cọc
INSERT INTO PhieuDatCoc (MaDatPhong, LoaiGiaoDich, SoTien, PhuongThuc, MaNhanVien, NgayGiaoDich, GhiChu) VALUES
 (1, 'Thu', 660000,  'CK', 2, '2026-10-20 09:05:00', 'Thu cọc 30% đơn DP-261020-001'),
 (2, 'Thu', 1162000, 'CK', 2, '2026-10-21 14:02:00', 'Thu cọc 30% đơn DP-261021-002'),
 (3, 'Thu', 2191000, 'CK', 2, '2026-10-22 10:35:00', 'Thu cọc 30% đơn DP-261022-003'),
 (4, 'Thu', 528000,  'TM', 2, '2026-10-01 08:05:00', 'Thu cọc 30% đơn DP-261001-004'),
 (5, 'Thu', 330000,  'CK', 2, '2026-10-05 11:05:00', 'Thu cọc 30% đơn DP-261005-005'),
 (6, 'Thu', 1500000, 'CK', 2, '2026-10-08 15:05:00', 'Thu cọc đơn DP-261008-006'),
 (7, 'Thu', 330000,  'TM', 2, '2026-10-12 12:05:00', 'Thu cọc 30% đơn DP-261012-007'),
 (8, 'Thu', 581000,  'POS', 2, '2026-10-15 09:35:00', 'Thu cọc 30% đơn DP-261015-008'),
 (9, 'Thu', 1089000, 'CK', 2, '2026-10-18 16:05:00', 'Thu cọc 30% đơn DP-261018-009');

-- Hóa đơn (gắn đúng MaVoucher cho hóa đơn giảm giá)
INSERT INTO HoaDon (MaHoaDon, MaDatPhong, NgayLap, NgayThanhToan, TienPhong, TienDichVu, TienGiamGia, TienDatCoc, TongTien, MaPTTT, MaVoucher, TrangThai, LoaiHoaDon) VALUES
 ('HD26100301', 'DP-261001-004', '2026-10-03 12:00:00', '2026-10-03 12:00:00', 1760000, 540000, 0, 528000, 1772000, 'TM', NULL, 'Đã thanh toán', 'ThanhToanPhong'),
 ('HD26100702', 'DP-261005-005', '2026-10-07 11:30:00', '2026-10-07 11:30:00', 1100000, 100000, 0, 330000, 870000, 'CK', NULL, 'Đã thanh toán', 'ThanhToanPhong'),
 ('HD26101103', 'DP-261008-006', '2026-10-11 12:15:00', '2026-10-11 12:15:00', 4950000, 1050000, 100000, 1500000, 4400000, 'CK', 3, 'Đã thanh toán', 'ThanhToanPhong'),
 ('HD26101404', 'DP-261012-007', '2026-10-14 10:00:00', '2026-10-14 10:00:00', 1100000, 240000, 0, 330000, 1010000, 'TM', NULL, 'Đã thanh toán', 'ThanhToanPhong'),
 ('HD26101705', 'DP-261015-008', '2026-10-17 12:30:00', '2026-10-17 12:30:00', 1936000, 470000, 100000, 581000, 1725000, 'POS', 3, 'Đã thanh toán', 'ThanhToanPhong'),
 ('HD26102006', 'DP-261018-009', '2026-10-20 11:45:00', '2026-10-20 11:45:00', 3630000, 650000, 0, 1089000, 3191000, 'CK', NULL, 'Đã thanh toán', 'ThanhToanPhong');

-- Chi tiết hóa đơn
INSERT INTO ChiTietHoaDon (MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien) VALUES
 ('HD26100301', 'DV001', 2, 120000, 240000),
 ('HD26100301', 'DV003', 1, 300000, 300000),
 ('HD26100702', 'DV002', 2, 50000, 100000),
 ('HD26101103', 'DV006', 2, 350000, 700000),
 ('HD26101103', 'DV007', 1, 150000, 150000),
 ('HD26101103', 'DV008', 1, 200000, 200000),
 ('HD26101404', 'DV001', 2, 120000, 240000),
 ('HD26101705', 'DV004', 4, 15000, 60000),
 ('HD26101705', 'DV005', 4, 35000, 140000),
 ('HD26101705', 'DV001', 1, 120000, 120000),
 ('HD26101705', 'DV007', 1, 150000, 150000),
 ('HD26102006', 'DV003', 1, 300000, 300000),
 ('HD26102006', 'DV006', 1, 350000, 350000);

-- Thiết lập lại sequence cho các bảng có SERIAL để không bị xung đột ID khi INSERT sau này
SELECT setval('LoaiPhong_MaLoai_seq', (SELECT MAX(MaLoai) FROM LoaiPhong));
SELECT setval('Phong_MaPhong_seq', (SELECT MAX(MaPhong) FROM Phong));
SELECT setval('NhanVien_MaNhanVien_seq', (SELECT MAX(MaNhanVien) FROM NhanVien));
SELECT setval('TaiKhoan_MaTaiKhoan_seq', (SELECT MAX(MaTaiKhoan) FROM TaiKhoan));
SELECT setval('KhachHang_MaKH_seq', (SELECT MAX(MaKH) FROM KhachHang));
SELECT setval('DatPhong_MaDatPhong_seq', (SELECT MAX(MaDatPhong) FROM DatPhong));
SELECT setval('PhuongThucThanhToan_MaPhuongThuc_seq', (SELECT MAX(MaPhuongThuc) FROM PhuongThucThanhToan));
SELECT setval('Voucher_MaVoucher_seq', (SELECT MAX(MaVoucher) FROM Voucher));
SELECT setval('ChiTietHoaDon_MaCTHD_seq', (SELECT MAX(MaCTHD) FROM ChiTietHoaDon));
SELECT setval('PhieuDatCoc_MaPhieu_seq', (SELECT MAX(MaPhieu) FROM PhieuDatCoc));
