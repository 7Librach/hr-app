using System.Drawing.Imaging;
using System.Text;
using HrApp.Forms;
using HrApp.Models;
using HrApp.Services;
using Microsoft.Data.Sqlite;

namespace HrApp;

/// <summary>Точка входа: обычный GUI-режим, консольное самотестирование (--selftest) и снятие скриншотов (--screenshots).</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0].Equals("--selftest", StringComparison.OrdinalIgnoreCase))
            return RunSelfTest();

        if (args.Length >= 2 && args[0].Equals("--screenshots", StringComparison.OrdinalIgnoreCase))
            return RunScreenshots(args[1]);

        ApplicationConfiguration.Initialize();
        var ctx = new AppContextServices();

        using var login = new FormLogin(ctx.Auth);
        if (login.ShowDialog() != DialogResult.OK || ctx.Auth.CurrentUser is null)
            return 0;

        Application.Run(new FormMain(ctx));
        return 0;
    }

    private static int RunSelfTest()
    {
        Console.OutputEncoding = Encoding.UTF8;
        string tempDb = Path.Combine(Path.GetTempPath(), $"hr_selftest_{Guid.NewGuid():N}.db");
        int failed = 0;

        void Check(string name, Func<bool> test)
        {
            try
            {
                bool ok = test();
                Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {name}");
                if (!ok) failed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FAIL] {name}: {ex.Message}");
                failed++;
            }
        }

        try
        {
            // 1. Хеширование PBKDF2 и проверка FixedTimeEquals
            Check("PBKDF2 хеширование и проверка пароля", () =>
            {
                var (hash, salt, iter) = PasswordHasher.HashPassword("Test#12345");
                return iter == PasswordHasher.DefaultIterations
                       && PasswordHasher.Verify("Test#12345", hash, salt, iter)
                       && !PasswordHasher.Verify("Wrong#12345", hash, salt, iter);
            });

            var ctx = new AppContextServices(tempDb);

            // 2. Проверка сида
            Check("Инициализация БД и сид демо-данных", () =>
                ctx.Departments.GetAll().Count == 6
                && ctx.Positions.GetAll().Count == 12
                && ctx.Employees.GetAll().Count >= 25
                && ctx.Orders.GetAll().Count >= 4
                && ctx.Vacations.GetAll().Count >= 5);

            // 3. Авторизация и роли
            Check("Аутентификация (admin / kadr / boss и отказ при неверном пароле)", () =>
            {
                var rBad = ctx.Auth.Login("admin", "WrongPassword");
                var rBoss = ctx.Auth.Login("boss", "Boss#2026");
                bool bossReadOnly = rBoss.Success && !ctx.Auth.CanEditHr && !ctx.Auth.IsAdmin;
                var rKadr = ctx.Auth.Login("kadr", "Kadr#2026");
                bool kadrCanEdit = rKadr.Success && ctx.Auth.CanEditHr && !ctx.Auth.IsAdmin;
                var rAdmin = ctx.Auth.Login("admin", "Admin#2026");
                bool adminFull = rAdmin.Success && ctx.Auth.IsAdmin && ctx.Auth.CanEditHr;
                return !rBad.Success && bossReadOnly && kadrCanEdit && adminFull;
            });

            // 4. Жизненный цикл: приём -> перевод -> увольнение + аудит
            int createdEmpId = 0;
            Check("Кадровый цикл: приём -> перевод -> увольнение в транзакциях", () =>
            {
                var depts = ctx.Departments.GetAll();
                var poses = ctx.Positions.GetAll();
                int uid = ctx.Auth.CurrentUser!.Id;
                int auditBefore = ctx.Audit.GetEntries().Count;

                var emp = new Employee
                {
                    LastName = "Тестов", FirstName = "Иван", MiddleName = "Сергеевич",
                    BirthDate = "1992-05-10", Passport = "0000 999999",
                    Inn = "000000009999", Snils = "000-000-999 00",
                    Address = "г. Тест", Phone = "+7 (900) 000-99-99", Email = "test@demo.local"
                };
                ctx.Orders.CreateHireOrder(emp, null, depts[1].Id, poses[2].Id, "2026-04-01", "Приём по ТД", "ТД №99", uid);
                var hired = ctx.Employees.GetAll("Тестов").FirstOrDefault();
                if (hired is null || hired.Status != "Работает") return false;
                createdEmpId = hired.Id;

                ctx.Orders.CreateTransferOrder(createdEmpId, depts[2].Id, poses[3].Id, "2026-05-01", "Перевод", "Доп. согл.", uid);
                var transferred = ctx.Employees.GetById(createdEmpId);
                if (transferred is null || transferred.DepartmentId != depts[2].Id || transferred.PositionId != poses[3].Id) return false;

                ctx.Orders.CreateFireOrder(createdEmpId, "2026-06-01", "По собственному желанию", "Заявление", uid);
                var fired = ctx.Employees.GetById(createdEmpId);
                int auditAfter = ctx.Audit.GetEntries().Count;
                return fired is not null && fired.Status == "Уволен" && fired.FireDate == "2026-06-01" && auditAfter >= auditBefore + 3;
            });

            // 5. Проверка графика отпусков (пересечение и лимит 28 дней)
            Check("Контроль отпусков: запрет пересечений и лимит 28 дней", () =>
            {
                var activeEmp = ctx.Employees.GetAll(status: "Работает").First(e => ctx.Vacations.GetUsedDays(e.Id, 2027) == 0);
                ctx.Vacations.Add(new Vacation { EmployeeId = activeEmp.Id, DateFrom = "2027-06-01", DateTo = "2027-06-20", Kind = "Ежегодный основной" });

                bool overlapBlocked = false;
                try
                {
                    ctx.Vacations.Add(new Vacation { EmployeeId = activeEmp.Id, DateFrom = "2027-06-15", DateTo = "2027-06-22", Kind = "Ежегодный основной" });
                }
                catch (InvalidOperationException) { overlapBlocked = true; }

                bool limitBlocked = false;
                try
                {
                    ctx.Vacations.Add(new Vacation { EmployeeId = activeEmp.Id, DateFrom = "2027-08-01", DateTo = "2027-08-14", Kind = "Ежегодный основной" });
                }
                catch (InvalidOperationException) { limitBlocked = true; }

                return overlapBlocked && limitBlocked;
            });

            // 6. Проверка ограничений внешних ключей (FK)
            Check("Ограничения целостности FK (RESTRICT при удалении отдела и несуществующий FK)", () =>
            {
                bool restrictDelete = false;
                try
                {
                    ctx.Departments.Delete(ctx.Departments.GetAll()[0].Id);
                }
                catch (SqliteException) { restrictDelete = true; }

                bool invalidFkRejected = false;
                try
                {
                    using var conn = ctx.Db.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "INSERT INTO orders(order_type,number,order_date,employee_id,reason,base_document,created_by) VALUES('hire','BAD/2026','2026-01-01',999999,'','',1)";
                    cmd.ExecuteNonQuery();
                }
                catch (SqliteException) { invalidFkRejected = true; }

                return restrictDelete && invalidFkRejected;
            });

            // 7. Отчёты и экспорт HTML / CSV
            Check("Формирование 5 отчётов и экспорт в HTML/CSV", () =>
            {
                var r1 = ctx.Reports.BuildEmployeesReport();
                var r2 = ctx.Reports.BuildStaffingReport();
                var r3 = ctx.Reports.BuildVacationsReport(DateTime.Today.Year);
                var r4 = ctx.Reports.BuildTimesheetReport(DateTime.Today.Year, DateTime.Today.Month);
                var r5 = ctx.Reports.BuildMovementReport("2025-01-01", "2027-12-31");
                string html = Path.Combine(Path.GetTempPath(), $"hr_rep_{Guid.NewGuid():N}.html");
                string csv = Path.Combine(Path.GetTempPath(), $"hr_rep_{Guid.NewGuid():N}.csv");
                ctx.Reports.ExportHtml(r2, html);
                ctx.Reports.ExportCsv(r1, csv);
                bool ok = r1.Rows.Count > 0 && r2.Rows.Count > 0 && r3.Rows.Count > 0 && r4.Rows.Count > 0 && r5.Rows.Count > 0
                          && File.Exists(html) && new FileInfo(html).Length > 100
                          && File.Exists(csv) && new FileInfo(csv).Length > 100;
                File.Delete(html);
                File.Delete(csv);
                return ok;
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }

        Console.WriteLine(failed == 0 ? "SELFTEST RESULT: ALL PASS" : $"SELFTEST RESULT: {failed} FAILED");
        return failed == 0 ? 0 : 1;
    }

    private static int RunScreenshots(string outputDir)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Directory.CreateDirectory(outputDir);

        // Фиксированное имя файла БД во временном каталоге: строка состояния главного окна
        // показывает «БД: hr.db | дата», а не случайное имя с GUID.
        string shotDbDir = Path.Combine(Path.GetTempPath(), "hr_shots_db");
        Directory.CreateDirectory(shotDbDir);
        string tempDb = Path.Combine(shotDbDir, "hr.db");
        foreach (string stale in Directory.GetFiles(shotDbDir, "hr.db*"))
            File.Delete(stale);

        try
        {
            ApplicationConfiguration.Initialize();
            var ctx = new AppContextServices(tempDb);
            var loginResult = ctx.Auth.Login("admin", "Admin#2026");
            if (!loginResult.Success)
            {
                Console.WriteLine($"[FAIL] Авторизация для скриншотов: {loginResult.Error}");
                return 1;
            }

            var firstEmp = ctx.Employees.GetAll().First();
            var factories = new (string FileName, Func<Form> Create)[]
            {
                ("01_FormLogin.png", () => new FormLogin(ctx.Auth)),
                ("02_FormMain.png", () => new FormMain(ctx)),
                ("03_FormEmployees.png", () => new FormEmployees(ctx)),
                ("04_FormEmployeeEdit.png", () => new FormEmployeeEdit(ctx, firstEmp)),
                ("05_FormDepartments.png", () => new FormDepartments(ctx)),
                ("06_FormPositions.png", () => new FormPositions(ctx)),
                ("07_FormStaffing.png", () => new FormStaffing(ctx)),
                ("08_FormOrders.png", () => new FormOrders(ctx)),
                ("09_FormVacations.png", () => new FormVacations(ctx)),
                ("10_FormTimesheet.png", () => new FormTimesheet(ctx)),
                ("11_FormReports.png", () => new FormReports(ctx)),
                ("12_FormUsers.png", () => new FormUsers(ctx)),
                ("13_FormAudit.png", () => new FormAudit(ctx))
            };

            foreach (var (fileName, create) in factories)
            {
                using var form = create();
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(40, 40);
                form.Show();
                form.PerformLayout();
                form.Refresh();
                Application.DoEvents();

                // Снимаем фокус и выделение текста: выделенная строка на снимке 100 % читается
                // как «белова» строчными, хотя в данных фамилия с заглавной буквы.
                form.ActiveControl = null;
                ClearTextSelection(form);
                form.Refresh();
                Application.DoEvents();

                using var bmp = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                string path = Path.Combine(outputDir, fileName);
                bmp.Save(path, ImageFormat.Png);
                form.Close();
                Console.WriteLine($"[SHOT] {fileName} ({bmp.Width}x{bmp.Height})");
            }
            return 0;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string stale in Directory.GetFiles(shotDbDir, "hr.db*"))
                File.Delete(stale);
        }
    }

    /// <summary>Убирает выделение текста во всех полях, чтобы на снимке не оставался подсвеченный фрагмент.</summary>
    private static void ClearTextSelection(Control root)
    {
        foreach (Control child in root.Controls)
        {
            if (child is TextBoxBase textBox)
                textBox.SelectionLength = 0;
            if (child.HasChildren)
                ClearTextSelection(child);
        }
    }
}
