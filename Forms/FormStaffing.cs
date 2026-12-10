using HrApp.Models;
using HrApp.Services;
using Microsoft.Data.Sqlite;

namespace HrApp.Forms;

/// <summary>Штатное расписание: ставки, оклады, занятые и вакантные единицы.</summary>
public sealed class FormStaffing : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly ComboBox _cmbDept = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    private readonly ComboBox _cmbPos = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    private readonly NumericUpDown _numUnits = new() { Minimum = 0.25m, Maximum = 100m, DecimalPlaces = 2, Increment = 0.5m, Value = 1m, Width = 75 };
    private readonly NumericUpDown _numSalary = new() { Maximum = 10_000_000, Increment = 5000, Value = 80000, Width = 105, ThousandsSeparator = true };
    private readonly DateTimePicker _dtEff = new() { Format = DateTimePickerFormat.Short, Width = 105 };
    private readonly Button _btnAdd = UiStyle.CreateButton("Добавить", 95, primary: true);
    private readonly Button _btnSave = UiStyle.CreateButton("Сохранить", 95);
    private readonly Button _btnDelete = UiStyle.CreateButton("Удалить", 85);
    private readonly Label _lblTotals = new() { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(10, 5, 10, 0), BackColor = UiStyle.PanelBg, Font = UiStyle.BoldFont };

    public FormStaffing(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Штатное расписание", 1060, 600);

        _cmbDept.DataSource = _ctx.Departments.GetAll();
        _cmbDept.DisplayMember = nameof(Department.Name);
        _cmbDept.ValueMember = nameof(Department.Id);

        _cmbPos.DataSource = _ctx.Positions.GetAll();
        _cmbPos.DisplayMember = nameof(Position.Name);
        _cmbPos.ValueMember = nameof(Position.Id);

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Отдел:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_cmbDept);
        top.Controls.Add(new Label { Text = "Должность:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_cmbPos);
        top.Controls.Add(new Label { Text = "Ставок:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_numUnits);
        top.Controls.Add(new Label { Text = "Оклад:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_numSalary);
        top.Controls.Add(new Label { Text = "С:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_dtEff);
        top.Controls.Add(_btnAdd);
        top.Controls.Add(_btnSave);
        top.Controls.Add(_btnDelete);
        top.Visible = _ctx.Auth.CanEditHr;

        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Подразделение", DataPropertyName = nameof(StaffUnit.DepartmentName), FillWeight = 160 },
            new DataGridViewTextBoxColumn { HeaderText = "Должность", DataPropertyName = nameof(StaffUnit.PositionName), FillWeight = 160 },
            new DataGridViewTextBoxColumn { HeaderText = "Ставок", DataPropertyName = nameof(StaffUnit.Units), FillWeight = 60, DefaultCellStyle = { Format = "0.##" } },
            new DataGridViewTextBoxColumn { HeaderText = "Занято", DataPropertyName = nameof(StaffUnit.Occupied), FillWeight = 60 },
            new DataGridViewTextBoxColumn { HeaderText = "Вакантно", DataPropertyName = nameof(StaffUnit.Vacant), FillWeight = 65, DefaultCellStyle = { Format = "0.##" } },
            new DataGridViewTextBoxColumn { HeaderText = "Оклад, руб.", DataPropertyName = nameof(StaffUnit.Salary), FillWeight = 90, DefaultCellStyle = { Format = "N0" } },
            new DataGridViewTextBoxColumn { HeaderText = "Действует с", DataPropertyName = nameof(StaffUnit.EffectiveFrom), FillWeight = 85 }
        );

        _grid.SelectionChanged += OnSelectionChanged;
        _btnAdd.Click += OnAdd;
        _btnSave.Click += OnSave;
        _btnDelete.Click += OnDelete;

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(_lblTotals);
        LoadData();
    }

    private StaffUnit? Selected => _grid.CurrentRow?.DataBoundItem as StaffUnit;

    private void LoadData()
    {
        var list = _ctx.Staffing.GetAll();
        _grid.DataSource = list;
        decimal units = list.Sum(x => x.Units);
        int occ = list.Sum(x => x.Occupied);
        decimal vac = list.Sum(x => x.Vacant);
        decimal fot = list.Sum(x => x.Units * x.Salary);
        _lblTotals.Text = $"Всего ставок: {units:0.##} | Занято: {occ} | Вакантно: {vac:0.##} | Месячный ФОТ: {fot:N0} руб.";
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        var s = Selected;
        if (s is null) return;
        _cmbDept.SelectedValue = s.DepartmentId;
        _cmbPos.SelectedValue = s.PositionId;
        _numUnits.Value = Math.Clamp(s.Units, _numUnits.Minimum, _numUnits.Maximum);
        _numSalary.Value = Math.Clamp(s.Salary, _numSalary.Minimum, _numSalary.Maximum);
        if (DateTime.TryParse(s.EffectiveFrom, out var d)) _dtEff.Value = d;
    }

    private void OnAdd(object? sender, EventArgs e)
    {
        if (_cmbDept.SelectedValue is null || _cmbPos.SelectedValue is null) return;
        try
        {
            int id = _ctx.Staffing.Add(new StaffUnit
            {
                DepartmentId = (int)_cmbDept.SelectedValue,
                PositionId = (int)_cmbPos.SelectedValue,
                Units = _numUnits.Value,
                Salary = _numSalary.Value,
                EffectiveFrom = _dtEff.Value.ToString("yyyy-MM-dd")
            });
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "CREATE_STAFFING", "staffing", id);
            LoadData();
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Ошибка (возможно, позиция уже есть в штатном): {ex.Message}", "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnSave(object? sender, EventArgs e)
    {
        var s = Selected;
        if (s is null || _cmbDept.SelectedValue is null || _cmbPos.SelectedValue is null) return;
        try
        {
            s.DepartmentId = (int)_cmbDept.SelectedValue;
            s.PositionId = (int)_cmbPos.SelectedValue;
            s.Units = _numUnits.Value;
            s.Salary = _numSalary.Value;
            s.EffectiveFrom = _dtEff.Value.ToString("yyyy-MM-dd");
            _ctx.Staffing.Update(s);
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "UPDATE_STAFFING", "staffing", s.Id);
            LoadData();
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Ошибка обновления: {ex.Message}", "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnDelete(object? sender, EventArgs e)
    {
        var s = Selected;
        if (s is null) return;
        if (MessageBox.Show("Удалить выбранную позицию штатного расписания?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _ctx.Staffing.Delete(s.Id);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "DELETE_STAFFING", "staffing", s.Id);
        LoadData();
    }
}
