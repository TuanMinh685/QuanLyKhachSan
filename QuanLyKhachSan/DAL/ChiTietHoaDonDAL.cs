using System;
using System.Collections.Generic;
using System.Data;

namespace Quản_Lý_Khách_Sạn.DAL
{
    public class ChiTietHoaDonDAL
    {
        public DataTable LayChiTietTheoHoaDon(string maHoaDon)
        {
            string sql = @"
                SELECT 
                    ct.MaCTHD,
                    ct.MaDichVu AS ""Mã DV"",
                    dv.TenDichVu AS ""Tên Dịch Vụ"",
                    ct.SoLuong AS ""SL"",
                    ct.DonGia AS ""Đơn Giá"",
                    ct.ThanhTien AS ""Thành Tiền""
                FROM ChiTietHoaDon ct
                INNER JOIN DichVu dv ON ct.MaDichVu = dv.MaDichVu
                WHERE ct.MaHoaDon = @MaHD
                ORDER BY ct.MaCTHD";

            SqlParameter[] pars = { new SqlParameter("@MaHD", maHoaDon) };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        public DataTable LayDanhSachPhongDangO()
        {
            // Lấy danh sách các phòng đang có khách lưu trú (trạng thái 'Đang ở' hoặc 'Đã đặt' đang nhận phòng)
            string sql = @"
                SELECT 
                    dp.MaDatPhong,
                    dp.MaDat,
                    p.MaPhong,
                    p.SoPhong,
                    lp.TenLoai,
                    kh.MaKH,
                    kh.HoTen,
                    kh.SoDienThoai,
                    COALESCE(dp.TongTien, 0) AS TongTienPhong,
                    COALESCE(dp.TienCoc, 0) AS TienCoc
                FROM DatPhong dp
                JOIN Phong p ON dp.MaPhong = p.MaPhong
                JOIN LoaiPhong lp ON p.MaLoai = lp.MaLoai
                JOIN KhachHang kh ON dp.MaKH = kh.MaKH
                WHERE dp.TrangThai = 'Đang ở'
                ORDER BY p.SoPhong";

            return DatabaseHelper.ExecuteQuery(sql);
        }

        public DataTable LayChiTietTheoDatPhong(string maDatPhong)
        {
            string sql = @"
                SELECT 
                    ct.MaCTHD,
                    ct.MaHoaDon,
                    ct.MaDichVu,
                    dv.TenDichVu,
                    COALESCE(dv.DonViTinh, '') AS DonViTinh,
                    ct.SoLuong,
                    ct.DonGia,
                    ct.ThanhTien
                FROM ChiTietHoaDon ct
                JOIN DichVu dv ON ct.MaDichVu = dv.MaDichVu
                JOIN HoaDon hd ON ct.MaHoaDon = hd.MaHoaDon
                WHERE (hd.MaDatPhong = @MaDP OR hd.MaDatPhong = @MaDPRaw
                    OR EXISTS (SELECT 1 FROM DatPhong dp
                        WHERE (dp.MaDat = @MaDP OR CAST(dp.MaDatPhong AS TEXT) = @MaDP)
                          AND hd.MaDatPhong IN (dp.MaDat, CAST(dp.MaDatPhong AS TEXT))))
                  AND hd.TrangThai = 'Chưa thanh toán'
                  AND COALESCE(hd.LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'
                ORDER BY ct.MaCTHD DESC";

            string raw = maDatPhong.Replace("DP-", "");
            SqlParameter[] pars = {
                new SqlParameter("@MaDP", maDatPhong),
                new SqlParameter("@MaDPRaw", raw)
            };
            return DatabaseHelper.ExecuteQuery(sql, pars);
        }

        public bool GhiNhanDichVuChoPhong(string maDatPhong, int maPhong, string maDichVu, decimal soLuong, decimal donGia, decimal tienPhongMacDinh = 0, decimal tienCoc = 0)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                conn.Open();
                using var trans = conn.BeginTransaction();
                try
                {
                    string raw = (maDatPhong ?? "").Replace("DP-", "").Trim();
                    string maDatChuan = maDatPhong;
                    using (var cmdResolve = new SqlCommand(
                        "SELECT MaDat FROM DatPhong WHERE MaDat = @MaDP OR CAST(MaDatPhong AS TEXT) = @MaDP OR CAST(MaDatPhong AS TEXT) = @MaDPRaw LIMIT 1",
                        conn, trans))
                    {
                        cmdResolve.Parameters.AddWithValue("@MaDP", maDatPhong ?? "");
                        cmdResolve.Parameters.AddWithValue("@MaDPRaw", raw);
                        object found = cmdResolve.ExecuteScalar();
                        if (found != null && found != DBNull.Value && !string.IsNullOrWhiteSpace(found.ToString()))
                            maDatChuan = found.ToString();
                    }

                    // 1. Kiểm tra xem đã có hóa đơn mở (Chưa thanh toán) cho mã đặt phòng này chưa
                    string maHD = "";
                    using (var cmdCheck = new SqlCommand(
                        @"SELECT MaHoaDon FROM HoaDon
                          WHERE (MaDatPhong = @MaChuan OR MaDatPhong = @MaDP OR MaDatPhong = @MaDPRaw)
                            AND TrangThai = 'Chưa thanh toán'
                            AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'
                          LIMIT 1", conn, trans))
                    {
                        cmdCheck.Parameters.AddWithValue("@MaChuan", maDatChuan ?? "");
                        cmdCheck.Parameters.AddWithValue("@MaDP", maDatPhong ?? "");
                        cmdCheck.Parameters.AddWithValue("@MaDPRaw", raw);
                        object hdObj = cmdCheck.ExecuteScalar();
                        if (hdObj != null && hdObj != DBNull.Value)
                            maHD = hdObj.ToString();
                    }

                    if (string.IsNullOrEmpty(maHD))
                    {
                        maHD = "HD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
                        const string sqlTaoHD = @"
                            INSERT INTO HoaDon (MaHoaDon, MaDatPhong, NgayLap, TienPhong, TienDichVu, TienGiamGia, TienDatCoc, TongTien, MaPTTT, TrangThai, LoaiHoaDon)
                            VALUES (@MaHD, @MaDP, CURRENT_TIMESTAMP, @TienPhong, 0, 0, @TienCoc, @TongTien, 'TM', 'Chưa thanh toán', 'ThanhToanPhong')";

                        decimal tongTien = Math.Max(0, tienPhongMacDinh - tienCoc);
                        using var cmdTao = new SqlCommand(sqlTaoHD, conn, trans);
                        cmdTao.Parameters.AddWithValue("@MaHD", maHD);
                        cmdTao.Parameters.AddWithValue("@MaDP", (object)maDatChuan ?? DBNull.Value);
                        cmdTao.Parameters.AddWithValue("@TienPhong", tienPhongMacDinh);
                        cmdTao.Parameters.AddWithValue("@TienCoc", tienCoc);
                        cmdTao.Parameters.AddWithValue("@TongTien", tongTien);
                        cmdTao.ExecuteNonQuery();
                    }

                    // 2. Thêm dòng chi tiết dịch vụ
                    decimal thanhTien = soLuong * donGia;
                    const string sqlThemCT = @"
                        INSERT INTO ChiTietHoaDon (MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien)
                        VALUES (@MaHD, @MaDV, @SL, @DonGia, @ThanhTien)";
                    using (var cmdCT = new SqlCommand(sqlThemCT, conn, trans))
                    {
                        cmdCT.Parameters.AddWithValue("@MaHD", maHD);
                        cmdCT.Parameters.AddWithValue("@MaDV", maDichVu);
                        cmdCT.Parameters.AddWithValue("@SL", soLuong);
                        cmdCT.Parameters.AddWithValue("@DonGia", donGia);
                        cmdCT.Parameters.AddWithValue("@ThanhTien", thanhTien);
                        cmdCT.ExecuteNonQuery();
                    }

                    trans.Commit();
                    return true;
                }
                catch
                {
                    try { trans.Rollback(); } catch { }
                    throw;
                }
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Lỗi ghi nhận dịch vụ: " + ex.Message, "Lỗi", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }

        public bool XoaChiTiet(int maCTHD)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                conn.Open();
                using var trans = conn.BeginTransaction();
                string maHD = null;
                using (var cmdDel = new SqlCommand("DELETE FROM ChiTietHoaDon WHERE MaCTHD = @id RETURNING MaHoaDon", conn, trans))
                {
                    cmdDel.Parameters.AddWithValue("@id", maCTHD);
                    object val = cmdDel.ExecuteScalar();
                    if (val != null && val != DBNull.Value) maHD = val.ToString();
                }

                if (string.IsNullOrEmpty(maHD))
                {
                    trans.Rollback();
                    return false;
                }

                // Nếu hóa đơn tạm không còn dòng dịch vụ nào thì đánh dấu hủy thay vì xóa trực tiếp
                using (var cmdClean = new SqlCommand(@"
                    UPDATE HoaDon hd
                    SET TrangThai = 'Đã hủy',
                        TienDichVu = 0,
                        TongTien = 0
                    WHERE hd.MaHoaDon = @MaHD
                      AND hd.TrangThai = 'Chưa thanh toán'
                      AND NOT EXISTS (SELECT 1 FROM ChiTietHoaDon ct WHERE ct.MaHoaDon = hd.MaHoaDon)", conn, trans))
                {
                    cmdClean.Parameters.AddWithValue("@MaHD", maHD);
                    cmdClean.ExecuteNonQuery();
                }

                trans.Commit();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool ThanhToanDichVuRieng(string maHD, string maDatPhong, decimal tongTien, string maPTTT)
        {
            try
            {
                string raw = (maDatPhong ?? "").Replace("DP-", "").Trim();
                string sql = @"
                    UPDATE HoaDon hd
                    SET MaHoaDon = CASE WHEN @MaHDMoi <> '' AND NOT EXISTS (SELECT 1 FROM HoaDon x WHERE x.MaHoaDon = @MaHDMoi) THEN @MaHDMoi ELSE hd.MaHoaDon END,
                        TrangThai = 'Đã thanh toán',
                        LoaiHoaDon = 'DichVuRieng',
                        NgayThanhToan = CURRENT_TIMESTAMP,
                        TienDichVu = COALESCE((SELECT SUM(ct.ThanhTien) FROM ChiTietHoaDon ct WHERE ct.MaHoaDon = hd.MaHoaDon), @TongTien),
                        TongTien = COALESCE((SELECT SUM(ct.ThanhTien) FROM ChiTietHoaDon ct WHERE ct.MaHoaDon = hd.MaHoaDon), @TongTien),
                        TienPhong = 0,
                        TienDatCoc = 0,
                        TienGiamGia = 0,
                        MaPTTT = @PTTT
                    WHERE (hd.MaDatPhong = @MaDP OR hd.MaDatPhong = @MaDPRaw
                           OR EXISTS (SELECT 1 FROM DatPhong dp
                                      WHERE (dp.MaDat = @MaDP OR CAST(dp.MaDatPhong AS TEXT) = @MaDP OR CAST(dp.MaDatPhong AS TEXT) = @MaDPRaw)
                                        AND hd.MaDatPhong IN (dp.MaDat, CAST(dp.MaDatPhong AS TEXT))))
                      AND hd.TrangThai = 'Chưa thanh toán'
                      AND COALESCE(hd.LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'";

                int affected = DatabaseHelper.ExecuteNonQuery(sql, new[] {
                    new SqlParameter("@MaHDMoi", (maHD ?? "").Trim()),
                    new SqlParameter("@TongTien", tongTien),
                    new SqlParameter("@PTTT", string.IsNullOrWhiteSpace(maPTTT) ? "TM" : maPTTT),
                    new SqlParameter("@MaDP", maDatPhong ?? ""),
                    new SqlParameter("@MaDPRaw", raw)
                });
                return affected > 0;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Lỗi thu tiền dịch vụ: " + ex.Message);
                return false;
            }
        }
    }
}
