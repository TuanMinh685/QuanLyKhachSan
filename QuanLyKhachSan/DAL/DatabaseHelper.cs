using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.IO;
using Npgsql;

namespace Quản_Lý_Khách_Sạn.DAL
{
    public class DatabaseHelper
    {
        private static readonly Dictionary<string, string> envValues = LoadDotEnv();
        private static string connectionString = GetSetting("HOTEL_DB_CONN");

        private static Dictionary<string, string> LoadDotEnv()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] startDirs = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string start in startDirs)
            {
                if (string.IsNullOrWhiteSpace(start)) continue;
                var dir = new DirectoryInfo(start);
                for (int depth = 0; depth < 8 && dir != null; depth++, dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, ".env");
                    if (!File.Exists(candidate)) continue;
                    foreach (string rawLine in File.ReadAllLines(candidate))
                    {
                        string line = rawLine.Trim();
                        if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim().Trim('"');
                        if (!result.ContainsKey(key)) result[key] = val;
                    }
                    return result;
                }
            }
            return result;
        }

        private static string GetSetting(string key, string fallback = "")
        {
            string env = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
            if (envValues.TryGetValue(key, out string fromFile) && !string.IsNullOrWhiteSpace(fromFile))
                return fromFile.Trim();
            return fallback;
        }

        private static string BuildActiveConnectionString()
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
                return connectionString;

            string host = GetSetting("HOTEL_DB_HOST", ConfigurationManager.AppSettings["HotelDbHost"] ?? "aws-0-ap-northeast-2.pooler.supabase.com");
            int port = int.TryParse(GetSetting("HOTEL_DB_PORT", ConfigurationManager.AppSettings["HotelDbPort"] ?? "5432"), out int p) ? p : 5432;
            string db = GetSetting("HOTEL_DB_NAME", ConfigurationManager.AppSettings["HotelDbName"] ?? "postgres");
            string tenant = GetSetting("HOTEL_DB_TENANT", ConfigurationManager.AppSettings["HotelDbTenant"] ?? "");

            string roleUser;
            string rolePass;
            if (string.IsNullOrWhiteSpace(Session.TenDangNhap))
            {
                roleUser = GetSetting("HOTEL_DB_AUTH_USER", "role_xac_thuc_ks");
                rolePass = GetSetting("HOTEL_DB_AUTH_PASS");
            }
            else if (Session.LaAdmin)
            {
                roleUser = GetSetting("HOTEL_DB_ADMIN_USER", "role_quan_tri_ks");
                rolePass = GetSetting("HOTEL_DB_ADMIN_PASS");
            }
            else
            {
                roleUser = GetSetting("HOTEL_DB_LETAN_USER", "role_le_tan_ks");
                rolePass = GetSetting("HOTEL_DB_LETAN_PASS");
            }

            if (string.IsNullOrWhiteSpace(rolePass))
                throw new InvalidOperationException("Chưa cấu hình mật khẩu kết nối CSDL trong file .env (xem .env.example).");

            string fullUser = !string.IsNullOrWhiteSpace(tenant) && !roleUser.Contains('.')
                ? $"{roleUser}.{tenant}"
                : roleUser;

            var csb = new NpgsqlConnectionStringBuilder
            {
                Host = host,
                Port = port,
                Database = db,
                Username = fullUser,
                Password = rolePass,
                SslMode = SslMode.Require,
                Timeout = 30,
                CommandTimeout = 60,
                Pooling = true,
                MinPoolSize = 1,
                MaxPoolSize = 20,
                ConnectionIdleLifetime = 300,
                KeepAlive = 30,
                Timezone = "Asia/Ho_Chi_Minh"
            };
            return csb.ConnectionString;
        }

        public static NpgsqlConnection GetConnection()
        {
            var settings = new NpgsqlConnectionStringBuilder(BuildActiveConnectionString()) { Timezone = "Asia/Ho_Chi_Minh" };
            var conn = new NpgsqlConnection(settings.ConnectionString);
            string currentUserName = Session.TenDangNhap ?? "";
            conn.StateChange += (_, e) =>
            {
                if (e.OriginalState != ConnectionState.Closed || e.CurrentState != ConnectionState.Open) return;
                using var setup = new NpgsqlCommand("SELECT set_config('TimeZone', 'Asia/Ho_Chi_Minh', false), set_config('app.current_user', @AppUser, false)", conn);
                setup.Parameters.AddWithValue("@AppUser", currentUserName);
                setup.ExecuteNonQuery();
                if (!string.IsNullOrEmpty(settings.SearchPath))
                {
                    using var spCmd = new NpgsqlCommand("SELECT set_config('search_path', @Path, false)", conn);
                    spCmd.Parameters.AddWithValue("@Path", settings.SearchPath);
                    spCmd.ExecuteNonQuery();
                }
            };
            return conn;
        }

        public static int ExecuteNonQuery(string query, NpgsqlParameter[] parameters = null)
        {
            using (NpgsqlConnection conn = GetConnection())
            {
                using (NpgsqlCommand cmd = new NpgsqlCommand(query, conn))
                {
                    if (parameters != null)
                        cmd.Parameters.AddRange(parameters);
                    conn.Open();
                    return cmd.ExecuteNonQuery();
                }
            }
        }

        public static DataTable ExecuteQuery(string query, NpgsqlParameter[] parameters = null)
        {
            using (NpgsqlConnection conn = GetConnection())
            {
                using (NpgsqlCommand cmd = new NpgsqlCommand(query, conn))
                {
                    if (parameters != null)
                        cmd.Parameters.AddRange(parameters);
                    using (NpgsqlDataAdapter adapter = new NpgsqlDataAdapter(cmd))
                    {
                        DataTable dt = new DataTable();
                        adapter.Fill(dt);
                        return dt;
                    }
                }
            }
        }

        public static object ExecuteScalar(string query, NpgsqlParameter[] parameters = null)
        {
            using (NpgsqlConnection conn = GetConnection())
            {
                using (NpgsqlCommand cmd = new NpgsqlCommand(query, conn))
                {
                    if (parameters != null)
                        cmd.Parameters.AddRange(parameters);
                    conn.Open();
                    return cmd.ExecuteScalar();
                }
            }
        }
    }
}
