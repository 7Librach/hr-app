using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Реестр сотрудников с поиском, фильтрацией и оформлением увольнения через приказ.</summary>
public sealed class FormEmployees : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly TextBox _txtSearch = new() { Width = 200, PlaceholderText = "Поиск по ФИО..." };
    private readonly ComboBox _cmbDept = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    private readonly ComboBox _cmbStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly Button _btnAdd = UiStyle.CreateButton("Добавить", 105, primary: true);
    private readonly Button _btnEdit = UiStyle.CreateButton("Изменить", 105);
    private readonly Button _btnFire = UiStyle.CreateButton("Уволить", 100);
    private List<Employee> _items = [];

    public FormEmployees(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Сотрудники", 1040, 620);

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "ФИО:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_txtSearch);
        top.Controls.Add(new Label { Text = "Отдел:", AutoSize = true, Padding = new Padding(6, 6, 0, 0) });
        top.Controls.Add(_cmbDept);
        top.Controls.Add(new Label { Text = "Статус:", AutoSize = true, Padding = new Padding(6, 6, 0, 0) });
        top.Controls.Add(_cmbStatus);
        top.Controls.Add(_btnAdd);
        top.Controls.Add(_btnEdit);
        top.Controls.Add(_btnFire);

        _cmbStatus.Items.AddRange(["Все", "Работает", "В отпуске", "Больничный", "Уволен"]);
        _cmbStatus.SelectedIndex = 0;

        LoadDepartments();

        _txtSearch.TextChanged += (_, _) => LoadData();
        _cmbDept.SelectedIndexChanged += (_, _) => LoadData();
        _cmbStatus.SelectedIndexChanged += (_, _) => LoadData();
        _btnAdd.Click += OnAdd;
        _btnEdit.Click += OnEdit;
        _btnFire.Click += OnFire;
        _grid.CellDoubleClick += (_, _) => { if (_ctx.Auth.CanEditHr) OnEdit(this, EventArgs.Empty); };

        bool canEdit = _ctx.Auth.CanEditHr;
        _btnAdd.Visible = canEdit;
        _btnEdit.Visible = canEdit;
        _btnFire.Visible = canEdit;

        ConfigureGrid();
        Controls.Add(_grid);
        Controls.Add(top);
        LoadData();
    }

    private void LoadDepartments()
    {
        var list = new List<Department> { new() { Id = 0, Name = "Все отделы" } };
        list.AddRange(_ctx.Departments.GetAll());
        _cmbDept.DataSource = list;
        _cmbDept.DisplayMember = nameof(Department.Name);
        _cmbDept.ValueMember = nameof(Department.Id);
    }

    private void ConfigureGrid()
    {
        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Таб. №", DataPropertyName = nameof(Employee.Id), FillWeight = 45 },
            new DataGridViewTextBoxColumn { HeaderText = "ФИО", DataPropertyName = nameof(Employee.FullName), FillWeight = 160 },
            new DataGridViewTextBoxColumn { HeaderText = "Отдел", DataPropertyName = nameof(Employee.DepartmentName), FillWeight = 135 },
            new DataGridViewTextBoxColumn { HeaderText = "Должность", DataPropertyName = nameof(Employee.PositionName), FillWeight = 135 },
            new DataGridViewTextBoxColumn { HeaderText = "Приём", DataPropertyName = nameof(Employee.HireDate), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Телефон", DataPropertyName = nameof(Employee.Phone), FillWeight = 105 },
            new DataGridViewTextBoxColumn { HeaderText = "Статус", DataPropertyName = nameof(Employee.Status), FillWeight = 75 }
        );
    }

    public void LoadData()
    {
        int? deptId = _cmbDept.SelectedValue is int d && d > 0 ? d : null;
        string? status = _cmbStatus.SelectedItem?.ToString();
        _items = _ctx.Employees.GetAll(_txtSearch.Text, deptId, status);
        _grid.DataSource = _items;
    }

    private Employee? SelectedEmployee => _grid.CurrentRow?.DataBoundItem as Employee;

    private void OnAdd(object? sender, EventArgs e)
    {
        using var dlg = new FormEmployeeEdit(_ctx);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        int id = _ctx.Employees.Add(dlg.Result);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "CREATE_EMPLOYEE", "employees", id);
        LoadData();
    }

    private void OnEdit(object? sender, EventArgs e)
    {
        var emp = SelectedEmployee;
        if (emp is null) return;
        using var dlg = new FormEmployeeEdit(_ctx, emp);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _ctx.Employees.Update(dlg.Result);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "UPDATE_EMPLOYEE", "employees", emp.Id);
        LoadData();
    }

    private void OnFire(object? sender, EventArgs e)
    {
        var emp = SelectedEmployee;
        if (emp is null) return;
        if (emp.Status == "Уволен")
        {
            MessageBox.Show("Сотрудник уже уволен.", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var confirm = MessageBox.Show(
            $"Оформить приказ об увольнении сотрудника {emp.FullName} сегодняшней датой?",
            "Подтверждение увольнения", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        try
        {
            _ctx.Orders.CreateFireOrder(
                emp.Id,
                DateTime.Today.ToString("yyyy-MM-dd"),
                "По собственному желанию (п. 3 ч. 1 ст. 77 ТК РФ)",
                "Заявление сотрудника",
                _ctx.Auth.CurrentUser!.Id);
            LoadData();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
