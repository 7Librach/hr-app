using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Журнал и оформление кадровых приказов (приём, перевод, увольнение, отпуск).</summary>
public sealed class FormOrders : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly ComboBox _cmbFilterType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly ComboBox _cmbOrderType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly ComboBox _cmbEmployee = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly ComboBox _cmbDept = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox _cmbPos = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly DateTimePicker _dtOrder = new() { Format = DateTimePickerFormat.Short, Width = 105 };
    private readonly TextBox _txtReason = new() { Width = 220, PlaceholderText = "Причина / формулировка" };
    private readonly TextBox _txtBase = new() { Width = 180, PlaceholderText = "Основание (договор/заявление)" };
    private readonly CheckBox _chkNewEmployee = new() { Text = "Новый сотрудник", AutoSize = true };
    private readonly Button _btnCreate = UiStyle.CreateButton("Оформить приказ", 140, primary: true);

    private static readonly (string Code, string Label)[] OrderTypes =
    [
        ("hire", "Приём"),
        ("transfer", "Перевод"),
        ("fire", "Увольнение"),
        ("vacation", "Отпуск")
    ];

    public FormOrders(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Кадровые приказы", 1100, 640);

        var filterBar = UiStyle.CreateTopBar();
        filterBar.Controls.Add(new Label { Text = "Фильтр по типу:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        _cmbFilterType.Items.AddRange(["Все", "Приём", "Перевод", "Увольнение", "Отпуск"]);
        _cmbFilterType.SelectedIndex = 0;
        _cmbFilterType.SelectedIndexChanged += (_, _) => LoadData();
        filterBar.Controls.Add(_cmbFilterType);

        var createPanel = new GroupBox
        {
            Text = "Оформление нового приказа",
            Dock = DockStyle.Bottom,
            Height = 128,
            Padding = new Padding(8)
        };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };

        foreach (var t in OrderTypes) _cmbOrderType.Items.Add(t.Label);
        _cmbOrderType.SelectedIndex = 0;
        _cmbOrderType.SelectedIndexChanged += (_, _) => UpdateInputState();
        _chkNewEmployee.CheckedChanged += (_, _) => UpdateInputState();

        flow.Controls.Add(new Label { Text = "Тип:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        flow.Controls.Add(_cmbOrderType);
        flow.Controls.Add(_chkNewEmployee);
        flow.Controls.Add(new Label { Text = "Сотрудник:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        flow.Controls.Add(_cmbEmployee);
        flow.Controls.Add(new Label { Text = "Дата:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        flow.Controls.Add(_dtOrder);
        flow.Controls.Add(new Label { Text = "Отдел:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        flow.Controls.Add(_cmbDept);
        flow.Controls.Add(new Label { Text = "Должность:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        flow.Controls.Add(_cmbPos);
        flow.Controls.Add(new Label { Text = "Причина:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        flow.Controls.Add(_txtReason);
        flow.Controls.Add(new Label { Text = "Документ:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        flow.Controls.Add(_txtBase);
        flow.Controls.Add(_btnCreate);

        createPanel.Controls.Add(flow);
        createPanel.Visible = _ctx.Auth.CanEditHr;

        _btnCreate.Click += OnCreateOrder;

        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "№ приказа", DataPropertyName = nameof(HrOrder.Number), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Дата", DataPropertyName = nameof(HrOrder.OrderDate), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Тип", DataPropertyName = nameof(HrOrder.TypeRu), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Сотрудник", DataPropertyName = nameof(HrOrder.EmployeeName), FillWeight = 160 },
            new DataGridViewTextBoxColumn { HeaderText = "Причина", DataPropertyName = nameof(HrOrder.Reason), FillWeight = 170 },
            new DataGridViewTextBoxColumn { HeaderText = "Основание", DataPropertyName = nameof(HrOrder.BaseDocument), FillWeight = 135 },
            new DataGridViewTextBoxColumn { HeaderText = "Оформил", DataPropertyName = nameof(HrOrder.CreatedByLogin), FillWeight = 70 }
        );

        Controls.Add(_grid);
        Controls.Add(filterBar);
        Controls.Add(createPanel);

        LoadLookups();
        UpdateInputState();
        LoadData();
    }

    private void LoadLookups()
    {
        _cmbEmployee.DataSource = _ctx.Employees.GetAll();
        _cmbEmployee.DisplayMember = nameof(Employee.FullName);
        _cmbEmployee.ValueMember = nameof(Employee.Id);

        _cmbDept.DataSource = _ctx.Departments.GetAll();
        _cmbDept.DisplayMember = nameof(Department.Name);
        _cmbDept.ValueMember = nameof(Department.Id);

        _cmbPos.DataSource = _ctx.Positions.GetAll();
        _cmbPos.DisplayMember = nameof(Position.Name);
        _cmbPos.ValueMember = nameof(Position.Id);
    }

    private void UpdateInputState()
    {
        string type = OrderTypes[_cmbOrderType.SelectedIndex].Code;
        bool isHire = type == "hire";
        bool needsDeptPos = type is "hire" or "transfer";
        _chkNewEmployee.Enabled = isHire;
        if (!isHire) _chkNewEmployee.Checked = false;
        _cmbEmployee.Enabled = !_chkNewEmployee.Checked;
        _cmbDept.Enabled = needsDeptPos;
        _cmbPos.Enabled = needsDeptPos;
    }

    private void LoadData()
    {
        string? filterCode = _cmbFilterType.SelectedIndex switch
        {
            1 => "hire",
            2 => "transfer",
            3 => "fire",
            4 => "vacation",
            _ => null
        };
        _grid.DataSource = _ctx.Orders.GetAll(filterCode);
    }

    private void OnCreateOrder(object? sender, EventArgs e)
    {
        string type = OrderTypes[_cmbOrderType.SelectedIndex].Code;
        string date = _dtOrder.Value.ToString("yyyy-MM-dd");
        string reason = string.IsNullOrWhiteSpace(_txtReason.Text) ? OrderTypes[_cmbOrderType.SelectedIndex].Label : _txtReason.Text.Trim();
        string baseDoc = string.IsNullOrWhiteSpace(_txtBase.Text) ? "Заявление" : _txtBase.Text.Trim();
        int userId = _ctx.Auth.CurrentUser!.Id;

        try
        {
            switch (type)
            {
                case "hire":
                    int deptId = (int)_cmbDept.SelectedValue!;
                    int posId = (int)_cmbPos.SelectedValue!;
                    if (_chkNewEmployee.Checked)
                    {
                        using var dlg = new FormEmployeeEdit(_ctx);
                        if (dlg.ShowDialog(this) != DialogResult.OK) return;
                        _ctx.Orders.CreateHireOrder(dlg.Result, null, dlg.Result.DepartmentId, dlg.Result.PositionId, date, reason, baseDoc, userId);
                    }
                    else
                    {
                        if (_cmbEmployee.SelectedValue is null) return;
                        _ctx.Orders.CreateHireOrder(null, (int)_cmbEmployee.SelectedValue, deptId, posId, date, reason, baseDoc, userId);
                    }
                    break;

                case "transfer":
                    if (_cmbEmployee.SelectedValue is null) return;
                    _ctx.Orders.CreateTransferOrder((int)_cmbEmployee.SelectedValue, (int)_cmbDept.SelectedValue!, (int)_cmbPos.SelectedValue!, date, reason, baseDoc, userId);
                    break;

                case "fire":
                    if (_cmbEmployee.SelectedValue is null) return;
                    _ctx.Orders.CreateFireOrder((int)_cmbEmployee.SelectedValue, date, reason, baseDoc, userId);
                    break;

                case "vacation":
                    if (_cmbEmployee.SelectedValue is null) return;
                    _ctx.Orders.CreateVacationOrder((int)_cmbEmployee.SelectedValue, date, reason, baseDoc, userId);
                    break;
            }

            _txtReason.Clear();
            _txtBase.Clear();
            LoadLookups();
            LoadData();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка оформления приказа", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
