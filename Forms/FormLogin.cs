using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Форма авторизации пользователя (до 3 попыток входа).</summary>
public sealed class FormLogin : Form
{
    private const int MaxAttempts = 3;
    private readonly AuthService _auth;
    private int _attemptsLeft = MaxAttempts;

    private readonly TextBox _txtLogin = new() { Width = 240 };
    private readonly TextBox _txtPassword = new() { Width = 240, UseSystemPasswordChar = true };
    private readonly Label _lblError = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Button _btnLogin = UiStyle.CreateButton("Войти", 115, primary: true);
    private readonly Button _btnCancel = UiStyle.CreateButton("Выход", 115);

    public FormLogin(AuthService auth)
    {
        _auth = auth;
        UiStyle.ApplyForm(this, "Вход в систему — АИС «Отдел кадров»", 400, 250);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var lblTitle = new Label
        {
            Text = "АИС «Отдел кадров»",
            Font = UiStyle.TitleFont,
            ForeColor = UiStyle.AccentColor,
            AutoSize = true,
            Location = new Point(24, 18)
        };
        var lblSub = new Label
        {
            Text = "Введите учётные данные для входа",
            ForeColor = Color.DimGray,
            AutoSize = true,
            Location = new Point(24, 46)
        };

        var tbl = new TableLayoutPanel
        {
            Location = new Point(24, 78),
            Size = new Size(348, 72),
            ColumnCount = 2,
            RowCount = 2
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tbl.Controls.Add(new Label { Text = "Логин:", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 0);
        tbl.Controls.Add(_txtLogin, 1, 0);
        tbl.Controls.Add(new Label { Text = "Пароль:", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 1);
        tbl.Controls.Add(_txtPassword, 1, 1);

        _lblError.Location = new Point(24, 156);

        _btnLogin.Location = new Point(120, 192);
        _btnCancel.Location = new Point(244, 192);
        _btnLogin.Click += OnLoginClick;
        _btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        AcceptButton = _btnLogin;
        CancelButton = _btnCancel;

        Controls.AddRange([lblTitle, lblSub, tbl, _lblError, _btnLogin, _btnCancel]);
    }

    private void OnLoginClick(object? sender, EventArgs e)
    {
        var (ok, err) = _auth.Login(_txtLogin.Text, _txtPassword.Text);
        if (ok)
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        _attemptsLeft--;
        if (_attemptsLeft <= 0)
        {
            MessageBox.Show("Превышено число попыток входа (3). Приложение будет закрыто.",
                "Доступ запрещён", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        _lblError.Text = $"{err} Осталось попыток: {_attemptsLeft}.";
        _txtPassword.Clear();
        _txtPassword.Focus();
    }
}
