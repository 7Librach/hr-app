using System.Text.RegularExpressions;
using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Карточка добавления и редактирования данных сотрудника с валидацией полей.</summary>
public sealed partial class FormEmployeeEdit : Form
{
    private readonly AppContextServices _ctx;
    private readonly Employee _model;
    private readonly bool _isNew;

    private readonly TextBox _txtLast = new() { Dock = DockStyle.Fill };
    private readonly TextBox _txtFirst = new() { Dock = DockStyle.Fill };
    private readonly TextBox _txtMiddle = new() { Dock = DockStyle.Fill };
    private readonly DateTimePicker _dtBirth = new() { Format = DateTimePickerFormat.Short, Dock = DockStyle.Fill };
    private readonly TextBox _txtPassport = new() { Dock = DockStyle.Fill, PlaceholderText = "0000 000000" };
    private readonly TextBox _txtInn = new() { Dock = DockStyle.Fill, PlaceholderText = "12 цифр" };
    private readonly TextBox _txtSnils = new() { Dock = DockStyle.Fill, PlaceholderText = "000-000-000 00" };
    private readonly TextBox _txtAddress = new() { Dock = DockStyle.Fill };
    private readonly TextBox _txtPhone = new() { Dock = DockStyle.Fill };
    private readonly TextBox _txtEmail = new() { Dock = DockStyle.Fill };
    private readonly DateTimePicker _dtHire = new() { Format = DateTimePickerFormat.Short, Dock = DockStyle.Fill };
    private readonly ComboBox _cmbDept = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _cmbPos = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _cmbStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };

    public Employee Result => _model;

    public FormEmployeeEdit(AppContextServices ctx, Employee? existing = null)
    {
        _ctx = ctx;
        _isNew = existing is null;
        _model = existing is null ? new Employee() : Clone(existing);

        UiStyle.ApplyForm(this, _isNew ? "Новый сотрудник" : $"Карточка сотрудника: {_model.FullName}", 540, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var depts = _ctx.Departments.GetAll();
        var positions = _ctx.Positions.GetAll();
        _cmbDept.DataSource = depts;
        _cmbDept.DisplayMember = nameof(Department.Name);
        _cmbDept.ValueMember = nameof(Department.Id);

        _cmbPos.DataSource = positions;
        _cmbPos.DisplayMember = nameof(Position.Name);
        _cmbPos.ValueMember = nameof(Position.Id);

        _cmbStatus.Items.AddRange(["Работает", "В отпуске", "Больничный", "Уволен"]);

        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 15,
            Padding = new Padding(16, 12, 16, 8)
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddRow(tbl, 0, "Фамилия *:", _txtLast);
        AddRow(tbl, 1, "Имя *:", _txtFirst);
        AddRow(tbl, 2, "Отчество:", _txtMiddle);
        AddRow(tbl, 3, "Дата рождения *:", _dtBirth);
        AddRow(tbl, 4, "Паспорт *:", _txtPassport);
        AddRow(tbl, 5, "ИНН (12 цифр) *:", _txtInn);
        AddRow(tbl, 6, "СНИЛС *:", _txtSnils);
        AddRow(tbl, 7, "Адрес:", _txtAddress);
        AddRow(tbl, 8, "Телефон:", _txtPhone);
        AddRow(tbl, 9, "Email:", _txtEmail);
        AddRow(tbl, 10, "Дата приёма *:", _dtHire);
        AddRow(tbl, 11, "Подразделение *:", _cmbDept);
        AddRow(tbl, 12, "Должность *:", _cmbPos);
        AddRow(tbl, 13, "Статус:", _cmbStatus);
        tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12, 8, 16, 8),
            BackColor = UiStyle.PanelBg
        };
        var btnSave = UiStyle.CreateButton("Сохранить", 120, primary: true);
        var btnCancel = UiStyle.CreateButton("Отмена", 100);
        btnSave.Click += OnSave;
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        bottom.Controls.AddRange([btnCancel, btnSave]);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
        Controls.AddRange([tbl, bottom]);

        Load += (_, _) => FillFields();
    }

    private static void AddRow(TableLayoutPanel tbl, int row, string label, Control ctrl)
    {
        tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        tbl.Controls.Add(new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row);
        tbl.Controls.Add(ctrl, 1, row);
    }

    private void FillFields()
    {
        _txtLast.Text = _model.LastName;
        _txtFirst.Text = _model.FirstName;
        _txtMiddle.Text = _model.MiddleName;
        _dtBirth.Value = DateTime.TryParse(_model.BirthDate, out var b) ? b : new DateTime(1995, 1, 1);
        _txtPassport.Text = _model.Passport;
        _txtInn.Text = _model.Inn;
        _txtSnils.Text = _model.Snils;
        _txtAddress.Text = _model.Address;
        _txtPhone.Text = _model.Phone;
        _txtEmail.Text = _model.Email;
        _dtHire.Value = DateTime.TryParse(_model.HireDate, out var h) ? h : DateTime.Today;
        if (_model.DepartmentId > 0) _cmbDept.SelectedValue = _model.DepartmentId;
        if (_model.PositionId > 0) _cmbPos.SelectedValue = _model.PositionId;
        _cmbStatus.SelectedItem = string.IsNullOrEmpty(_model.Status) ? "Работает" : _model.Status;
    }

    private void OnSave(object? sender, EventArgs e)
    {
        var err = ValidateInput();
        if (err is not null)
        {
            MessageBox.Show(err, "Ошибка проверки данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _model.LastName = _txtLast.Text.Trim();
        _model.FirstName = _txtFirst.Text.Trim();
        _model.MiddleName = _txtMiddle.Text.Trim();
        _model.BirthDate = _dtBirth.Value.ToString("yyyy-MM-dd");
        _model.Passport = _txtPassport.Text.Trim();
        _model.Inn = _txtInn.Text.Trim();
        _model.Snils = _txtSnils.Text.Trim();
        _model.Address = _txtAddress.Text.Trim();
        _model.Phone = _txtPhone.Text.Trim();
        _model.Email = _txtEmail.Text.Trim();
        _model.HireDate = _dtHire.Value.ToString("yyyy-MM-dd");
        _model.DepartmentId = (int)_cmbDept.SelectedValue!;
        _model.PositionId = (int)_cmbPos.SelectedValue!;
        _model.Status = _cmbStatus.SelectedItem?.ToString() ?? "Работает";

        DialogResult = DialogResult.OK;
        Close();
    }

    private string? ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(_txtLast.Text) || string.IsNullOrWhiteSpace(_txtFirst.Text))
            return "Заполните обязательные поля: Фамилия и Имя.";
        if (_dtBirth.Value.Date > DateTime.Today)
            return "Дата рождения не может быть в будущем.";
        if (_dtBirth.Value.Date > DateTime.Today.AddYears(-16))
            return "Возраст сотрудника не может быть меньше 16 лет (ст. 63 ТК РФ).";
        if (string.IsNullOrWhiteSpace(_txtPassport.Text))
            return "Укажите серию и номер паспорта.";
        if (!InnRegex().IsMatch(_txtInn.Text.Trim()))
            return "ИНН физического лица должен содержать ровно 12 цифр.";
        if (!SnilsRegex().IsMatch(_txtSnils.Text.Trim()))
            return "СНИЛС должен быть в формате XXX-XXX-XXX XX (или 11 цифр).";
        if (_cmbDept.SelectedValue is null || _cmbPos.SelectedValue is null)
            return "Выберите подразделение и должность.";
        return null;
    }

    private static Employee Clone(Employee src) => new()
    {
        Id = src.Id, LastName = src.LastName, FirstName = src.FirstName, MiddleName = src.MiddleName,
        BirthDate = src.BirthDate, Passport = src.Passport, Inn = src.Inn, Snils = src.Snils,
        Address = src.Address, Phone = src.Phone, Email = src.Email, HireDate = src.HireDate,
        FireDate = src.FireDate, DepartmentId = src.DepartmentId, PositionId = src.PositionId,
        Status = src.Status
    };

    [GeneratedRegex(@"^\d{12}$")]
    private static partial Regex InnRegex();

    [GeneratedRegex(@"^(\d{3}-\d{3}-\d{3}\s\d{2}|\d{11})$")]
    private static partial Regex SnilsRegex();
}
