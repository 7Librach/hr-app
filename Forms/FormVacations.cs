using HrApp.Data;
using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>График отпусков с контролем пересечений дат и остатка нормы 28 дней (ст. 114 ТК РФ).</summary>
public sealed class FormVacations : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly NumericUpDown _numYear = new() { Minimum = 2020, Maximum = 2035, Value = DateTime.Today.Year, Width = 75 };
    private readonly ComboBox _cmbEmployee = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 105 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 105 };
    private readonly ComboBox _cmbKind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 };
    private readonly Label _lblBalance = new() { AutoSize = true, Font = UiStyle.BoldFont, ForeColor = UiStyle.AccentColor, Padding = new Padding(6, 6, 0, 0) };
    private readonly Button _btnAdd = UiStyle.CreateButton("Добавить", 100, primary: true);
    private readonly Button _btnOrder = UiStyle.CreateButton("Приказ", 95);
    private readonly Button _btnDelete = UiStyle.CreateButton("Удалить", 90);

    public FormVacations(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "График отпусков", 1060, 600);

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Год:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_numYear);
        top.Controls.Add(_lblBalance);

        var editBar = UiStyle.CreateTopBar();
        _cmbKind.Items.AddRange(["Ежегодный основной", "Дополнительный", "Без сохранения ЗП", "Учебный"]);
        _cmbKind.SelectedIndex = 0;
        _dtFrom.Value = DateTime.Today.AddDays(14);
        _dtTo.Value = DateTime.Today.AddDays(27);

        editBar.Controls.Add(new Label { Text = "Сотрудник:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        editBar.Controls.Add(_cmbEmployee);
        editBar.Controls.Add(new Label { Text = "С:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        editBar.Controls.Add(_dtFrom);
        editBar.Controls.Add(new Label { Text = "По:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        editBar.Controls.Add(_dtTo);
        editBar.Controls.Add(new Label { Text = "Вид:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        editBar.Controls.Add(_cmbKind);
        editBar.Controls.Add(_btnAdd);
        editBar.Controls.Add(_btnOrder);
        editBar.Controls.Add(_btnDelete);
        editBar.Visible = _ctx.Auth.CanEditHr;

        _cmbEmployee.DataSource = _ctx.Employees.GetAll(status: "Работает");
        _cmbEmployee.DisplayMember = nameof(Employee.FullName);
        _cmbEmployee.ValueMember = nameof(Employee.Id);

        _numYear.ValueChanged += (_, _) => { LoadData(); UpdateBalance(); };
        _cmbEmployee.SelectedIndexChanged += (_, _) => UpdateBalance();
        _btnAdd.Click += OnAdd;
        _btnOrder.Click += OnCreateOrder;
        _btnDelete.Click += OnDelete;

        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Сотрудник", DataPropertyName = nameof(Vacation.EmployeeName), FillWeight = 165 },
            new DataGridViewTextBoxColumn { HeaderText = "Подразделение", DataPropertyName = nameof(Vacation.DepartmentName), FillWeight = 140 },
            new DataGridViewTextBoxColumn { HeaderText = "Вид отпуска", DataPropertyName = nameof(Vacation.Kind), FillWeight = 135 },
            new DataGridViewTextBoxColumn { HeaderText = "С", DataPropertyName = nameof(Vacation.DateFrom), FillWeight = 80 },
            new DataGridViewTextBoxColumn { HeaderText = "По", DataPropertyName = nameof(Vacation.DateTo), FillWeight = 80 },
            new DataGridViewTextBoxColumn { HeaderText = "Дней", DataPropertyName = nameof(Vacation.Days), FillWeight = 55 },
            new DataGridViewTextBoxColumn { HeaderText = "Приказ", DataPropertyName = nameof(Vacation.OrderNumber), FillWeight = 85 }
        );

        Controls.Add(_grid);
        Controls.Add(editBar);
        Controls.Add(top);

        LoadData();
        UpdateBalance();
    }

    private Vacation? Selected => _grid.CurrentRow?.DataBoundItem as Vacation;

    private void LoadData() => _grid.DataSource = _ctx.Vacations.GetAll((int)_numYear.Value);

    private void UpdateBalance()
    {
        if (_cmbEmployee.SelectedValue is not int empId) return;
        int year = (int)_numYear.Value;
        int used = _ctx.Vacations.GetUsedDays(empId, year);
        int left = Math.Max(0, VacationRepository.AnnualNormDays - used);
        _lblBalance.Text = $"Норма (ст. 114 ТК РФ): 28 дн. | Использовано: {used} дн. | Остаток: {left} дн.";
    }

    private void OnAdd(object? sender, EventArgs e)
    {
        if (_cmbEmployee.SelectedValue is not int empId) return;
        try
        {
            int id = _ctx.Vacations.Add(new Vacation
            {
                EmployeeId = empId,
                DateFrom = _dtFrom.Value.ToString("yyyy-MM-dd"),
                DateTo = _dtTo.Value.ToString("yyyy-MM-dd"),
                Kind = _cmbKind.SelectedItem?.ToString() ?? "Ежегодный основной"
            });
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "CREATE_VACATION", "vacations", id);
            LoadData();
            UpdateBalance();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Проверка отпуска", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnCreateOrder(object? sender, EventArgs e)
    {
        var v = Selected;
        if (v is null) return;
        if (v.OrderId.HasValue)
        {
            MessageBox.Show("По данной записи отпуска приказ уже оформлен.", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _ctx.Orders.CreateVacationOrder(
            v.EmployeeId,
            DateTime.Today.ToString("yyyy-MM-dd"),
            $"{v.Kind} с {v.DateFrom} по {v.DateTo} ({v.Days} дн.)",
            "График отпусков",
            _ctx.Auth.CurrentUser!.Id,
            v.Id);
        LoadData();
    }

    private void OnDelete(object? sender, EventArgs e)
    {
        var v = Selected;
        if (v is null) return;
        if (MessageBox.Show("Удалить запись графика отпусков?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _ctx.Vacations.Delete(v.Id);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "DELETE_VACATION", "vacations", v.Id);
        LoadData();
        UpdateBalance();
    }
}
