using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Quản_Lý_Khách_Sạn.Models;

namespace Quản_Lý_Khách_Sạn.DAL
{
    public class HoaDonDAL
    {
        public List<HoaDon> GetAll()
        {
            var list = new List<HoaDon>();
            string sql = "SELECT * FROM HoaDon WHERE TrangThai = 'Đã thanh toán' ORDER BY COALESCE(NgayThanhToan, NgayLap) DESC, MaHoaDon DESC";
            try
            {
                using (NpgsqlConnection conn = DatabaseHelper.GetConnection())
                using (NpgsqlCommand cmd = new NpgsqlCommand(sql, conn))
                {
                    conn.Open();
                    using (NpgsqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var hd = new HoaDon();
                            for (int i = 0; i < reader.FieldCount; i++)
                            {
                                string col = reader.GetName(i).ToLower();
                                object val = reader.GetValue(i);
                                if (val == DBNull.Value) continue;

                                if (col == "mahoadon") hd.MaHoaDon = val.ToString() ?? "";
                                else if (col == "madatphong") hd.MaDatPhong = val.ToString() ?? "";
                                else if (col == "ngaylap") hd.NgayLap = val is DateOnly dl ? dl.ToDateTime(TimeOnly.MinValue) : ToDateTime(val);
                                else if (col == "ngaythanhtoan") hd.NgayThanhToan = val is DateOnly dt ? dt.ToDateTime(TimeOnly.MinValue) : ToDateTime(val);
                                else if (col == "tienphong") hd.TienPhong = Convert.ToDecimal(val);
                                else if (col == "tiendichvu") hd.TienDichVu = Convert.ToDecimal(val);
                                else if (col == "tiengiamgia") hd.TienGiamGia = Convert.ToDecimal(val);
                                else if (col == "tiendatcoc") hd.TienDatCoc = Convert.ToDecimal(val);
                                else if (col == "tongtien") hd.TongTien = Convert.ToDecimal(val);
                                else if (col == "mapttt") hd.MaPTTT = val.ToString() ?? "TM";
                                else if (col == "mavoucher") hd.MaVoucher = Convert.ToInt32(val);
                                else if (col == "trangthai") hd.TrangThai = val.ToString() ?? "Đã thanh toán";
                                else if (col == "loaihoadon") hd.LoaiHoaDon = val.ToString() ?? "ThanhToanPhong";
                            }
                            list.Add(hd);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Lỗi lấy danh sách Hóa Đơn: " + ex.Message);
            }
            return list;
        }

        // Lưu hóa đơn và hoàn tất check-out qua stored procedure (có fallback nếu DB chưa có SP)
        public bool LuuHoaDonVaCheckOut(HoaDon hd, string maDatPhong, IReadOnlyList<ChiTietHoaDon> chiTiet, int? maNhanVien)
        {
            using (NpgsqlConnection conn = DatabaseHelper.GetConnection())
            {
                conn.Open();

                // 1. Kiểm tra và lấy thông tin đơn đặt phòng cần thanh toán
                int id;
                string maDat;
                using (var don = new NpgsqlCommand(@"
SELECT MaDatPhong, MaDat, TienCoc, TongTien, TrangThai FROM DatPhong
WHERE MaDat = @Ma OR CAST(MaDatPhong AS text) = @Ma", conn))
                {
                    don.Parameters.AddWithValue("@Ma", maDatPhong);
                    using var reader = don.ExecuteReader();
                    if (!reader.Read()) throw new BLL.NghiepVuException("Không tìm thấy đơn đặt phòng cần thanh toán.");
                    id = Convert.ToInt32(reader["MaDatPhong"]);
                    maDat = Convert.ToString(reader["MaDat"]);
                    string trangThai = Convert.ToString(reader["TrangThai"]);
                    if (trangThai != "Đang ở" && trangThai != "Đã trả")
                        throw new BLL.NghiepVuException("Chỉ thanh toán đơn đã nhận phòng hoặc đã trả phòng.");
                    if (hd.TienDatCoc != Convert.ToDecimal(reader["TienCoc"]) || hd.TienPhong != Convert.ToDecimal(reader["TongTien"]))
                        throw new BLL.NghiepVuException("Tiền phòng/cọc không khớp đơn đã lưu. Hãy chọn lại đơn để tải số tiền mới nhất.");
                }

                // 2. Chặn thanh toán trùng lặp
                using (var duplicate = new NpgsqlCommand(@"SELECT COUNT(*) FROM HoaDon
WHERE MaDatPhong IN (@Id, @Ma) AND TrangThai = 'Đã thanh toán' AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong'", conn))
                {
                    duplicate.Parameters.AddWithValue("@Id", id.ToString());
                    duplicate.Parameters.AddWithValue("@Ma", maDat);
                    if (Convert.ToInt32(duplicate.ExecuteScalar()) > 0)
                        throw new BLL.NghiepVuException("Đơn này đã được thanh toán. Vui lòng làm mới danh sách.");
                }
                if (!string.IsNullOrWhiteSpace(hd.MaHoaDon))
                {
                    using var chkMaHD = new NpgsqlCommand(@"
SELECT COUNT(*) FROM HoaDon
WHERE MaHoaDon = @MaHD
  AND (COALESCE(MaDatPhong, '') NOT IN (@Id, @Ma) OR TrangThai = 'Đã thanh toán')", conn);
                    chkMaHD.Parameters.AddWithValue("@MaHD", hd.MaHoaDon.Trim());
                    chkMaHD.Parameters.AddWithValue("@Id", id.ToString());
                    chkMaHD.Parameters.AddWithValue("@Ma", maDat);
                    if (Convert.ToInt32(chkMaHD.ExecuteScalar()) > 0)
                        hd.MaHoaDon = "HD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
                }
                hd.MaDatPhong = maDat;

                // Chuẩn bị mảng JSON dịch vụ phát sinh tại quầy để truyền vào Stored Procedure
                string dichVuJson = null;
                if (chiTiet != null)
                {
                    var items = chiTiet.Select(c => new
                    {
                        MaDichVu = c.MaDichVu,
                        SoLuong = c.SoLuong,
                        DonGia = c.DonGia,
                        ThanhTien = c.ThanhTien > 0 ? c.ThanhTien : (c.SoLuong * c.DonGia)
                    });
                    dichVuJson = System.Text.Json.JsonSerializer.Serialize(items);
                }

                // Gọi Stored Procedure sp_ThucHienCheckOut
                try
                {
                    using var cmd = new NpgsqlCommand("CALL sp_ThucHienCheckOut(@MaDP, @PTTT, @MaVC, @MaHD, @MaNV, @DV::jsonb, @GiamGia, @TongThu, @HoanCoc)", conn);
                    cmd.Parameters.AddWithValue("@MaDP", id);
                    cmd.Parameters.AddWithValue("@PTTT", hd.MaPTTT ?? "TM");
                    cmd.Parameters.AddWithValue("@MaVC", hd.MaVoucher.HasValue ? (object)hd.MaVoucher.Value : DBNull.Value);

                    var pMaHD = new NpgsqlParameter("@MaHD", NpgsqlTypes.NpgsqlDbType.Varchar, 20)
                    {
                        Direction = ParameterDirection.InputOutput,
                        Value = string.IsNullOrWhiteSpace(hd.MaHoaDon) ? DBNull.Value : (object)hd.MaHoaDon
                    };
                    cmd.Parameters.Add(pMaHD);

                    cmd.Parameters.AddWithValue("@MaNV", maNhanVien.HasValue ? (object)maNhanVien.Value : DBNull.Value);

                    var pDV = new NpgsqlParameter("@DV", NpgsqlTypes.NpgsqlDbType.Jsonb)
                    {
                        Value = dichVuJson == null ? DBNull.Value : (object)dichVuJson
                    };
                    cmd.Parameters.Add(pDV);

                    cmd.Parameters.AddWithValue("@GiamGia", hd.MaVoucher.HasValue ? DBNull.Value : (hd.TienGiamGia > 0 ? (object)hd.TienGiamGia : DBNull.Value));

                    var pTongThu = new NpgsqlParameter("@TongThu", NpgsqlTypes.NpgsqlDbType.Numeric)
                    {
                        Direction = ParameterDirection.InputOutput,
                        Value = 0m
                    };
                    cmd.Parameters.Add(pTongThu);

                    var pHoanCoc = new NpgsqlParameter("@HoanCoc", NpgsqlTypes.NpgsqlDbType.Numeric)
                    {
                        Direction = ParameterDirection.InputOutput,
                        Value = 0m
                    };
                    cmd.Parameters.Add(pHoanCoc);

                    using var reader = cmd.ExecuteReader();
                    if (reader.Read())
                    {
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            string colName = reader.GetName(i).ToLowerInvariant();
                            if (colName.Contains("mahoadon") && !reader.IsDBNull(i))
                                hd.MaHoaDon = Convert.ToString(reader.GetValue(i));
                            else if (colName.Contains("tongthucthu") && !reader.IsDBNull(i))
                                hd.TongTien = Convert.ToDecimal(reader.GetValue(i));
                        }
                    }

                    if (pMaHD.Value != DBNull.Value && pMaHD.Value != null && !string.IsNullOrWhiteSpace(pMaHD.Value.ToString()))
                        hd.MaHoaDon = pMaHD.Value.ToString();
                    if (pTongThu.Value != DBNull.Value && pTongThu.Value != null)
                        hd.TongTien = Convert.ToDecimal(pTongThu.Value);

                    hd.TrangThai = "Đã thanh toán";
                    return true;
                }
                catch (PostgresException ex) when (ex.SqlState == "P0001")
                {
                    throw new BLL.NghiepVuException(ex.MessageText);
                }
                catch (PostgresException ex) when (ex.SqlState == "42883")
                {
                    // Xử lý trực tiếp bằng transaction C# nếu database chưa tạo Stored Procedure
                    using NpgsqlTransaction trans = conn.BeginTransaction();
                    try
                    {
                        LeTanDatPhongDAL.KhoaDatPhong(conn, trans);
                        using (var clean = new NpgsqlCommand(@"
DELETE FROM ChiTietHoaDon WHERE MaHoaDon IN
    (SELECT MaHoaDon FROM HoaDon WHERE MaDatPhong IN (@Id, @Ma) AND TrangThai = 'Chưa thanh toán' AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong');
DELETE FROM HoaDon WHERE MaDatPhong IN (@Id, @Ma) AND TrangThai = 'Chưa thanh toán' AND COALESCE(LoaiHoaDon, 'ThanhToanPhong') = 'ThanhToanPhong';", conn, trans))
                        {
                            clean.Parameters.AddWithValue("@Id", id.ToString());
                            clean.Parameters.AddWithValue("@Ma", maDat);
                            clean.ExecuteNonQuery();
                        }

                        string sqlHoaDon = @"INSERT INTO HoaDon (MaHoaDon, MaDatPhong, NgayLap, NgayThanhToan, TienPhong, TienDichVu, TienGiamGia, TienDatCoc, TongTien, MaPTTT, MaVoucher, TrangThai, LoaiHoaDon)
                                             VALUES (@MaHD, @MaDP, @NgayLap, @NgayTT, @TienPhong, @TienDV, @GiamGia, @DatCoc, @TongTien, @PTTT, @MaVoucher, @TrangThai, 'ThanhToanPhong')";
                        using (NpgsqlCommand cmdFallback = new NpgsqlCommand(sqlHoaDon, conn, trans))
                        {
                            cmdFallback.Parameters.AddWithValue("@MaHD", hd.MaHoaDon);
                            cmdFallback.Parameters.AddWithValue("@MaDP", hd.MaDatPhong ?? (object)DBNull.Value);
                            cmdFallback.Parameters.AddWithValue("@NgayLap", hd.NgayLap);
                            cmdFallback.Parameters.AddWithValue("@NgayTT", hd.NgayThanhToan);
                            cmdFallback.Parameters.AddWithValue("@TienPhong", hd.TienPhong);
                            cmdFallback.Parameters.AddWithValue("@TienDV", hd.TienDichVu);
                            cmdFallback.Parameters.AddWithValue("@GiamGia", hd.TienGiamGia);
                            cmdFallback.Parameters.AddWithValue("@DatCoc", hd.TienDatCoc);
                            cmdFallback.Parameters.AddWithValue("@TongTien", hd.TongTien);
                            cmdFallback.Parameters.AddWithValue("@PTTT", hd.MaPTTT ?? "TM");
                            cmdFallback.Parameters.AddWithValue("@MaVoucher", hd.MaVoucher.HasValue ? (object)hd.MaVoucher.Value : DBNull.Value);
                            cmdFallback.Parameters.AddWithValue("@TrangThai", hd.TrangThai ?? "Đã thanh toán");
                            cmdFallback.ExecuteNonQuery();
                        }

                        if (hd.MaVoucher.HasValue)
                        {
                            using var cmdVc = new NpgsqlCommand(@"
                                UPDATE Voucher
                                SET SoLuong = SoLuong - 1,
                                    TrangThai = CASE WHEN (SoLuong - 1) <= 0 THEN FALSE ELSE TrangThai END
                                WHERE MaVoucher = @MaVC
                                  AND SoLuong > 0
                                  AND NOT EXISTS (
                                      SELECT 1
                                      FROM pg_trigger t
                                      JOIN pg_class c ON c.oid = t.tgrelid
                                      WHERE c.relname = 'hoadon'
                                        AND t.tgname = 'trg_xulyvoucherhoadon'
                                        AND t.tgenabled <> 'D'
                                  )", conn, trans);
                            cmdVc.Parameters.AddWithValue("@MaVC", hd.MaVoucher.Value);
                            cmdVc.ExecuteNonQuery();
                        }

                        foreach (var ct in chiTiet)
                        {
                            using var detail = new NpgsqlCommand(@"
INSERT INTO ChiTietHoaDon (MaHoaDon, MaDichVu, SoLuong, DonGia, ThanhTien)
VALUES (@HD, @DV, @SL, @Gia, @Tien)", conn, trans);
                            detail.Parameters.AddWithValue("@HD", hd.MaHoaDon);
                            detail.Parameters.AddWithValue("@DV", ct.MaDichVu);
                            detail.Parameters.AddWithValue("@SL", ct.SoLuong);
                            detail.Parameters.AddWithValue("@Gia", ct.DonGia);
                            detail.Parameters.AddWithValue("@Tien", ct.ThanhTien);
                            detail.ExecuteNonQuery();
                        }

                        string sqlDatPhong = @"UPDATE DatPhong
                                               SET TrangThai = 'Đã trả',
                                                   GioTraThucTe = COALESCE(GioTraThucTe, CURRENT_TIMESTAMP)
                                               WHERE MaDatPhong = @MaDP AND TrangThai IN ('Đang ở', 'Đã trả')";
                        using (NpgsqlCommand cmdDP = new NpgsqlCommand(sqlDatPhong, conn, trans))
                        {
                            cmdDP.Parameters.AddWithValue("@MaDP", id);
                            cmdDP.ExecuteNonQuery();
                        }

                        decimal hoanDu = hd.TienDatCoc - (hd.TienPhong + hd.TienDichVu - hd.TienGiamGia);
                        if (hoanDu > 0)
                            PhieuDatCocDAL.GhiPhieu(conn, trans, id, "Hoan", hoanDu, BLL.LeTanDatPhongBLL.PhuongThucGhiSoCoc(hd.MaPTTT),
                                maNhanVien ?? 1, "Hoàn cọc dư khi thanh toán " + hd.MaHoaDon + " qua " + hd.MaPTTT);
                        trans.Commit();
                        return true;
                    }
                    catch
                    {
                        try { trans.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }
    }
}
