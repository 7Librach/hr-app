using HrApp.Models;
using Microsoft.Data.Sqlite;

namespace HrApp.Data;

/// <summary>Репозиторий кадровых приказов (транзакционное оформление и запись аудита).</summary>
public sealed class OrderRepository(Db db)
{
    public List<HrOrder> GetAll(string? orderType = null, string? dateFrom = null, string? dateTo = null)
    {
        var list = new List<HrOrder>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(orderType) && orderType != "all")
        {
            where.Add("o.order_type = $t");
            cmd.Parameters.AddWithValue("$t", orderType);
        }
        if (!string.IsNullOrWhiteSpace(dateFrom))
        {
            where.Add("o.order_date >= $df");
            cmd.Parameters.AddWithValue("$df", dateFrom);
        }
        if (!string.IsNullOrWhiteSpace(dateTo))
        {
            where.Add("o.order_date <= $dt");
            cmd.Parameters.AddWithValue("$dt", dateTo);
        }
        string filterSql = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";

        cmd.CommandText = $"""
            SELECT o.id, o.order_type, o.number, o.order_date, o.employee_id,
                   o.reason, o.base_document, o.created_by,
                   e.last_name || ' ' || e.first_name || ' ' || e.middle_name,
                   u.login
            FROM orders o
            JOIN employees e ON e.id = o.employee_id
            JOIN users u     ON u.id = o.created_by
            {filterSql}
            ORDER BY o.order_date DESC, o.id DESC
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new HrOrder
            {
                Id = r.GetInt32(0),
                OrderType = r.GetString(1),
                Number = r.GetString(2),
                OrderDate = r.GetString(3),
                EmployeeId = r.GetInt32(4),
                Reason = r.GetString(5),
                BaseDocument = r.GetString(6),
                CreatedBy = r.GetInt32(7),
                EmployeeName = r.GetString(8).Trim(),
                CreatedByLogin = r.GetString(9)
            });
        }
        return list;
    }

    public string GenerateNextNumber(SqliteConnection conn, SqliteTransaction tx, string orderDate)
    {
        string year = orderDate.Length >= 4 ? orderDate[..4] : DateTime.Today.Year.ToString();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT COUNT(*) FROM orders WHERE number LIKE $pat";
        cmd.Parameters.AddWithValue("$pat", $"%/{year}");
        int next = Convert.ToInt32(cmd.ExecuteScalar()) + 1;
        return $"{next:000}-к/{year}";
    }

    /// <summary>Оформляет приказ о приёме (создаёт нового или восстанавливает сотрудника).</summary>
    public int CreateHireOrder(Employee? newEmployee, int? existingEmployeeId, int deptId, int posId,
        string orderDate, string reason, string baseDoc, int userId)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        int empId;
        if (newEmployee is not null)
        {
            newEmployee.DepartmentId = deptId;
            newEmployee.PositionId = posId;
            newEmployee.HireDate = orderDate;
            newEmployee.FireDate = null;
            newEmployee.Status = "Работает";
            empId = new EmployeeRepository(db).Add(newEmployee, conn, tx);
        }
        else if (existingEmployeeId.HasValue)
        {
            empId = existingEmployeeId.Value;
            using var upd = conn.CreateCommand();
            upd.Transaction = tx;
            upd.CommandText = """
                UPDATE employees
                SET department_id = $d, position_id = $p, hire_date = $h, fire_date = NULL, status = 'Работает'
                WHERE id = $id
                """;
            upd.Parameters.AddWithValue("$d", deptId);
            upd.Parameters.AddWithValue("$p", posId);
            upd.Parameters.AddWithValue("$h", orderDate);
            upd.Parameters.AddWithValue("$id", empId);
            if (upd.ExecuteNonQuery() == 0)
                throw new InvalidOperationException("Сотрудник не найден.");
        }
        else
        {
            throw new InvalidOperationException("Не указан сотрудник для приёма.");
        }

        string number = GenerateNextNumber(conn, tx, orderDate);
        int orderId = InsertOrderRow(conn, tx, "hire", number, orderDate, empId, reason, baseDoc, userId);
        WriteAudit(conn, tx, userId, "ORDER_HIRE", "orders", orderId);

        tx.Commit();
        return orderId;
    }

    /// <summary>Оформляет приказ о переводе сотрудника на другую должность/отдел.</summary>
    public int CreateTransferOrder(int employeeId, int newDeptId, int newPosId,
        string orderDate, string reason, string baseDoc, int userId)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        using var upd = conn.CreateCommand();
        upd.Transaction = tx;
        upd.CommandText = "UPDATE employees SET department_id = $d, position_id = $p WHERE id = $id AND status = 'Работает'";
        upd.Parameters.AddWithValue("$d", newDeptId);
        upd.Parameters.AddWithValue("$p", newPosId);
        upd.Parameters.AddWithValue("$id", employeeId);
        if (upd.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("Перевод возможен только для работающего сотрудника.");

        string number = GenerateNextNumber(conn, tx, orderDate);
        int orderId = InsertOrderRow(conn, tx, "transfer", number, orderDate, employeeId, reason, baseDoc, userId);
        WriteAudit(conn, tx, userId, "ORDER_TRANSFER", "orders", orderId);

        tx.Commit();
        return orderId;
    }

    /// <summary>Оформляет приказ об увольнении сотрудника.</summary>
    public int CreateFireOrder(int employeeId, string orderDate, string reason, string baseDoc, int userId)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        using var upd = conn.CreateCommand();
        upd.Transaction = tx;
        upd.CommandText = "UPDATE employees SET status = 'Уволен', fire_date = $fd WHERE id = $id AND status <> 'Уволен'";
        upd.Parameters.AddWithValue("$fd", orderDate);
        upd.Parameters.AddWithValue("$id", employeeId);
        if (upd.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("Сотрудник не найден или уже уволен.");

        string number = GenerateNextNumber(conn, tx, orderDate);
        int orderId = InsertOrderRow(conn, tx, "fire", number, orderDate, employeeId, reason, baseDoc, userId);
        WriteAudit(conn, tx, userId, "ORDER_FIRE", "orders", orderId);

        tx.Commit();
        return orderId;
    }

    /// <summary>Оформляет приказ на отпуск.</summary>
    public int CreateVacationOrder(int employeeId, string orderDate, string reason, string baseDoc, int userId, int? vacationId = null)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        string number = GenerateNextNumber(conn, tx, orderDate);
        int orderId = InsertOrderRow(conn, tx, "vacation", number, orderDate, employeeId, reason, baseDoc, userId);

        if (vacationId.HasValue)
        {
            using var upd = conn.CreateCommand();
            upd.Transaction = tx;
            upd.CommandText = "UPDATE vacations SET order_id = $oid WHERE id = $vid";
            upd.Parameters.AddWithValue("$oid", orderId);
            upd.Parameters.AddWithValue("$vid", vacationId.Value);
            upd.ExecuteNonQuery();
        }

        WriteAudit(conn, tx, userId, "ORDER_VACATION", "orders", orderId);
        tx.Commit();
        return orderId;
    }

    private static int InsertOrderRow(SqliteConnection conn, SqliteTransaction tx,
        string type, string number, string date, int empId, string reason, string baseDoc, int userId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO orders(order_type, number, order_date, employee_id, reason, base_document, created_by)
            VALUES($t, $n, $d, $e, $r, $b, $u);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$t", type);
        cmd.Parameters.AddWithValue("$n", number);
        cmd.Parameters.AddWithValue("$d", date);
        cmd.Parameters.AddWithValue("$e", empId);
        cmd.Parameters.AddWithValue("$r", reason.Trim());
        cmd.Parameters.AddWithValue("$b", baseDoc.Trim());
        cmd.Parameters.AddWithValue("$u", userId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void WriteAudit(SqliteConnection conn, SqliteTransaction tx, int userId, string action, string entity, int entityId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO audit_log(user_id, action, entity, entity_id, ts) VALUES($u, $a, $e, $id, $ts)";
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$a", action);
        cmd.Parameters.AddWithValue("$e", entity);
        cmd.Parameters.AddWithValue("$id", entityId);
        cmd.Parameters.AddWithValue("$ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.ExecuteNonQuery();
    }
}

/// <summary>Репозиторий графика отпусков с контролем пересечений и нормы 28 дней (ст. 114 ТК РФ).</summary>
public sealed class VacationRepository(Db db)
{
    public const int AnnualNormDays = 28;

    public List<Vacation> GetAll(int? year = null)
    {
        var list = new List<Vacation>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        string where = year.HasValue ? "WHERE substr(v.date_from, 1, 4) = $y" : "";
        if (year.HasValue) cmd.Parameters.AddWithValue("$y", year.Value.ToString());

        cmd.CommandText = $"""
            SELECT v.id, v.employee_id, v.date_from, v.date_to, v.days, v.kind, v.order_id,
                   e.last_name || ' ' || e.first_name || ' ' || e.middle_name,
                   d.name, o.number
            FROM vacations v
            JOIN employees e   ON e.id = v.employee_id
            JOIN departments d ON d.id = e.department_id
            LEFT JOIN orders o ON o.id = v.order_id
            {where}
            ORDER BY v.date_from
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Vacation
            {
                Id = r.GetInt32(0),
                EmployeeId = r.GetInt32(1),
                DateFrom = r.GetString(2),
                DateTo = r.GetString(3),
                Days = r.GetInt32(4),
                Kind = r.GetString(5),
                OrderId = r.IsDBNull(6) ? null : r.GetInt32(6),
                EmployeeName = r.GetString(7).Trim(),
                DepartmentName = r.GetString(8),
                OrderNumber = r.IsDBNull(9) ? null : r.GetString(9)
            });
        }
        return list;
    }

    public int GetUsedDays(int employeeId, int year, int? excludeId = null)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(SUM(days), 0) FROM vacations
            WHERE employee_id = $e
              AND substr(date_from, 1, 4) = $y
              AND kind = 'Ежегодный основной'
              AND ($ex IS NULL OR id <> $ex)
            """;
        cmd.Parameters.AddWithValue("$e", employeeId);
        cmd.Parameters.AddWithValue("$y", year.ToString());
        cmd.Parameters.AddWithValue("$ex", excludeId.HasValue ? excludeId.Value : DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public bool HasOverlap(int employeeId, string dateFrom, string dateTo, int? excludeId = null)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*) FROM vacations
            WHERE employee_id = $e
              AND date_from <= $to
              AND date_to >= $from
              AND ($ex IS NULL OR id <> $ex)
            """;
        cmd.Parameters.AddWithValue("$e", employeeId);
        cmd.Parameters.AddWithValue("$from", dateFrom);
        cmd.Parameters.AddWithValue("$to", dateTo);
        cmd.Parameters.AddWithValue("$ex", excludeId.HasValue ? excludeId.Value : DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    public int Add(Vacation v)
    {
        ValidateVacation(v, null);
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO vacations(employee_id, date_from, date_to, days, kind, order_id)
            VALUES($e, $f, $t, $d, $k, $o);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$e", v.EmployeeId);
        cmd.Parameters.AddWithValue("$f", v.DateFrom);
        cmd.Parameters.AddWithValue("$t", v.DateTo);
        cmd.Parameters.AddWithValue("$d", v.Days);
        cmd.Parameters.AddWithValue("$k", v.Kind);
        cmd.Parameters.AddWithValue("$o", v.OrderId.HasValue ? v.OrderId.Value : DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Delete(int id)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM vacations WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    private void ValidateVacation(Vacation v, int? excludeId)
    {
        if (!DateTime.TryParse(v.DateFrom, out var from) || !DateTime.TryParse(v.DateTo, out var to))
            throw new InvalidOperationException("Некорректный формат дат отпуска.");
        if (to < from)
            throw new InvalidOperationException("Дата окончания отпуска не может быть раньше даты начала.");
        v.Days = (to - from).Days + 1;
        if (HasOverlap(v.EmployeeId, v.DateFrom, v.DateTo, excludeId))
            throw new InvalidOperationException("Обнаружено пересечение с уже запланированным отпуском сотрудника.");
        if (v.Kind == "Ежегодный основной")
        {
            int used = GetUsedDays(v.EmployeeId, from.Year, excludeId);
            if (used + v.Days > AnnualNormDays)
                throw new InvalidOperationException(
                    $"Превышена годовая норма отпуска (28 дн. по ст. 114 ТК РФ). Остаток: {Math.Max(0, AnnualNormDays - used)} дн.");
        }
    }
}

/// <summary>Репозиторий табеля учёта рабочего времени.</summary>
public sealed class TimesheetRepository(Db db)
{
    public List<TimesheetRow> GetMonth(int year, int month)
    {
        var list = new List<TimesheetRow>();
        string prefix = $"{year:0000}-{month:00}-";
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, employee_id, work_date, hours, code FROM timesheet WHERE work_date LIKE $p";
        cmd.Parameters.AddWithValue("$p", prefix + "%");
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new TimesheetRow
            {
                Id = r.GetInt32(0),
                EmployeeId = r.GetInt32(1),
                WorkDate = r.GetString(2),
                Hours = r.GetDecimal(3),
                Code = r.GetString(4)
            });
        }
        return list;
    }

    public void SaveBatch(IEnumerable<TimesheetRow> rows)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO timesheet(employee_id, work_date, hours, code)
            VALUES($e, $d, $h, $c)
            ON CONFLICT(employee_id, work_date) DO UPDATE SET hours = excluded.hours, code = excluded.code
            """;
        var pE = cmd.Parameters.Add("$e", SqliteType.Integer);
        var pD = cmd.Parameters.Add("$d", SqliteType.Text);
        var pH = cmd.Parameters.Add("$h", SqliteType.Real);
        var pC = cmd.Parameters.Add("$c", SqliteType.Text);

        foreach (var row in rows)
        {
            pE.Value = row.EmployeeId;
            pD.Value = row.WorkDate;
            pH.Value = row.Hours;
            pC.Value = row.Code;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
