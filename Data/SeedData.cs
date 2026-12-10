using HrApp.Models;
using HrApp.Services;
using Microsoft.Data.Sqlite;

namespace HrApp.Data;

/// <summary>Начальное заполнение БД демонстрационными данными при первом запуске.</summary>
internal static class SeedData
{
    public static void EnsureSeeded(SqliteConnection conn)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM roles";
        if (Convert.ToInt64(check.ExecuteScalar()) > 0)
            return;

        using var tx = conn.BeginTransaction();

        // 1. Роли
        var roleAdmin = InsertRole(conn, tx, RoleNames.Admin);
        var roleHr = InsertRole(conn, tx, RoleNames.HrInspector);
        var roleMgr = InsertRole(conn, tx, RoleNames.Manager);

        // 2. Отделы (6 шт., 2 уровня иерархии)
        var dDir = InsertDept(conn, tx, "Дирекция", null);
        var dHr = InsertDept(conn, tx, "Отдел кадров", dDir);
        var dAcc = InsertDept(conn, tx, "Бухгалтерия", dDir);
        var dIt = InsertDept(conn, tx, "Отдел информационных технологий", dDir);
        var dProd = InsertDept(conn, tx, "Производственный отдел", dDir);
        var dSales = InsertDept(conn, tx, "Отдел продаж и логистики", dDir);

        // 3. Должности (12 шт.)
        var pGenDir = InsertPos(conn, tx, "Генеральный директор", "Руководители", 180000, 260000);
        var pHeadDept = InsertPos(conn, tx, "Начальник отдела", "Руководители", 110000, 160000);
        var pHrLead = InsertPos(conn, tx, "Ведущий инспектор по кадрам", "Специалисты", 70000, 95000);
        var pHrSpec = InsertPos(conn, tx, "Инспектор по кадрам", "Специалисты", 55000, 75000);
        var pChiefAcc = InsertPos(conn, tx, "Главный бухгалтер", "Руководители", 120000, 170000);
        var pAccountant = InsertPos(conn, tx, "Бухгалтер", "Специалисты", 60000, 85000);
        var pLeadDev = InsertPos(conn, tx, "Ведущий инженер-программист", "Специалисты", 130000, 190000);
        var pSysAdmin = InsertPos(conn, tx, "Системный администратор", "Специалисты", 80000, 115000);
        var pEngineer = InsertPos(conn, tx, "Инженер-технолог", "Специалисты", 75000, 105000);
        var pMaster = InsertPos(conn, tx, "Мастер участка", "Специалисты", 70000, 95000);
        var pOperator = InsertPos(conn, tx, "Оператор линии", "Рабочие", 50000, 72000);
        var pSalesMgr = InsertPos(conn, tx, "Менеджер по продажам", "Служащие", 65000, 110000);

