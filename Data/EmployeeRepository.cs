using HrApp.Models;
using Microsoft.Data.Sqlite;

namespace HrApp.Data;

/// <summary>Репозиторий сотрудников с фильтрацией и получением по идентификатору.</summary>
public sealed class EmployeeRepository(Db db)
{
    public List<Employee> GetAll(string? search = null, int? departmentId = null, string? status = null)
    {
        var list = new List<Employee>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        var where = new List<string>();
        if (departmentId.HasValue && departmentId.Value > 0)
        {
            where.Add("e.department_id = $dept");
            cmd.Parameters.AddWithValue("$dept", departmentId.Value);
        }
        if (!string.IsNullOrWhiteSpace(status) && status != "Все")
        {
            where.Add("e.status = $st");
            cmd.Parameters.AddWithValue("$st", status);
        }

        string filterSql = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";
        cmd.CommandText = $"""
            SELECT e.id, e.last_name, e.first_name, e.middle_name, e.birth_date, e.passport,
                   e.inn, e.snils, e.address, e.phone, e.email, e.hire_date, e.fire_date,
                   e.department_id, e.position_id, e.status, d.name, p.name
            FROM employees e
            JOIN departments d ON d.id = e.department_id
            JOIN positions p   ON p.id = e.position_id
            {filterSql}
            ORDER BY e.last_name, e.first_name
            """;

        string? query = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var emp = ReadEmployee(r);
            // Фильтрация по ФИО в C# обеспечивает корректный регистронезависимый поиск по кириллице
            if (query is null || emp.FullName.Contains(query, StringComparison.OrdinalIgnoreCase))
                list.Add(emp);
        }
        return list;
    }

    public Employee? GetById(int id)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT e.id, e.last_name, e.first_name, e.middle_name, e.birth_date, e.passport,
                   e.inn, e.snils, e.address, e.phone, e.email, e.hire_date, e.fire_date,
                   e.department_id, e.position_id, e.status, d.name, p.name
            FROM employees e
            JOIN departments d ON d.id = e.department_id
            JOIN positions p   ON p.id = e.position_id
            WHERE e.id = $id
            """;
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadEmployee(r) : null;
    }

    public int Add(Employee e, SqliteConnection? externalConn = null, SqliteTransaction? tx = null)
    {
        bool own = externalConn is null;
        var conn = externalConn ?? db.Open();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO employees(last_name, first_name, middle_name, birth_date, passport, inn, snils,
                    address, phone, email, hire_date, fire_date, department_id, position_id, status)
                VALUES($l, $f, $m, $b, $p, $inn, $sn, $a, $ph, $em, $h, $fr, $d, $pos, $st);
                SELECT last_insert_rowid();
                """;
            FillParams(cmd, e);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
        finally
        {
            if (own) conn.Dispose();
        }
    }

    public void Update(Employee e)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE employees
            SET last_name=$l, first_name=$f, middle_name=$m, birth_date=$b, passport=$p,
                inn=$inn, snils=$sn, address=$a, phone=$ph, email=$em, hire_date=$h,
                fire_date=$fr, department_id=$d, position_id=$pos, status=$st
            WHERE id=$id
            """;
        FillParams(cmd, e);
        cmd.Parameters.AddWithValue("$id", e.Id);
        cmd.ExecuteNonQuery();
    }

    private static void FillParams(SqliteCommand cmd, Employee e)
    {
        cmd.Parameters.AddWithValue("$l", e.LastName.Trim());
        cmd.Parameters.AddWithValue("$f", e.FirstName.Trim());
        cmd.Parameters.AddWithValue("$m", e.MiddleName.Trim());
        cmd.Parameters.AddWithValue("$b", e.BirthDate);
        cmd.Parameters.AddWithValue("$p", e.Passport.Trim());
        cmd.Parameters.AddWithValue("$inn", e.Inn.Trim());
        cmd.Parameters.AddWithValue("$sn", e.Snils.Trim());
        cmd.Parameters.AddWithValue("$a", e.Address.Trim());
        cmd.Parameters.AddWithValue("$ph", e.Phone.Trim());
        cmd.Parameters.AddWithValue("$em", e.Email.Trim());
        cmd.Parameters.AddWithValue("$h", e.HireDate);
        cmd.Parameters.AddWithValue("$fr", (object?)e.FireDate ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$d", e.DepartmentId);
        cmd.Parameters.AddWithValue("$pos", e.PositionId);
        cmd.Parameters.AddWithValue("$st", e.Status);
    }

    private static Employee ReadEmployee(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        LastName = r.GetString(1),
        FirstName = r.GetString(2),
        MiddleName = r.GetString(3),
        BirthDate = r.GetString(4),
        Passport = r.GetString(5),
        Inn = r.GetString(6),
        Snils = r.GetString(7),
        Address = r.GetString(8),
        Phone = r.GetString(9),
        Email = r.GetString(10),
        HireDate = r.GetString(11),
        FireDate = r.IsDBNull(12) ? null : r.GetString(12),
        DepartmentId = r.GetInt32(13),
        PositionId = r.GetInt32(14),
        Status = r.GetString(15),
        DepartmentName = r.GetString(16),
        PositionName = r.GetString(17)
    };
}

/// <summary>Репозиторий штатного расписания с расчётом занятых и вакантных ставок.</summary>
public sealed class StaffingRepository(Db db)
{
    public List<StaffUnit> GetAll()
    {
        var list = new List<StaffUnit>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT s.id, s.department_id, s.position_id, s.units, s.salary, s.effective_from,
                   d.name, p.name,
                   (SELECT COUNT(*) FROM employees e
                    WHERE e.department_id = s.department_id
                      AND e.position_id = s.position_id
                      AND e.status = 'Работает') AS occupied
            FROM staffing s
            JOIN departments d ON d.id = s.department_id
            JOIN positions p   ON p.id = s.position_id
            ORDER BY d.name, p.name
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new StaffUnit
            {
                Id = r.GetInt32(0),
                DepartmentId = r.GetInt32(1),
                PositionId = r.GetInt32(2),
                Units = r.GetDecimal(3),
                Salary = r.GetDecimal(4),
                EffectiveFrom = r.GetString(5),
                DepartmentName = r.GetString(6),
                PositionName = r.GetString(7),
                Occupied = r.GetInt32(8)
            });
        }
        return list;
    }

    public int Add(StaffUnit u)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO staffing(department_id, position_id, units, salary, effective_from)
            VALUES($d, $p, $u, $s, $e);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$d", u.DepartmentId);
        cmd.Parameters.AddWithValue("$p", u.PositionId);
        cmd.Parameters.AddWithValue("$u", u.Units);
        cmd.Parameters.AddWithValue("$s", u.Salary);
        cmd.Parameters.AddWithValue("$e", u.EffectiveFrom);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Update(StaffUnit u)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE staffing
            SET department_id=$d, position_id=$p, units=$u, salary=$s, effective_from=$e
            WHERE id=$id
            """;
        cmd.Parameters.AddWithValue("$d", u.DepartmentId);
        cmd.Parameters.AddWithValue("$p", u.PositionId);
        cmd.Parameters.AddWithValue("$u", u.Units);
        cmd.Parameters.AddWithValue("$s", u.Salary);
        cmd.Parameters.AddWithValue("$e", u.EffectiveFrom);
        cmd.Parameters.AddWithValue("$id", u.Id);
        cmd.ExecuteNonQuery();
    }

    public void Delete(int id)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM staffing WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }
}
