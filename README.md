# Phần mềm Quản lý Khách sạn An Nhiên (Chuyên đề 2)

- **Học phần:** Chuyên đề 2 – Xây dựng và Phát triển Phần mềm
- **Trường:** Đại học Văn Hiến – Khoa Công nghệ Thông tin
- **Giảng viên hướng dẫn:** ThS. Lương Thái Hiền
- **Công nghệ sử dụng:** C# Windows Forms (`.NET 10`), kiến trúc 3 tầng (`GUI - BLL - DAL`), PostgreSQL trên nền tảng Supabase Cloud (`Npgsql 10.0.3`).

---

## 1. Kiến trúc và chức năng chính

Ứng dụng được tổ chức theo mô hình 3 tầng tách biệt giao diện hiển thị, quy tắc nghiệp vụ và truy xuất cơ sở dữ liệu:

1. **Phân hệ Lễ tân & Lưu trú:**
   - Bàn làm việc lễ tân trung tâm (`ucBanLamViecLeTan`): theo dõi hoạt động nhận/trả phòng trong ngày, cảnh báo buồng phòng và ghi chú bàn giao ca.
   - Đặt phòng & Lưu trú (`ucDatPhong`, `frmChonDatPhong`, `frmHoanCoc`): tìm phòng trống theo khoảng ngày và sức chứa, tính thuế phí 10% và tiền đặt cọc tối thiểu 30%, khóa giao dịch chống trùng lịch bằng `pg_advisory_xact_lock`, làm thủ tục nhận phòng (`sp_ThucHienCheckIn`), trả phòng, hủy phòng và lập phiếu hoàn cọc.
   - Quản lý khách hàng (`frmKhachHang`, `frmChonKhach`, `frmThemKhachNhanhModal`): hồ sơ khách lưu trú, kiểm tra trùng giấy tờ tùy thân, xem lịch sử lưu trú và sổ giao dịch đặt cọc.

2. **Phân hệ Quản trị Danh mục, Nhân sự & Bảo mật:**
   - Đăng nhập băm mật khẩu `PBKDF2-SHA256` kèm muối ngẫu nhiên (`BaoMatHelper`, `frmDangNhap`), đổi mật khẩu (`frmDoiMatKhauModal`) và khóa màn hình tạm thời khi rời quầy (`frmKhoaManHinhModal`).
   - Tách biệt quản lý hồ sơ nhân sự theo 8 bộ phận khách sạn (`frmNhanVien`, `frmNhanVienModal`) với quản lý tài khoản & phân quyền đăng nhập phần mềm (`frmTaiKhoan`, `frmTaiKhoanModal`).
   - Quản lý buồng phòng & hình ảnh tiện nghi (`frmDanhSachPhong`, `frmPhongModal`, `frmChiTietPhongModal`), loại phòng & đơn giá (`frmLoaiPhong`, `frmLoaiPhongModal`), dịch vụ phòng (`frmDichVu`, `frmDichVuModal`) và chương trình khuyến mãi (`frmVoucher`, `frmVoucherModal`).

3. **Phân hệ Thu ngân, Thanh toán QR & Báo cáo Quản trị:**
   - Quyết toán hóa đơn trả phòng (`frmHoaDon`, `frmThanhToanModal`, `frmChiTietHoaDonModal`), tự động cộng dịch vụ phát sinh, áp mã giảm giá và khấu trừ tiền cọc đã thu.
   - Tích hợp thanh toán đa kênh: VNPAY-QR chuẩn EMVCo (`frmVNPAYQR`), Ví MoMo (`frmMoMoQR`), POS không tiếp xúc (`frmApplePayModal`) và tiền mặt.
   - Báo cáo thống kê doanh thu, công suất khai thác phòng và xếp hạng khách hàng thân thiết (`frmBaoCao`), hỗ trợ xuất trực tiếp tệp Microsoft Excel chuẩn OpenXML (`.xlsx`) gồm 3 trang tính định dạng đầy đủ (`ExcelExportHelper`).
   - Toàn bộ biểu tượng giao diện sử dụng tập tin vector `.svg` nhúng trong tài nguyên ứng dụng (`Resources/Icons/*.svg` và `SvgIconHelper.cs`), hiển thị sắc nét trên màn hình độ phân giải cao.

---

## 2. Cấu trúc thư mục dự án

```text
Quản Lý Khách Sạn/
├── QuanLyKhachSan.sln                  # Solution Visual Studio chính
├── Database/                           # Bộ kịch bản PostgreSQL / Supabase đồng bộ từ Chuyên đề 1
│   ├── supabase_schema_and_data.sql
│   ├── tuanminh_functions_and_procedures.sql
│   ├── chuyen_de_1_khai_thac_csdl.sql
│   └── supabase_fix_security.sql
└── QuanLyKhachSan/                     # Mã nguồn ứng dụng WinForms (.NET 10)
    ├── Program.cs                      # Điểm khởi chạy ứng dụng
    ├── Session.cs                      # Quản lý phiên đăng nhập ca trực
    ├── UITheme.cs                      # Bảng màu và định dạng giao diện dùng chung
    ├── SvgIconHelper.cs                # Bộ đọc và vẽ biểu tượng vector SVG
    ├── Resources/Icons/                # 61 tập tin biểu tượng .svg nhúng
    ├── Models/                         # Các lớp thực thể dữ liệu
    ├── DAL/                            # Tầng truy xuất dữ liệu PostgreSQL (Npgsql)
    ├── BLL/                            # Tầng kiểm tra quy tắc nghiệp vụ và xuất Excel (.xlsx)
    ├── Forms/                          # Các màn hình và hộp thoại giao diện người dùng
    └── Verification/                   # Dự án kiểm thử tự động giao dịch và ràng buộc
```

---

## 3. Hướng dẫn biên dịch và chạy ứng dụng

### Yêu cầu môi trường
- Hệ điều hành Windows 10/11.
- Visual Studio 2022 / 2026 hoặc `.NET 10 SDK` trở lên.
- Kết nối Internet để truy cập cơ sở dữ liệu PostgreSQL trên Supabase (cấu hình sẵn trong `QuanLyKhachSan/App.config`, tự động đồng bộ múi giờ phiên làm việc về `Asia/Ho_Chi_Minh`).

### Các bước thực hiện
1. Mở tệp `QuanLyKhachSan.sln` bằng Visual Studio hoặc dùng dòng lệnh tại thư mục `Quản Lý Khách Sạn`:
   ```powershell
   dotnet restore QuanLyKhachSan.sln
   dotnet build QuanLyKhachSan.sln
   ```
2. Chạy ứng dụng trực tiếp bằng phím `F5` trong Visual Studio hoặc mở bản đóng gói sẵn tại `publish/QuanLyKhachSan.exe`.
3. Chạy bộ kiểm thử tự động (chế độ chỉ đọc kiểm tra kết nối `--probe` hoặc kiểm thử giao dịch đầy đủ trên schema cô lập `--integration`):
   ```powershell
   dotnet run --project QuanLyKhachSan/Verification/BookingVerification.csproj -- --probe
   ```
