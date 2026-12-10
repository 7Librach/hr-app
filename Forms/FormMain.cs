using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Главное окно приложения с навигацией по разделам, разграничением по ролям и статус-строкой.</summary>
public sealed class FormMain : Form
{
    private readonly AppContextServices _ctx;
    private readonly Panel _contentPanel = new() { Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Color.White };
    private readonly Panel _navPanel = new() { Dock = DockStyle.Left, Width = 205, BackColor = UiStyle.PanelBg, Padding = new Padding(8) };
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _lblUser = new();
    private readonly ToolStripStatusLabel _lblRole = new();
    private readonly ToolStripStatusLabel _lblDb = new() { Spring = true, TextAlign = ContentAlignment.MiddleRight };
    private Form? _activeChild;

    public FormMain(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "АИС «Отдел кадров»", 1240, 720);

        var menu = BuildMenu();
        BuildNavigation();
        BuildStatusStrip();

        Controls.Add(_contentPanel);
        Controls.Add(_navPanel);
        Controls.Add(menu);
        Controls.Add(_statusStrip);

        ShowDashboard();
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();

        var mHr = new ToolStripMenuItem("Кадры");
        mHr.DropDownItems.Add("Сводка", null, (_, _) => ShowDashboard());
        mHr.DropDownItems.Add("Сотрудники", null, (_, _) => OpenSection(() => new FormEmployees(_ctx)));
        mHr.DropDownItems.Add("Кадровые приказы", null, (_, _) => OpenSection(() => new FormOrders(_ctx)));
        mHr.DropDownItems.Add("График отпусков", null, (_, _) => OpenSection(() => new FormVacations(_ctx)));
        mHr.DropDownItems.Add("Табель рабочего времени", null, (_, _) => OpenSection(() => new FormTimesheet(_ctx)));

        var mOrg = new ToolStripMenuItem("Организация");
        mOrg.DropDownItems.Add("Подразделения (отделы)", null, (_, _) => OpenSection(() => new FormDepartments(_ctx)));
        mOrg.DropDownItems.Add("Справочник должностей", null, (_, _) => OpenSection(() => new FormPositions(_ctx)));
        mOrg.DropDownItems.Add("Штатное расписание", null, (_, _) => OpenSection(() => new FormStaffing(_ctx)));

        var mRep = new ToolStripMenuItem("Отчёты");
        mRep.DropDownItems.Add("Кадровые отчёты и экспорт", null, (_, _) => OpenSection(() => new FormReports(_ctx)));

        menu.Items.AddRange([mHr, mOrg, mRep]);

        if (_ctx.Auth.IsAdmin)
        {
            var mAdm = new ToolStripMenuItem("Администрирование");
            mAdm.DropDownItems.Add("Пользователи и роли", null, (_, _) => OpenSection(() => new FormUsers(_ctx)));
            mAdm.DropDownItems.Add("Журнал аудита", null, (_, _) => OpenSection(() => new FormAudit(_ctx)));
            menu.Items.Add(mAdm);
        }

        var mSys = new ToolStripMenuItem("Система");
        mSys.DropDownItems.Add("Выход", null, (_, _) => Close());
        menu.Items.Add(mSys);

