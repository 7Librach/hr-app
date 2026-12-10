using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Табель учёта рабочего времени за месяц (сетка сотрудники × дни, коды Я/В/О/Б).</summary>
public sealed class FormTimesheet : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly ComboBox _cmbMonth = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly NumericUpDown _numYear = new() { Minimum = 2020, Maximum = 2035, Value = DateTime.Today.Year, Width = 75 };
    private readonly Label _lblNorm = new() { AutoSize = true, Font = UiStyle.BoldFont, Padding = new Padding(8, 6, 0, 0) };
    private readonly Button _btnFill = UiStyle.CreateButton("Заполнить", 105);
    private readonly Button _btnSave = UiStyle.CreateButton("Сохранить", 110, primary: true);
    private List<Employee> _employees = [];
    private int _daysInMonth;

    private static readonly string[] Months =
    [
        "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь",
        "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь"
    ];

    public FormTimesheet(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Табель учёта рабочего времени", 1180, 640);

        _cmbMonth.Items.AddRange(Months);
        _cmbMonth.SelectedIndex = DateTime.Today.Month - 1;

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Месяц:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_cmbMonth);
        top.Controls.Add(new Label { Text = "Год:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_numYear);
        top.Controls.Add(_btnFill);
        top.Controls.Add(_btnSave);
        top.Controls.Add(_lblNorm);

        bool canEdit = _ctx.Auth.CanEditHr;
        _btnFill.Visible = canEdit;
        _btnSave.Visible = canEdit;

        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.ReadOnly = !canEdit;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;

        _cmbMonth.SelectedIndexChanged += (_, _) => LoadGrid();
        _numYear.ValueChanged += (_, _) => LoadGrid();
        _btnFill.Click += OnFillDefaults;
        _btnSave.Click += OnSave;
        _grid.CellEndEdit += (_, e) => { if (e.RowIndex >= 0) RecalcRow(e.RowIndex); };

        Controls.Add(_grid);
        Controls.Add(top);
        LoadGrid();
    }

    private void LoadGrid()
    {
        int year = (int)_numYear.Value;
        int month = _cmbMonth.SelectedIndex + 1;
        _daysInMonth = DateTime.DaysInMonth(year, month);
        _employees = _ctx.Employees.GetAll(status: "Работает");

        int workDaysNorm = 0;
        for (int d = 1; d <= _daysInMonth; d++)
        {
            var dow = new DateTime(year, month, d).DayOfWeek;
            if (dow is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) workDaysNorm++;
        }
        _lblNorm.Text = $"Норма месяца: {workDaysNorm} раб. дн. / {workDaysNorm * 8} ч. | Коды: Я (8ч), В, О, Б";

        var saved = _ctx.Timesheets.GetMonth(year, month)
            .ToDictionary(r => (r.EmployeeId, r.WorkDate), r => r);

        _grid.Columns.Clear();
        _grid.Rows.Clear();

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Emp", HeaderText = "Сотрудник", Width = 185, ReadOnly = true, Frozen = true
        });

        for (int d = 1; d <= _daysInMonth; d++)
        {
            var dt = new DateTime(year, month, d);
            bool wknd = dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var col = new DataGridViewTextBoxColumn
            {
                Name = $"D{d}",
                HeaderText = d.ToString(),
                Width = 28,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            };
            if (wknd) col.DefaultCellStyle.BackColor = Color.FromArgb(245, 240, 240);
            _grid.Columns.Add(col);
        }

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Days", HeaderText = "Явок", Width = 52, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Hours", HeaderText = "Часы", Width = 56, ReadOnly = true });

        foreach (var emp in _employees)
        {
            int idx = _grid.Rows.Add();
            var row = _grid.Rows[idx];
            row.Tag = emp.Id;
            row.Cells[0].Value = emp.FullName;

            for (int d = 1; d <= _daysInMonth; d++)
            {
                string key = $"{year:0000}-{month:00}-{d:00}";
                if (saved.TryGetValue((emp.Id, key), out var cell))
                    row.Cells[d].Value = cell.Code;
                else
                    row.Cells[d].Value = "";
            }
            RecalcRow(idx);
        }
    }

    private void RecalcRow(int rowIndex)
    {
        var row = _grid.Rows[rowIndex];
        int workDays = 0;
        decimal hours = 0m;
        for (int d = 1; d <= _daysInMonth; d++)
        {
            string code = (row.Cells[d].Value?.ToString() ?? "").Trim().ToUpperInvariant();
            row.Cells[d].Value = code;
            if (code == "Я")
            {
                workDays++;
                hours += 8m;
            }
        }
        row.Cells["Days"].Value = workDays;
        row.Cells["Hours"].Value = hours.ToString("0.#");
    }

    private void OnFillDefaults(object? sender, EventArgs e)
    {
        int year = (int)_numYear.Value;
        int month = _cmbMonth.SelectedIndex + 1;
        for (int r = 0; r < _grid.Rows.Count; r++)
        {
            for (int d = 1; d <= _daysInMonth; d++)
            {
                var dow = new DateTime(year, month, d).DayOfWeek;
                _grid.Rows[r].Cells[d].Value = dow is DayOfWeek.Saturday or DayOfWeek.Sunday ? "В" : "Я";
            }
            RecalcRow(r);
        }
    }

    private void OnSave(object? sender, EventArgs e)
    {
        int year = (int)_numYear.Value;
        int month = _cmbMonth.SelectedIndex + 1;
        var batch = new List<TimesheetRow>();

        for (int r = 0; r < _grid.Rows.Count; r++)
        {
            if (_grid.Rows[r].Tag is not int empId) continue;
            for (int d = 1; d <= _daysInMonth; d++)
            {
                string code = (_grid.Rows[r].Cells[d].Value?.ToString() ?? "").Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(code)) continue;
                if (code is not ("Я" or "В" or "О" or "Б"))
                {
                    MessageBox.Show($"Недопустимый код «{code}» в строке {r + 1}, день {d}. Допустимы: Я, В, О, Б.",
                        "Ошибка табеля", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                batch.Add(new TimesheetRow
                {
                    EmployeeId = empId,
                    WorkDate = $"{year:0000}-{month:00}-{d:00}",
                    Code = code,
                    Hours = code == "Я" ? 8m : 0m
                });
            }
        }

        _ctx.Timesheets.SaveBatch(batch);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "SAVE_TIMESHEET", "timesheet", year * 100 + month);
        MessageBox.Show($"Табель за {month:00}.{year} успешно сохранён ({batch.Count} записей).",
            "Сохранено", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
