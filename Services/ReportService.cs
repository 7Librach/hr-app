using System.Net;
using System.Text;
using HrApp.Data;

namespace HrApp.Services;

/// <summary>Табличное представление сформированного кадрового отчёта.</summary>
public sealed class ReportData
{
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string[] Columns { get; init; } = [];
    public List<string[]> Rows { get; init; } = [];
}

/// <summary>Сервис формирования кадровых отчётов и экспорта в HTML / CSV (UTF-8 BOM).</summary>
public sealed class ReportService(
    EmployeeRepository employees,
    StaffingRepository staffing,
    VacationRepository vacations,
    TimesheetRepository timesheets,
    OrderRepository orders)
{
    public ReportData BuildEmployeesReport()
    {
        var list = employees.GetAll();
        return new ReportData
        {
            Title = "Список сотрудников предприятия",
            Subtitle = $"Сформировано: {DateTime.Now:dd.MM.yyyy HH:mm} | Всего записей: {list.Count}",
            Columns = ["Таб. №", "ФИО", "Отдел", "Должность", "Дата приёма", "Телефон", "Статус"],
            Rows = list.Select(e => new[]
            {
                e.Id.ToString(), e.FullName, e.DepartmentName, e.PositionName,
                e.HireDate, e.Phone, e.Status
            }).ToList()
        };
    }

    public ReportData BuildStaffingReport()
    {
        var list = staffing.GetAll();
        decimal totalUnits = list.Sum(x => x.Units);
        decimal totalFund = list.Sum(x => x.Units * x.Salary);
        var rows = list.Select(s => new[]
        {
            s.DepartmentName, s.PositionName, s.Units.ToString("0.##"),
            s.Occupied.ToString(), s.Vacant.ToString("0.##"),
            s.Salary.ToString("N2"), (s.Units * s.Salary).ToString("N2"), s.EffectiveFrom
        }).ToList();
        rows.Add(["ИТОГО", "", totalUnits.ToString("0.##"), list.Sum(x => x.Occupied).ToString(),
            list.Sum(x => x.Vacant).ToString("0.##"), "", totalFund.ToString("N2"), ""]);

        return new ReportData
        {
            Title = "Штатное расписание (по форме № Т-3)",
            Subtitle = $"Сформировано: {DateTime.Now:dd.MM.yyyy} | Месячный ФОТ: {totalFund:N2} руб.",
            Columns = ["Подразделение", "Должность", "Ставок", "Занято", "Вакантно", "Оклад, руб.", "ФОТ, руб.", "Действует с"],
            Rows = rows
        };
    }

    public ReportData BuildVacationsReport(int year)
    {
        var list = vacations.GetAll(year);
        return new ReportData
        {
            Title = $"График отпусков на {year} год (по форме № Т-7)",
            Subtitle = $"Сформировано: {DateTime.Now:dd.MM.yyyy} | Записей: {list.Count}",
            Columns = ["Сотрудник", "Подразделение", "Вид отпуска", "Дата начала", "Дата окончания", "Дней", "Приказ"],
            Rows = list.Select(v => new[]
            {
                v.EmployeeName, v.DepartmentName, v.Kind, v.DateFrom, v.DateTo,
                v.Days.ToString(), v.OrderNumber ?? "—"
            }).ToList()
        };
    }

    public ReportData BuildTimesheetReport(int year, int month)
    {
        var emps = employees.GetAll(status: "Работает");
        var cells = timesheets.GetMonth(year, month)
            .GroupBy(t => t.EmployeeId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rows = new List<string[]>();
        foreach (var e in emps)
        {
            cells.TryGetValue(e.Id, out var list);
            list ??= [];
            int workDays = list.Count(x => x.Code == "Я");
            int vacDays = list.Count(x => x.Code == "О");
            int sickDays = list.Count(x => x.Code == "Б");
            decimal hours = list.Sum(x => x.Hours);
            rows.Add([e.Id.ToString(), e.FullName, e.DepartmentName, workDays.ToString(),
                vacDays.ToString(), sickDays.ToString(), hours.ToString("0.#")]);
        }

        return new ReportData
        {
            Title = $"Табель учёта рабочего времени за {month:00}.{year} (по форме № Т-13)",
            Subtitle = $"Сформировано: {DateTime.Now:dd.MM.yyyy} | Работающих сотрудников: {emps.Count}",
            Columns = ["Таб. №", "ФИО", "Подразделение", "Явок (Я)", "Отпуск (О)", "Больничный (Б)", "Отработано часов"],
            Rows = rows
        };
    }

    public ReportData BuildMovementReport(string dateFrom, string dateTo)
    {
        var list = orders.GetAll(null, dateFrom, dateTo);
        int hired = list.Count(o => o.OrderType == "hire");
        int transferred = list.Count(o => o.OrderType == "transfer");
        int fired = list.Count(o => o.OrderType == "fire");

        return new ReportData
        {
            Title = $"Движение кадров за период с {dateFrom} по {dateTo}",
            Subtitle = $"Принято: {hired} | Переведено: {transferred} | Уволено: {fired} | Всего приказов: {list.Count}",
            Columns = ["№ приказа", "Дата", "Тип", "Сотрудник", "Основание", "Документ", "Оформил"],
            Rows = list.Select(o => new[]
            {
                o.Number, o.OrderDate, o.TypeRu, o.EmployeeName, o.Reason, o.BaseDocument, o.CreatedByLogin
            }).ToList()
        };
    }

    public string ExportHtml(ReportData data, string filePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang=\"ru\"><head><meta charset=\"utf-8\">");
        sb.AppendLine($"<title>{WebUtility.HtmlEncode(data.Title)}</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#222}" +
                      "h1{font-size:18px;margin:0 0 4px}p{color:#555;margin:0 0 14px;font-size:13px}" +
                      "table{border-collapse:collapse;width:100%;font-size:13px}" +
                      "th,td{border:1px solid #bbb;padding:6px 8px;text-align:left}" +
                      "th{background:#e9eff6}</style></head><body>");
        sb.AppendLine($"<h1>{WebUtility.HtmlEncode(data.Title)}</h1>");
        sb.AppendLine($"<p>{WebUtility.HtmlEncode(data.Subtitle)}</p>");
        sb.AppendLine("<table><thead><tr>");
        foreach (var col in data.Columns)
            sb.Append($"<th>{WebUtility.HtmlEncode(col)}</th>");
        sb.AppendLine("</tr></thead><tbody>");
        foreach (var row in data.Rows)
        {
            sb.Append("<tr>");
            foreach (var cell in row)
                sb.Append($"<td>{WebUtility.HtmlEncode(cell)}</td>");
            sb.AppendLine("</tr>");
        }
        sb.AppendLine("</tbody></table></body></html>");
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        return filePath;
    }

    public string ExportCsv(ReportData data, string filePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", data.Columns.Select(EscapeCsv)));
        foreach (var row in data.Rows)
            sb.AppendLine(string.Join(";", row.Select(EscapeCsv)));
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        return filePath;
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
