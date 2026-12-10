using HrApp.Models;
using HrApp.Services;
using Microsoft.Data.Sqlite;

namespace HrApp.Forms;

/// <summary>Управление пользователями системы: создание, роли, смена пароля, блокировка.</summary>
public sealed class FormUsers : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly TextBox _txtLogin = new() { Width = 140, PlaceholderText = "Логин" };
    private readonly TextBox _txtPassword = new() { Width = 150, UseSystemPasswordChar = true, PlaceholderText = "Пароль" };
    private readonly ComboBox _cmbRole = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly CheckBox _chkActive = new() { Text = "Активен", Checked = true, AutoSize = true, Padding = new Padding(4, 5, 4, 0) };
    private readonly Button _btnAdd = UiStyle.CreateButton("Добавить", 100, primary: true);
    private readonly Button _btnUpdateRole = UiStyle.CreateButton("Сохр. роль/статус", 145);
    private readonly Button _btnResetPwd = UiStyle.CreateButton("Сменить пароль", 130);

    public FormUsers(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Пользователи и роли", 980, 560);

        var roles = _ctx.Users.GetRoles().Select(r => new RoleItem(r.Id, r.Name)).ToList();
        _cmbRole.DataSource = roles;
        _cmbRole.DisplayMember = nameof(RoleItem.Name);
        _cmbRole.ValueMember = nameof(RoleItem.Id);

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Логин:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_txtLogin);
        top.Controls.Add(new Label { Text = "Пароль:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_txtPassword);
        top.Controls.Add(new Label { Text = "Роль:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_cmbRole);
        top.Controls.Add(_chkActive);
        top.Controls.Add(_btnAdd);
        top.Controls.Add(_btnUpdateRole);
        top.Controls.Add(_btnResetPwd);

        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "ID", DataPropertyName = nameof(AppUser.Id), FillWeight = 35 },
            new DataGridViewTextBoxColumn { HeaderText = "Логин", DataPropertyName = nameof(AppUser.Login), FillWeight = 110 },
            new DataGridViewTextBoxColumn { HeaderText = "Роль", DataPropertyName = nameof(AppUser.RoleName), FillWeight = 120 },
            new DataGridViewTextBoxColumn { HeaderText = "Сотрудник", DataPropertyName = nameof(AppUser.EmployeeName), FillWeight = 140 },
            new DataGridViewCheckBoxColumn { HeaderText = "Активен", DataPropertyName = nameof(AppUser.IsActive), FillWeight = 60 }
        );

        _grid.SelectionChanged += OnSelectionChanged;
        _btnAdd.Click += OnAdd;
        _btnUpdateRole.Click += OnUpdateRole;
        _btnResetPwd.Click += OnResetPassword;

        Controls.Add(_grid);
        Controls.Add(top);
        LoadData();
    }

    private sealed record RoleItem(int Id, string Name);

    private AppUser? Selected => _grid.CurrentRow?.DataBoundItem as AppUser;

    private void LoadData() => _grid.DataSource = _ctx.Users.GetAll();

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        var u = Selected;
        if (u is null) return;
        _txtLogin.Text = u.Login;
        _cmbRole.SelectedValue = u.RoleId;
        _chkActive.Checked = u.IsActive;
    }

    private void OnAdd(object? sender, EventArgs e)
    {
        string login = _txtLogin.Text.Trim();
        string pwd = _txtPassword.Text;
        if (string.IsNullOrWhiteSpace(login) || pwd.Length < 6)
        {
            MessageBox.Show("Укажите логин и пароль не короче 6 символов.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            var (hash, salt, iter) = PasswordHasher.HashPassword(pwd);
            int id = _ctx.Users.Add(new AppUser
            {
                Login = login,
                PasswordHash = hash,
                Salt = salt,
                Iterations = iter,
                RoleId = (int)_cmbRole.SelectedValue!,
                IsActive = _chkActive.Checked
            });
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "CREATE_USER", "users", id);
            _txtPassword.Clear();
            LoadData();
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Ошибка создания пользователя: {ex.Message}", "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnUpdateRole(object? sender, EventArgs e)
    {
        var u = Selected;
        if (u is null || _cmbRole.SelectedValue is null) return;
        if (u.Id == _ctx.Auth.CurrentUser!.Id && !_chkActive.Checked)
        {
            MessageBox.Show("Нельзя заблокировать текущую учётную запись.", "Запрещено", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _ctx.Users.UpdateRoleAndStatus(u.Id, (int)_cmbRole.SelectedValue, _chkActive.Checked);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "UPDATE_USER", "users", u.Id);
        LoadData();
    }

    private void OnResetPassword(object? sender, EventArgs e)
    {
        var u = Selected;
        if (u is null) return;
        if (_txtPassword.Text.Length < 6)
        {
            MessageBox.Show("Введите новый пароль (не менее 6 символов) в поле «Пароль».", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var (hash, salt, iter) = PasswordHasher.HashPassword(_txtPassword.Text);
        _ctx.Users.UpdatePassword(u.Id, hash, salt, iter);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "RESET_PASSWORD", "users", u.Id);
        _txtPassword.Clear();
        MessageBox.Show($"Пароль пользователя «{u.Login}» обновлён.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
