using System;
using System.Collections.Generic;
using System.Data;
using Quản_Lý_Khách_Sạn.Models;

namespace Quản_Lý_Khách_Sạn.DAL
{
    public class PhuongThucThanhToanDAL
    {
        public List<PhuongThucThanhToanModel> GetAll()
        {
            List<PhuongThucThanhToanModel> list = new List<PhuongThucThanhToanModel>();
            string sql = "SELECT MaPhuongThuc, COALESCE(MaPTTT, '') AS MaPTTT, TenPhuongThuc, COALESCE(MoTa, '') AS MoTa, COALESCE(KichHoat, true) AS KichHoat FROM PhuongThucThanhToan ORDER BY MaPhuongThuc";
            DataTable dt = DatabaseHelper.ExecuteQuery(sql);

            foreach (DataRow r in dt.Rows)
            {
                list.Add(new PhuongThucThanhToanModel
                {
                    MaPhuongThuc = Convert.ToInt32(r["MaPhuongThuc"]),
                    MaPTTT = r["MaPTTT"].ToString(),
                    TenPhuongThuc = r["TenPhuongThuc"].ToString(),
                    MoTa = r["MoTa"].ToString(),
                    KichHoat = Convert.ToBoolean(r["KichHoat"])
                });
            }
            return list;
        }

        private static string SuyRaMaPTTT(string ten, string maPTTT = null)
        {
            if (!string.IsNullOrWhiteSpace(maPTTT))
            {
                string raw = maPTTT.Trim().ToUpperInvariant();
                return raw.Length <= 10 ? raw : raw.Substring(0, 10);
            }
            string t = (ten ?? "").Trim().ToLowerInvariant();
            if (t == "tiền mặt") return "TM";
            if (t == "chuyển khoản") return "CK";
            if (t == "thẻ") return "POS";
            if (t.Contains("momo")) return "MOMO";
            if (t.Contains("apple pay") || t.Contains("contactless")) return "APPLEPAY";
            if (t.Contains("vnpay") || t.Contains("emvco")) return "VNPAY";
            return "PT" + DateTime.Now.ToString("HHmmss");
        }

        public bool Insert(string ten, string moTa, bool kichHoat, string maPTTT = null)
        {
            try
            {
                string tenGon = (ten ?? "").Trim();
                if (tenGon.Length > 50) tenGon = tenGon.Substring(0, 50);
                string moTaGon = string.IsNullOrWhiteSpace(moTa) ? null : (moTa.Trim().Length > 200 ? moTa.Trim().Substring(0, 200) : moTa.Trim());
                string ma = SuyRaMaPTTT(tenGon, maPTTT);

                object tonTaiMa = DatabaseHelper.ExecuteScalar(
                    "SELECT COUNT(*) FROM PhuongThucThanhToan WHERE UPPER(MaPTTT) = @Ma",
                    new[] { new SqlParameter("@Ma", ma) });
                if (Convert.ToInt32(tonTaiMa) > 0)
                {
                    ma = "PT" + DateTime.Now.ToString("mmss") + Random.Shared.Next(10, 99);
                }

                string sql = "INSERT INTO PhuongThucThanhToan (MaPTTT, TenPhuongThuc, MoTa, KichHoat) VALUES (@MaPTTT, @Ten, @MoTa, @KichHoat)";
                SqlParameter[] pars = {
                    new SqlParameter("@MaPTTT", ma),
                    new SqlParameter("@Ten", tenGon),
                    new SqlParameter("@MoTa", (object)moTaGon ?? DBNull.Value),
                    new SqlParameter("@KichHoat", kichHoat)
                };
                return DatabaseHelper.ExecuteNonQuery(sql, pars) > 0;
            }
            catch (PostgresException pex) when (pex.SqlState == "23505")
            {
                System.Windows.Forms.MessageBox.Show($"Phương thức thanh toán [{ten}] đã tồn tại trong danh mục.", "Trùng phương thức", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Không thể thêm phương thức thanh toán: " + ex.Message, "Lỗi CSDL", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }

        public bool Update(int ma, string ten, string moTa, bool kichHoat)
        {
            try
            {
                string tenGon = (ten ?? "").Trim();
                if (tenGon.Length > 50) tenGon = tenGon.Substring(0, 50);
                string moTaGon = string.IsNullOrWhiteSpace(moTa) ? null : (moTa.Trim().Length > 200 ? moTa.Trim().Substring(0, 200) : moTa.Trim());

                string sql = "UPDATE PhuongThucThanhToan SET TenPhuongThuc = @Ten, MoTa = @MoTa, KichHoat = @KichHoat WHERE MaPhuongThuc = @Ma";
                SqlParameter[] pars = {
                    new SqlParameter("@Ma", ma),
                    new SqlParameter("@Ten", tenGon),
                    new SqlParameter("@MoTa", (object)moTaGon ?? DBNull.Value),
                    new SqlParameter("@KichHoat", kichHoat)
                };
                return DatabaseHelper.ExecuteNonQuery(sql, pars) > 0;
            }
            catch (PostgresException pex) when (pex.SqlState == "23505")
            {
                System.Windows.Forms.MessageBox.Show($"Tên phương thức [{ten}] đã được sử dụng. Vui lòng chọn tên khác.", "Trùng tên phương thức", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Không thể cập nhật phương thức thanh toán: " + ex.Message, "Lỗi CSDL", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }

        public bool Delete(int ma)
        {
            try
            {
                string sql = "DELETE FROM PhuongThucThanhToan WHERE MaPhuongThuc = @Ma";
                SqlParameter[] pars = { new SqlParameter("@Ma", ma) };
                return DatabaseHelper.ExecuteNonQuery(sql, pars) > 0;
            }
            catch (PostgresException pex) when (pex.SqlState == "23503")
            {
                System.Windows.Forms.MessageBox.Show("Phương thức thanh toán này đã được ghi nhận trên hóa đơn khách hàng nên không thể xóa.\nBạn vui lòng bỏ chọn 'Kích hoạt' để tạm khóa thay vì xóa.", "Đang có dữ liệu liên kết", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Không thể xóa phương thức thanh toán: " + ex.Message, "Lỗi CSDL", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }
    }
}
