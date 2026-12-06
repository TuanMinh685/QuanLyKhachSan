using System;
using System.Collections.Generic;
using System.Text;
namespace Quản_Lý_Khách_Sạn.DAL
{
    internal class PhongDAL
    {
        public static SqlConnection GetConnection() => DatabaseHelper.GetConnection();
    }
}