        // 4. Сотрудники (26 шт., тестовые реквизиты из нулей/последовательностей)
        var rawEmployees = new (string L, string F, string M, string Birth, string Hire, int D, int P, string Status, string? Fire)[]
        {
            ("Соколов", "Андрей", "Викторович", "1978-04-12", "2018-02-01", dDir, pGenDir, "Работает", null),
            ("Морозова", "Елена", "Сергеевна", "1983-09-25", "2019-03-11", dHr, pHeadDept, "Работает", null),
            ("Волкова", "Ольга", "Николаевна", "1989-11-04", "2020-06-15", dHr, pHrLead, "Работает", null),
            ("Кузнецова", "Татьяна", "Игоревна", "1995-02-18", "2022-09-01", dHr, pHrSpec, "Работает", null),
            ("Петрова", "Наталья", "Алексеевна", "1980-07-08", "2018-05-14", dAcc, pChiefAcc, "Работает", null),
            ("Смирнова", "Марина", "Дмитриевна", "1990-03-22", "2021-01-18", dAcc, pAccountant, "Работает", null),
            ("Фёдорова", "Ирина", "Владимировна", "1992-12-09", "2022-04-04", dAcc, pAccountant, "Работает", null),
            ("Васильев", "Дмитрий", "Александрович", "1985-06-30", "2019-08-05", dIt, pHeadDept, "Работает", null),
            ("Новиков", "Сергей", "Павлович", "1991-01-15", "2020-10-12", dIt, pLeadDev, "Работает", null),
            ("Козлов", "Артём", "Евгеньевич", "1994-08-19", "2021-07-01", dIt, pLeadDev, "Работает", null),
            ("Лебедев", "Максим", "Олегович", "1993-05-03", "2021-11-15", dIt, pSysAdmin, "Работает", null),
            ("Егоров", "Кирилл", "Андреевич", "1997-10-27", "2023-03-20", dIt, pSysAdmin, "Работает", null),
            ("Орлов", "Виктор", "Геннадьевич", "1979-02-11", "2018-04-02", dProd, pHeadDept, "Работает", null),
            ("Павлов", "Николай", "Иванович", "1984-11-28", "2019-09-09", dProd, pEngineer, "Работает", null),
            ("Семёнов", "Роман", "Валерьевич", "1988-03-14", "2020-02-10", dProd, pEngineer, "Работает", null),
            ("Голубев", "Илья", "Сергеевич", "1987-07-17", "2020-08-24", dProd, pMaster, "Работает", null),
            ("Виноградов", "Алексей", "Петрович", "1990-09-06", "2021-05-17", dProd, pMaster, "Работает", null),
            ("Богданов", "Денис", "Михайлович", "1996-01-23", "2022-02-14", dProd, pOperator, "Работает", null),
            ("Воробьёв", "Антон", "Юрьевич", "1998-06-12", "2023-01-16", dProd, pOperator, "Работает", null),
            ("Зайцев", "Егор", "Константинович", "1999-04-05", "2024-02-05", dProd, pOperator, "Работает", null),
            ("Соловьёва", "Анна", "Викторовна", "1986-12-20", "2019-11-01", dSales, pHeadDept, "Работает", null),
            ("Михайлова", "Екатерина", "Романовна", "1993-08-08", "2021-06-07", dSales, pSalesMgr, "Работает", null),
            ("Белова", "Дарья", "Алексеевна", "1995-05-29", "2022-10-10", dSales, pSalesMgr, "Работает", null),
            ("Комаров", "Павел", "Владиславович", "1992-07-14", "2023-05-15", dSales, pSalesMgr, "Работает", null),
            ("Киселёв", "Владислав", "Игоревич", "1994-03-01", "2024-06-03", dSales, pSalesMgr, "Работает", null),
            ("Тарасов", "Олег", "Николаевич", "1989-10-10", "2021-03-01", dProd, pOperator, "Уволен", "2025-11-28")
        };

        var empIds = new List<int>(rawEmployees.Length);
        for (int i = 0; i < rawEmployees.Length; i++)
        {
            var e = rawEmployees[i];
            int n = i + 1;
            string passport = $"0000 {n:000000}";
            string inn = $"00000000{n:0000}";
            string snils = $"000-000-{n:000} 00";
            string phone = $"+7 (900) 000-{n:00}-{n:00}";
            string email = $"emp{n:00}@demo.local";
            string address = $"г. Краснодар, ул. Тестовая, д. {n}";
            empIds.Add(InsertEmp(conn, tx, e.L, e.F, e.M, e.Birth, passport, inn, snils,
                address, phone, email, e.Hire, e.Fire, e.D, e.P, e.Status));
        }

        // 5. Пользователи (демо-учётки, пароли хранятся только в виде PBKDF2-хеша)
        var uAdmin = InsertUser(conn, tx, "admin", "Admin#2026", roleAdmin, empIds[7]);
        var uKadr = InsertUser(conn, tx, "kadr", "Kadr#2026", roleHr, empIds[2]);
        InsertUser(conn, tx, "boss", "Boss#2026", roleMgr, empIds[0]);

        // 6. Штатное расписание
        string effDate = $"{DateTime.Today.Year}-01-01";
        var staffingRows = new (int D, int P, decimal Units, decimal Salary)[]
        {
            (dDir, pGenDir, 1.0m, 220000m),
            (dHr, pHeadDept, 1.0m, 125000m),
            (dHr, pHrLead, 1.0m, 85000m),
            (dHr, pHrSpec, 2.0m, 65000m),
            (dAcc, pChiefAcc, 1.0m, 145000m),
            (dAcc, pAccountant, 3.0m, 75000m),
            (dIt, pHeadDept, 1.0m, 150000m),
            (dIt, pLeadDev, 3.0m, 165000m),
            (dIt, pSysAdmin, 2.0m, 95000m),
            (dProd, pHeadDept, 1.0m, 140000m),
            (dProd, pEngineer, 2.0m, 90000m),
            (dProd, pMaster, 2.0m, 82000m),
            (dProd, pOperator, 5.0m, 62000m),
            (dSales, pHeadDept, 1.0m, 135000m),
            (dSales, pSalesMgr, 5.0m, 85000m)
        };
        foreach (var s in staffingRows)
            InsertStaffing(conn, tx, s.D, s.P, s.Units, s.Salary, effDate);

