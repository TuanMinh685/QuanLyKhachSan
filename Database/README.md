# Kịch bản Cơ sở dữ liệu PostgreSQL / Supabase

Thư mục này lưu trữ bộ kịch bản SQL chuẩn dùng cho hệ cơ sở dữ liệu PostgreSQL trên nền tảng Supabase của phần mềm Quản lý Khách sạn An Nhiên.

## Thứ tự khởi tạo trên cơ sở dữ liệu mới

Chạy lần lượt trong Supabase SQL Editor (schema `public`) theo thứ tự:

1. `supabase_schema_and_data.sql`: Khởi tạo toàn bộ bảng dữ liệu, khóa ngoại, ràng buộc toàn vẹn, chỉ mục và dữ liệu mẫu ban đầu.
2. `tuanminh_functions_and_procedures.sql`: Khởi tạo các hàm tính toán (`fn_TimPhongTrong`, `fn_TinhToanChiPhiDatPhong`) và thủ tục giao dịch (`sp_ThucHienCheckIn`, `sp_ThucHienCheckOut`).
3. `chuyen_de_1_khai_thac_csdl.sql`: Khởi tạo 5 View khai thác báo cáo doanh thu, công suất phòng, dịch vụ, phân hạng khách hàng VIP và tổng quan ca trực.
4. `supabase_fix_security.sql`: Thiết lập Row Level Security (`RLS`), phân quyền vai trò truy cập và cố định `search_path` an toàn cho các hàm/thủ tục.

Ghi chú: Trên cơ sở dữ liệu nhóm đang vận hành chung, không chạy lại các lệnh `DROP TABLE` để bảo toàn dữ liệu phát sinh thực tế. Khi cần bổ sung riêng bảng sổ cọc lên môi trường cũ, sử dụng kịch bản `../QuanLyKhachSan/Database/Migrations/002_Supabase_PhieuDatCoc.sql`.
