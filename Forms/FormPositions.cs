using HrApp.Models;
using HrApp.Services;
using Microsoft.Data.Sqlite;

namespace HrApp.Forms;

/// <summary>Справочник должностей и вилок окладов (CRUD).</summary>
public sealed class FormPositions : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly TextBox _txtName = new() { Width = 220 };
    private readonly ComboBox _cmbCat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly NumericUpDown _numMin = new() { Maximum = 10_000_000, Increment = 5000, Width = 110, ThousandsSeparator = true };
    private readonly NumericUpDown _numMax = new() { Maximum = 10_000_000, Increment = 5000, Width = 110, ThousandsSeparator = true };
    private readonly Button _btnAdd = UiStyle.CreateButton("Добавить", 100, primary: true);
    private readonly Button _btnSave = UiStyle.CreateButton("Сохранить", 100);
    private readonly Button _btnDelete = UiStyle.CreateButton("Удалить", 95);

    public FormPositions(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Справочник должностей", 980, 560);

        _cmbCat.Items.AddRange(["Руководители", "Специалисты", "Служащие", "Рабочие"]);
        _cmbCat.SelectedIndex = 1;

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Должность:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_txtName);
        top.Controls.Add(new Label { Text = "Категория:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_cmbCat);
        top.Controls.Add(new Label { Text = "Оклад от:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_numMin);
        top.Controls.Add(new Label { Text = "до:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_numMax);
        top.Controls.Add(_btnAdd);
        top.Controls.Add(_btnSave);
        top.Controls.Add(_btnDelete);

        top.Visible = _ctx.Auth.CanEditHr;

        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "ID", DataPropertyName = nameof(Position.Id), FillWeight = 35 },
            new DataGridViewTextBoxColumn { HeaderText = "Наименование должности", DataPropertyName = nameof(Position.Name), FillWeight = 200 },
            new DataGridViewTextBoxColumn { HeaderText = "Категория", DataPropertyName = nameof(Position.Category), FillWeight = 110 },
            new DataGridViewTextBoxColumn { HeaderText = "Оклад мин., руб.", DataPropertyName = nameof(Position.SalaryMin), FillWeight = 90, DefaultCellStyle = { Format = "N0" } },
            new DataGridViewTextBoxColumn { HeaderText = "Оклад макс., руб.", DataPropertyName = nameof(Position.SalaryMax), FillWeight = 90, DefaultCellStyle = { Format = "N0" } }
        );

        _grid.SelectionChanged += OnSelectionChanged;
        _btnAdd.Click += OnAdd;
        _btnSave.Click += OnSave;
        _btnDelete.Click += OnDelete;

        Controls.Add(_grid);
        Controls.Add(top);
        LoadData();
    }

    private Position? Selected => _grid.CurrentRow?.DataBoundItem as Position;

    private void LoadData() => _grid.DataSource = _ctx.Positions.GetAll();

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        var p = Selected;
        if (p is null) return;
        _txtName.Text = p.Name;
        _cmbCat.SelectedItem = p.Category;
        _numMin.Value = Math.Clamp(p.SalaryMin, _numMin.Minimum, _numMin.Maximum);
        _numMax.Value = Math.Clamp(p.SalaryMax, _numMax.Minimum, _numMax.Maximum);
    }

    private bool ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Укажите наименование должности.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        if (_numMax.Value < _numMin.Value)
        {
            MessageBox.Show("Максимальный оклад не может быть меньше минимального.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        return true;
    }

    private void OnAdd(object? sender, EventArgs e)
    {
        if (!ValidateInput()) return;
        try
        {
            int id = _ctx.Positions.Add(new Position
            {
                Name = _txtName.Text.Trim(),
                Category = _cmbCat.SelectedItem?.ToString() ?? "Специалисты",
                SalaryMin = _numMin.Value,
                SalaryMax = _numMax.Value
            });
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "CREATE_POSITION", "positions", id);
            LoadData();
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnSave(object? sender, EventArgs e)
    {
        var p = Selected;
        if (p is null || !ValidateInput()) return;
        try
        {
            p.Name = _txtName.Text.Trim();
            p.Category = _cmbCat.SelectedItem?.ToString() ?? "Специалисты";
            p.SalaryMin = _numMin.Value;
            p.SalaryMax = _numMax.Value;
            _ctx.Positions.Update(p);
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "UPDATE_POSITION", "positions", p.Id);
            LoadData();
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Ошибка обновления: {ex.Message}", "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnDelete(object? sender, EventArgs e)
    {
        var p = Selected;
        if (p is null) return;
        if (MessageBox.Show($"Удалить должность «{p.Name}»?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            _ctx.Positions.Delete(p.Id);
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "DELETE_POSITION", "positions", p.Id);
            LoadData();
        }
        catch (SqliteException)
        {
            MessageBox.Show("Нельзя удалить должность, используемую у сотрудников или в штатном расписании.",
                "Ограничение целостности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