        // 7. Приказы (6 шт.)
        int y = DateTime.Today.Year;
        InsertOrder(conn, tx, "hire", $"001-к/{y}", $"{y}-01-15", empIds[19], "Приём на постоянную работу", "Трудовой договор № 20", uKadr);
        InsertOrder(conn, tx, "hire", $"002-к/{y}", $"{y}-02-03", empIds[24], "Приём на постоянную работу", "Трудовой договор № 25", uKadr);
        InsertOrder(conn, tx, "transfer", $"003-к/{y}", $"{y}-03-10", empIds[9], "Повышение по должности", "Доп. соглашение № 4", uKadr);
        var oVac1 = InsertOrder(conn, tx, "vacation", $"004-к/{y}", $"{y}-04-20", empIds[2], "Ежегодный оплачиваемый отпуск", "График отпусков", uKadr);
        var oVac2 = InsertOrder(conn, tx, "vacation", $"005-к/{y}", $"{y}-06-01", empIds[8], "Ежегодный оплачиваемый отпуск", "График отпусков", uKadr);
        InsertOrder(conn, tx, "fire", $"006-к/{y - 1}", $"{y - 1}-11-28", empIds[25], "По собственному желанию (п. 3 ч. 1 ст. 77 ТК РФ)", "Заявление сотрудника", uKadr);

        // 8. График отпусков (7 шт. на текущий год)
        InsertVacation(conn, tx, empIds[2], $"{y}-05-04", $"{y}-05-17", 14, "Ежегодный основной", oVac1);
        InsertVacation(conn, tx, empIds[8], $"{y}-06-15", $"{y}-06-28", 14, "Ежегодный основной", oVac2);
        InsertVacation(conn, tx, empIds[5], $"{y}-07-06", $"{y}-07-19", 14, "Ежегодный основной", null);
        InsertVacation(conn, tx, empIds[13], $"{y}-07-20", $"{y}-08-02", 14, "Ежегодный основной", null);
        InsertVacation(conn, tx, empIds[21], $"{y}-08-03", $"{y}-08-16", 14, "Ежегодный основной", null);
        InsertVacation(conn, tx, empIds[10], $"{y}-09-07", $"{y}-09-20", 14, "Ежегодный основной", null);
        InsertVacation(conn, tx, empIds[2], $"{y}-10-05", $"{y}-10-18", 14, "Ежегодный основной", null);

        // 9. Табель за текущий месяц по работающим сотрудникам
        var firstDay = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(firstDay.Year, firstDay.Month);
        for (int i = 0; i < empIds.Count - 1; i++)
        {
            int empId = empIds[i];
            for (int d = 1; d <= daysInMonth; d++)
            {
                var dt = new DateTime(firstDay.Year, firstDay.Month, d);
                bool weekend = dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                string code = weekend ? "В" : "Я";
                decimal hours = weekend ? 0m : 8m;

                // Для наглядности пометим отпуск и больничный у двух сотрудников
                if (i == 3 && d is >= 8 and <= 12 && !weekend) { code = "О"; hours = 0m; }
                if (i == 11 && d is >= 14 and <= 16 && !weekend) { code = "Б"; hours = 0m; }

                InsertTimesheet(conn, tx, empId, dt.ToString("yyyy-MM-dd"), hours, code);
            }
        }

        // 10. Начальные записи аудита
        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        InsertAudit(conn, tx, uAdmin, "INIT_DB", "system", null, now);
        InsertAudit(conn, tx, uKadr, "CREATE_ORDER", "orders", 1, now);

