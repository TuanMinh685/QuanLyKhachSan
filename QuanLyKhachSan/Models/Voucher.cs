using System;

namespace Quản_Lý_Khách_Sạn.Models
{
    public class Voucher
    {
        private int? _maVoucher = null;
        private string _code = string.Empty;

        public int? MaVoucher
        {
            get => _maVoucher;
            set => _maVoucher = (value.HasValue && value.Value > 0) ? value.Value : null;
        }

        public int Id
        {
            get => _maVoucher ?? 0;
            set => _maVoucher = value > 0 ? value : null;
        }

        public string Code
        {
            get => _code;
            set => _code = (value ?? string.Empty).Trim().ToUpperInvariant();
        }

        public string TenChuongTrinh { get; set; } = string.Empty;
        public decimal GiaTri { get; set; }
        public decimal GiaTriGiam
        {
            get => GiaTri;
            set => GiaTri = value;
        }

        public string LoaiGiam { get; set; } = "PhanTram";
        public string LoaiGiamGia
        {
            get => LoaiGiam;
            set => LoaiGiam = value;
        }

        public decimal DonToiThieu { get; set; }
        public decimal DonGiaToiThieu
        {
            get => DonToiThieu;
            set => DonToiThieu = value;
        }

        public decimal GiamToiDa { get; set; } = 0;
        public DateTime NgayBatDau { get; set; } = DateTime.Now.AddDays(-1);
        public DateTime NgayHetHan { get; set; } = DateTime.Now.AddMonths(1);
        public DateTime NgayKetThuc
        {
            get => NgayHetHan;
            set => NgayHetHan = value;
        }

        public int SoLuong { get; set; } = 100;
        public bool TrangThai { get; set; } = true;
        public bool ConHieuLuc
        {
            get => TrangThai;
            set => TrangThai = value;
        }

        public string TrangThaiHienThi => (TrangThai && SoLuong > 0 && NgayBatDau.Date <= DateTime.Today && NgayHetHan.Date >= DateTime.Today) ? "Đang áp dụng" : "Tạm ngưng";
        public string LoaiGiamHienThi => (LoaiGiam == "PhanTram") ? "Giảm theo %" : "Tiền mặt (VNĐ)";
        public string MucGiamHienThi => (LoaiGiam == "PhanTram") ? $"{GiaTri:N0} %" : $"{GiaTri:N0} đ";
    }
}