        MainMenuStrip = menu;
        return menu;
    }

    private void BuildNavigation()
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        flow.Controls.Add(new Label
        {
            Text = "РАЗДЕЛЫ СИСТЕМЫ",
            Font = UiStyle.BoldFont,
            ForeColor = UiStyle.AccentColor,
            Width = 182,
            Height = 26,
            TextAlign = ContentAlignment.MiddleLeft
        });

        AddNavButton(flow, "Сводка", ShowDashboard);
        AddNavButton(flow, "Сотрудники", () => OpenSection(() => new FormEmployees(_ctx)));
        AddNavButton(flow, "Подразделения", () => OpenSection(() => new FormDepartments(_ctx)));
        AddNavButton(flow, "Должности", () => OpenSection(() => new FormPositions(_ctx)));
        AddNavButton(flow, "Штатное расписание", () => OpenSection(() => new FormStaffing(_ctx)));
        AddNavButton(flow, "Приказы", () => OpenSection(() => new FormOrders(_ctx)));
        AddNavButton(flow, "График отпусков", () => OpenSection(() => new FormVacations(_ctx)));
        AddNavButton(flow, "Табель", () => OpenSection(() => new FormTimesheet(_ctx)));
        AddNavButton(flow, "Отчёты", () => OpenSection(() => new FormReports(_ctx)));

        if (_ctx.Auth.IsAdmin)
        {
            flow.Controls.Add(new Label
            {
                Text = "АДМИНИСТРИРОВАНИЕ",
                Font = UiStyle.BoldFont,
                ForeColor = UiStyle.AccentColor,
                Width = 182,
                Height = 28,
                Padding = new Padding(0, 8, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            });
            AddNavButton(flow, "Пользователи", () => OpenSection(() => new FormUsers(_ctx)));
            AddNavButton(flow, "Журнал аудита", () => OpenSection(() => new FormAudit(_ctx)));
        }

        _navPanel.Controls.Add(flow);
    }

    private static void AddNavButton(FlowLayoutPanel flow, string text, Action onClick)
    {
        var btn = UiStyle.CreateButton(text, 182);
        btn.TextAlign = ContentAlignment.MiddleLeft;
        btn.Padding = new Padding(8, 0, 0, 0);
        btn.Margin = new Padding(0, 0, 0, 5);
        btn.Click += (_, _) => onClick();
        flow.Controls.Add(btn);
    }

    private void BuildStatusStrip()
    {
        var u = _ctx.Auth.CurrentUser;
        _lblUser.Text = $"Пользователь: {u?.Login ?? "—"}";
        _lblRole.Text = $" | Роль: {u?.RoleName ?? "—"}";
        if (!_ctx.Auth.CanEditHr)
            _lblRole.Text += " (только просмотр)";
        _lblDb.Text = $"БД: {Path.GetFileName(_ctx.Db.DbPath)} | {DateTime.Today:dd.MM.yyyy}";
        _statusStrip.Items.AddRange([_lblUser, _lblRole, _lblDb]);
    }

    private void ClearActiveChild()
    {
        if (_activeChild is not null)
        {
            _contentPanel.Controls.Remove(_activeChild);
            _activeChild.Dispose();
            _activeChild = null;
        }
        _contentPanel.Controls.Clear();
    }

    private void OpenSection(Func<Form> factory)
    {
        ClearActiveChild();
        var child = factory();
        child.TopLevel = false;
        child.FormBorderStyle = FormBorderStyle.None;
        child.Dock = DockStyle.Fill;
        _activeChild = child;
        _contentPanel.Controls.Add(child);
        child.Show();
    }

    /// <summary>Отображает стартовую сводку по кадровым показателям и последним приказам.</summary>
    public void ShowDashboard()
    {
        ClearActiveChild();
        var emps = _ctx.Employees.GetAll();
        var activeCount = emps.Count(e => e.Status == "Работает");
        var depts = _ctx.Departments.GetAll().Count;
        var staff = _ctx.Staffing.GetAll();
        var vacs = staff.Sum(s => s.Vacant);
        var orders = _ctx.Orders.GetAll();

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(new Label
        {
            Text = "Сводка по кадровому составу",
            Font = UiStyle.TitleFont,
            ForeColor = UiStyle.AccentColor,
            Dock = DockStyle.Fill
        }, 0, 0);

        var cards = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
        cards.Controls.Add(CreateKpiCard("Работает сотрудников", activeCount.ToString(), $"Всего в базе: {emps.Count}"));
        cards.Controls.Add(CreateKpiCard("Подразделений", depts.ToString(), "Структура предприятия"));
        cards.Controls.Add(CreateKpiCard("Вакантных ставок", vacs.ToString("0.##"), $"Всего ставок: {staff.Sum(s => s.Units):0.##}"));
        cards.Controls.Add(CreateKpiCard("Кадровых приказов", orders.Count.ToString(), $"Год: {DateTime.Today.Year}"));
        root.Controls.Add(cards, 0, 1);

        var recentPanel = new GroupBox { Text = "Последние кадровые приказы", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var grid = UiStyle.CreateGrid();
        grid.AutoGenerateColumns = false;
        grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "№ приказа", DataPropertyName = nameof(HrOrder.Number), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Дата", DataPropertyName = nameof(HrOrder.OrderDate), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Тип", DataPropertyName = nameof(HrOrder.TypeRu), FillWeight = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Сотрудник", DataPropertyName = nameof(HrOrder.EmployeeName), FillWeight = 160 },
            new DataGridViewTextBoxColumn { HeaderText = "Причина", DataPropertyName = nameof(HrOrder.Reason), FillWeight = 180 }
        );
        grid.DataSource = orders.Take(10).ToList();
        recentPanel.Controls.Add(grid);
        root.Controls.Add(recentPanel, 0, 2);

        _contentPanel.Controls.Add(root);
    }

    private static Panel CreateKpiCard(string title, string value, string hint)
    {
        var card = new Panel
        {
            Width = 225,
            Height = 92,
            BackColor = UiStyle.PanelBg,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 12, 8),
            Padding = new Padding(12, 8, 12, 8)
        };
        card.Controls.Add(new Label { Text = value, Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = UiStyle.AccentColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });
        card.Controls.Add(new Label { Text = title, ForeColor = Color.DimGray, Dock = DockStyle.Top, Height = 20 });
        card.Controls.Add(new Label { Text = hint, ForeColor = Color.Gray, Dock = DockStyle.Bottom, Height = 18, Font = new Font("Segoe UI", 8.5f) });
        return card;
    }
}
