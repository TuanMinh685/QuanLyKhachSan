using System;
using System.Collections.Generic;
using Quản_Lý_Khách_Sạn.Models;

namespace Quản_Lý_Khách_Sạn.DAL
{
    public class VoucherDAL
    {
        public List<Voucher> GetAll()
        {
            var list = new List<Voucher>();
            string sql = "SELECT * FROM Voucher ORDER BY MaVoucher DESC";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    conn.Open();
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(MapVoucher(reader));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Lỗi lấy danh sách Voucher: " + ex.Message);
            }
            return list;
        }

        public Voucher GetById(int id)
        {
            string sql = "SELECT * FROM Voucher WHERE MaVoucher = @Id LIMIT 1";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    conn.Open();
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return MapVoucher(reader);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public Voucher GetById(int? id)
        {
            if (!id.HasValue) return null;
            return GetById(id.Value);
        }

        public bool GiamSoLuong(int maVoucher)
        {
            // Trừ số lượng voucher nếu cơ sở dữ liệu chưa bật trigger tự động
            string sql = @"
                UPDATE Voucher
                SET SoLuong = SoLuong - 1,
                    TrangThai = CASE WHEN (SoLuong - 1) <= 0 THEN FALSE ELSE TrangThai END
                WHERE MaVoucher = @Ma
                  AND SoLuong > 0
                  AND NOT EXISTS (
                      SELECT 1
                      FROM pg_trigger t
                      JOIN pg_class c ON c.oid = t.tgrelid
                      WHERE c.relname = 'hoadon'
                        AND t.tgname = 'trg_xulyvoucherhoadon'
                        AND t.tgenabled <> 'D'
                  )";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Ma", maVoucher);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                    return true;
                }
            }
            catch { return false; }
        }

        public Voucher GetByCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;

            string sql = "SELECT * FROM Voucher WHERE UPPER(btrim(Code)) = UPPER(btrim(@code)) LIMIT 1";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@code", code.Trim());
                    conn.Open();
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return MapVoucher(reader);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public bool Insert(Voucher v)
        {
            string sql = @"INSERT INTO Voucher (Code, TenChuongTrinh, GiaTri, LoaiGiam, DonToiThieu, NgayBatDau, NgayHetHan, SoLuong, TrangThai)
                           VALUES (@Code, @Ten, @GiaTri, @LoaiGiam, @DonToiThieu, @NgayBD, @NgayKT, @SoLuong, @TrangThai)";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Code", (string.IsNullOrEmpty(v.Code) || v.Code == "0") ? "VC" + DateTime.Now.ToString("yyMMddHHmmss") : v.Code.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@Ten", string.IsNullOrEmpty(v.TenChuongTrinh) ? "Khuyến mãi" : v.TenChuongTrinh.Trim());
                    cmd.Parameters.AddWithValue("@GiaTri", v.GiaTri);
                    cmd.Parameters.AddWithValue("@LoaiGiam", v.LoaiGiam ?? "PhanTram");
                    cmd.Parameters.AddWithValue("@DonToiThieu", v.DonToiThieu);
                    cmd.Parameters.Add(new NpgsqlParameter("@NgayBD", NpgsqlTypes.NpgsqlDbType.Date) { Value = v.NgayBatDau.Date });
                    cmd.Parameters.Add(new NpgsqlParameter("@NgayKT", NpgsqlTypes.NpgsqlDbType.Date) { Value = v.NgayHetHan.Date });
                    cmd.Parameters.AddWithValue("@SoLuong", v.SoLuong);
                    cmd.Parameters.AddWithValue("@TrangThai", v.TrangThai);
                    conn.Open();
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
            catch (PostgresException pex) when (pex.SqlState == "23505")
            {
                System.Windows.Forms.MessageBox.Show($"Mã voucher [{v.Code}] đã tồn tại trên hệ thống. Vui lòng nhập mã khác.", "Trùng mã Voucher", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Không thể thêm mới voucher: " + ex.Message, "Lỗi CSDL", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }

        public bool Update(Voucher v)
        {
            string sql = @"UPDATE Voucher SET Code=@Code, TenChuongTrinh=@Ten, GiaTri=@GiaTri, LoaiGiam=@LoaiGiam, DonToiThieu=@DonToiThieu, 
                           NgayBatDau=@NgayBD, NgayHetHan=@NgayKT, SoLuong=@SoLuong, TrangThai=@TrangThai 
                           WHERE MaVoucher=@MaVoucher";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@MaVoucher", v.MaVoucher ?? 0);
                    cmd.Parameters.AddWithValue("@Code", (string.IsNullOrEmpty(v.Code) || v.Code == "0") ? "VC" + DateTime.Now.ToString("yyMMddHHmmss") : v.Code.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@Ten", string.IsNullOrEmpty(v.TenChuongTrinh) ? "Khuyến mãi" : v.TenChuongTrinh.Trim());
                    cmd.Parameters.AddWithValue("@GiaTri", v.GiaTri);
                    cmd.Parameters.AddWithValue("@LoaiGiam", v.LoaiGiam ?? "PhanTram");
                    cmd.Parameters.AddWithValue("@DonToiThieu", v.DonToiThieu);
                    cmd.Parameters.Add(new NpgsqlParameter("@NgayBD", NpgsqlTypes.NpgsqlDbType.Date) { Value = v.NgayBatDau.Date });
                    cmd.Parameters.Add(new NpgsqlParameter("@NgayKT", NpgsqlTypes.NpgsqlDbType.Date) { Value = v.NgayHetHan.Date });
                    cmd.Parameters.AddWithValue("@SoLuong", v.SoLuong);
                    cmd.Parameters.AddWithValue("@TrangThai", v.TrangThai);
                    conn.Open();
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
            catch (PostgresException pex) when (pex.SqlState == "23505")
            {
                System.Windows.Forms.MessageBox.Show($"Mã voucher [{v.Code}] đã được dùng cho chương trình khác. Vui lòng chọn mã khác.", "Trùng mã Voucher", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Không thể cập nhật voucher: " + ex.Message, "Lỗi CSDL", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }

        public bool Delete(int id)
        {
            string sql = "DELETE FROM Voucher WHERE MaVoucher = @Id";
            try
            {
                using (SqlConnection conn = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    conn.Open();
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
            catch (PostgresException pex) when (pex.SqlState == "23503")
            {
                System.Windows.Forms.MessageBox.Show("Mã voucher này đã phát sinh trong lịch sử hóa đơn nên không thể xóa.\nBạn vui lòng bỏ chọn 'Kích hoạt' để ngừng áp dụng thay vì xóa.", "Đang có dữ liệu liên kết", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Không thể xóa voucher: " + ex.Message, "Lỗi CSDL", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }

        public bool Delete(int? id)
        {
            if (!id.HasValue) return false;
            return Delete(id.Value);
        }

        private Voucher MapVoucher(SqlDataReader reader)
        {
            var v = new Voucher();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                string col = reader.GetName(i).ToLower();
                object val = reader.GetValue(i);
                if (val == DBNull.Value) continue;

                if (col == "mavoucher") v.MaVoucher = Convert.ToInt32(val);
                else if (col == "code") v.Code = val.ToString() ?? "";
                else if (col == "tenchuongtrinh") v.TenChuongTrinh = val.ToString() ?? "";
                else if (col == "giatri") v.GiaTri = Convert.ToDecimal(val);
                else if (col == "loaigiam") v.LoaiGiam = val.ToString() ?? "PhanTram";
                else if (col == "dontoithieu") v.DonToiThieu = Convert.ToDecimal(val);
                else if (col == "ngaybatdau") v.NgayBatDau = DbSafeConvert.ToDateTime(val);
                else if (col == "ngayhethan") v.NgayHetHan = DbSafeConvert.ToDateTime(val);
                else if (col == "soluong") v.SoLuong = Convert.ToInt32(val);
                else if (col == "trangthai") v.TrangThai = Convert.ToBoolean(val);
            }
            return v;
        }
    }
}