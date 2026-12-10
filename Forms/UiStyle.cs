namespace HrApp.Forms;

/// <summary>Единые настройки шрифтов, цветов и таблиц для всех форм приложения.</summary>
internal static class UiStyle
{
    public static readonly Font BaseFont = new("Segoe UI", 9.5f);
    public static readonly Font BoldFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font TitleFont = new("Segoe UI", 12f, FontStyle.Bold);

    public static readonly Color AccentColor = Color.FromArgb(32, 84, 147);
    public static readonly Color PanelBg = Color.FromArgb(245, 247, 250);
    public static readonly Color GridHeaderBg = Color.FromArgb(232, 238, 246);
    public static readonly Color GridAltBg = Color.FromArgb(248, 250, 252);

    public static void ApplyForm(Form form, string title, int width = 980, int height = 620)
    {
        form.Text = title;
        form.Font = BaseFont;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.ClientSize = new Size(width, height);
        form.BackColor = Color.White;
    }

    public static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 32,
            RowTemplate = { Height = 26 }
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = GridHeaderBg;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(25, 35, 50);
        grid.ColumnHeadersDefaultCellStyle.Font = BoldFont;
        grid.AlternatingRowsDefaultCellStyle.BackColor = GridAltBg;
        return grid;
    }

    public static Button CreateButton(string text, int width = 120, bool primary = false)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = primary ? AccentColor : Color.FromArgb(190, 200, 212);
        btn.BackColor = primary ? AccentColor : Color.White;
        btn.ForeColor = primary ? Color.White : Color.FromArgb(30, 35, 42);
        return btn;
    }

    public static FlowLayoutPanel CreateTopBar() => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        MinimumSize = new Size(0, 44),
        BackColor = PanelBg,
        Padding = new Padding(8, 6, 8, 6),
        WrapContents = true
    };
}