        tx.Commit();
    }

    private static int InsertRole(SqliteConnection c, SqliteTransaction tx, string name)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO roles(name) VALUES($n); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$n", name);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertDept(SqliteConnection c, SqliteTransaction tx, string name, int? parentId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO departments(name, parent_id) VALUES($n, $p); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$p", parentId.HasValue ? parentId.Value : DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertPos(SqliteConnection c, SqliteTransaction tx, string name, string cat, decimal min, decimal max)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO positions(name, category, salary_min, salary_max) VALUES($n, $c, $min, $max); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$c", cat);
        cmd.Parameters.AddWithValue("$min", min);
        cmd.Parameters.AddWithValue("$max", max);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertEmp(SqliteConnection c, SqliteTransaction tx,
        string l, string f, string m, string birth, string pass, string inn, string snils,
        string addr, string phone, string email, string hire, string? fire, int deptId, int posId, string status)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO employees(last_name, first_name, middle_name, birth_date, passport, inn, snils,
                address, phone, email, hire_date, fire_date, department_id, position_id, status)
            VALUES($l, $f, $m, $b, $p, $inn, $sn, $a, $ph, $em, $h, $fr, $d, $pos, $st);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$l", l);
        cmd.Parameters.AddWithValue("$f", f);
        cmd.Parameters.AddWithValue("$m", m);
        cmd.Parameters.AddWithValue("$b", birth);
        cmd.Parameters.AddWithValue("$p", pass);
        cmd.Parameters.AddWithValue("$inn", inn);
        cmd.Parameters.AddWithValue("$sn", snils);
        cmd.Parameters.AddWithValue("$a", addr);
        cmd.Parameters.AddWithValue("$ph", phone);
        cmd.Parameters.AddWithValue("$em", email);
        cmd.Parameters.AddWithValue("$h", hire);
        cmd.Parameters.AddWithValue("$fr", (object?)fire ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$d", deptId);
        cmd.Parameters.AddWithValue("$pos", posId);
        cmd.Parameters.AddWithValue("$st", status);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertUser(SqliteConnection c, SqliteTransaction tx, string login, string password, int roleId, int? empId)
    {
        var (hash, salt, iter) = PasswordHasher.HashPassword(password);
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO users(login, password_hash, salt, iterations, role_id, employee_id, is_active)
            VALUES($l, $h, $s, $i, $r, $e, 1);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$l", login);
        cmd.Parameters.AddWithValue("$h", hash);
        cmd.Parameters.AddWithValue("$s", salt);
        cmd.Parameters.AddWithValue("$i", iter);
        cmd.Parameters.AddWithValue("$r", roleId);
        cmd.Parameters.AddWithValue("$e", empId.HasValue ? empId.Value : DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void InsertStaffing(SqliteConnection c, SqliteTransaction tx, int d, int p, decimal units, decimal salary, string eff)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO staffing(department_id, position_id, units, salary, effective_from) VALUES($d, $p, $u, $s, $e);";
        cmd.Parameters.AddWithValue("$d", d);
        cmd.Parameters.AddWithValue("$p", p);
        cmd.Parameters.AddWithValue("$u", units);
        cmd.Parameters.AddWithValue("$s", salary);
        cmd.Parameters.AddWithValue("$e", eff);
        cmd.ExecuteNonQuery();
    }

    private static int InsertOrder(SqliteConnection c, SqliteTransaction tx,
        string type, string num, string date, int empId, string reason, string baseDoc, int userId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO orders(order_type, number, order_date, employee_id, reason, base_document, created_by)
            VALUES($t, $n, $d, $e, $r, $b, $u);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$t", type);
        cmd.Parameters.AddWithValue("$n", num);
        cmd.Parameters.AddWithValue("$d", date);
        cmd.Parameters.AddWithValue("$e", empId);
        cmd.Parameters.AddWithValue("$r", reason);
        cmd.Parameters.AddWithValue("$b", baseDoc);
        cmd.Parameters.AddWithValue("$u", userId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void InsertVacation(SqliteConnection c, SqliteTransaction tx,
        int empId, string from, string to, int days, string kind, int? orderId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO vacations(employee_id, date_from, date_to, days, kind, order_id)
            VALUES($e, $f, $t, $d, $k, $o);
            """;
        cmd.Parameters.AddWithValue("$e", empId);
        cmd.Parameters.AddWithValue("$f", from);
        cmd.Parameters.AddWithValue("$t", to);
        cmd.Parameters.AddWithValue("$d", days);
        cmd.Parameters.AddWithValue("$k", kind);
        cmd.Parameters.AddWithValue("$o", orderId.HasValue ? orderId.Value : DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private static void InsertTimesheet(SqliteConnection c, SqliteTransaction tx, int empId, string date, decimal hours, string code)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO timesheet(employee_id, work_date, hours, code) VALUES($e, $d, $h, $c);";
        cmd.Parameters.AddWithValue("$e", empId);
        cmd.Parameters.AddWithValue("$d", date);
        cmd.Parameters.AddWithValue("$h", hours);
        cmd.Parameters.AddWithValue("$c", code);
        cmd.ExecuteNonQuery();
    }

    private static void InsertAudit(SqliteConnection c, SqliteTransaction tx, int userId, string action, string entity, int? entityId, string ts)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO audit_log(user_id, action, entity, entity_id, ts) VALUES($u, $a, $e, $id, $ts);";
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$a", action);
        cmd.Parameters.AddWithValue("$e", entity);
        cmd.Parameters.AddWithValue("$id", entityId.HasValue ? entityId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$ts", ts);
        cmd.ExecuteNonQuery();
    }
}
