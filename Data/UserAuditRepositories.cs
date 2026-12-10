using HrApp.Models;
using Microsoft.Data.Sqlite;

namespace HrApp.Data;

/// <summary>Репозиторий пользователей и ролей системы.</summary>
public sealed class UserRepository(Db db)
{
    public List<(int Id, string Name)> GetRoles()
    {
        var list = new List<(int, string)>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name FROM roles ORDER BY id";
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add((r.GetInt32(0), r.GetString(1)));
        return list;
    }

    public List<AppUser> GetAll()
    {
        var list = new List<AppUser>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT u.id, u.login, u.password_hash, u.salt, u.iterations, u.role_id, u.employee_id, u.is_active,
                   r.name, CASE WHEN e.id IS NULL THEN NULL ELSE e.last_name || ' ' || e.first_name END
            FROM users u
            JOIN roles r ON r.id = u.role_id
            LEFT JOIN employees e ON e.id = u.employee_id
            ORDER BY u.login
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(ReadUser(r));
        return list;
    }

    public AppUser? GetByLogin(string login)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT u.id, u.login, u.password_hash, u.salt, u.iterations, u.role_id, u.employee_id, u.is_active,
                   r.name, CASE WHEN e.id IS NULL THEN NULL ELSE e.last_name || ' ' || e.first_name END
            FROM users u
            JOIN roles r ON r.id = u.role_id
            LEFT JOIN employees e ON e.id = u.employee_id
            WHERE u.login = $l
            """;
        cmd.Parameters.AddWithValue("$l", login.Trim());
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    public int Add(AppUser user)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO users(login, password_hash, salt, iterations, role_id, employee_id, is_active)
            VALUES($l, $h, $s, $i, $r, $e, $a);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$l", user.Login.Trim());
        cmd.Parameters.AddWithValue("$h", user.PasswordHash);
        cmd.Parameters.AddWithValue("$s", user.Salt);
        cmd.Parameters.AddWithValue("$i", user.Iterations);
        cmd.Parameters.AddWithValue("$r", user.RoleId);
        cmd.Parameters.AddWithValue("$e", user.EmployeeId.HasValue ? user.EmployeeId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$a", user.IsActive ? 1 : 0);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void UpdateRoleAndStatus(int userId, int roleId, bool isActive)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE users SET role_id = $r, is_active = $a WHERE id = $id";
        cmd.Parameters.AddWithValue("$r", roleId);
        cmd.Parameters.AddWithValue("$a", isActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();
    }

    public void UpdatePassword(int userId, string hash, string salt, int iterations)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE users SET password_hash = $h, salt = $s, iterations = $i WHERE id = $id";
        cmd.Parameters.AddWithValue("$h", hash);
        cmd.Parameters.AddWithValue("$s", salt);
        cmd.Parameters.AddWithValue("$i", iterations);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();
    }

    private static AppUser ReadUser(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Login = r.GetString(1),
        PasswordHash = r.GetString(2),
        Salt = r.GetString(3),
        Iterations = r.GetInt32(4),
        RoleId = r.GetInt32(5),
        EmployeeId = r.IsDBNull(6) ? null : r.GetInt32(6),
        IsActive = r.GetInt32(7) != 0,
        RoleName = r.GetString(8),
        EmployeeName = r.IsDBNull(9) ? null : r.GetString(9)
    };
}

/// <summary>Репозиторий журнала аудита.</summary>
public sealed class AuditRepository(Db db)
{
    public void Write(int userId, string action, string entity, int? entityId = null)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO audit_log(user_id, action, entity, entity_id, ts)
            VALUES($u, $a, $e, $id, $ts)
            """;
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$a", action);
        cmd.Parameters.AddWithValue("$e", entity);
        cmd.Parameters.AddWithValue("$id", entityId.HasValue ? entityId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.ExecuteNonQuery();
    }

    public List<AuditEntry> GetAll(string? dateFrom = null, string? dateTo = null)
    {
        var list = new List<AuditEntry>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(dateFrom))
        {
            where.Add("substr(a.ts, 1, 10) >= $df");
            cmd.Parameters.AddWithValue("$df", dateFrom);
        }
        if (!string.IsNullOrWhiteSpace(dateTo))
        {
            where.Add("substr(a.ts, 1, 10) <= $dt");
            cmd.Parameters.AddWithValue("$dt", dateTo);
        }
        string filterSql = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";

        cmd.CommandText = $"""
            SELECT a.id, a.user_id, u.login, a.action, a.entity, a.entity_id, a.ts
            FROM audit_log a
            JOIN users u ON u.id = a.user_id
            {filterSql}
            ORDER BY a.id DESC
            LIMIT 500
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new AuditEntry
            {
                Id = r.GetInt32(0),
                UserId = r.GetInt32(1),
                UserLogin = r.GetString(2),
                Action = r.GetString(3),
                Entity = r.GetString(4),
                EntityId = r.IsDBNull(5) ? null : r.GetInt32(5),
                Ts = r.GetString(6)
            });
        }
        return list;
    }
}
