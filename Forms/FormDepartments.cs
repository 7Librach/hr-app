using HrApp.Models;
using HrApp.Services;
using Microsoft.Data.Sqlite;

namespace HrApp.Forms;

/// <summary>Справочник подразделений предприятия в виде иерархического дерева.</summary>
public sealed class FormDepartments : Form
{
    private readonly AppContextServices _ctx;
    private readonly TreeView _tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
    private readonly TextBox _txtName = new() { Dock = DockStyle.Fill };
    private readonly ComboBox _cmbParent = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly Button _btnAdd = UiStyle.CreateButton("Добавить", 110, primary: true);
    private readonly Button _btnSave = UiStyle.CreateButton("Сохранить", 110);
    private readonly Button _btnDelete = UiStyle.CreateButton("Удалить", 110);
    private List<Department> _all = [];
    private Department? _selected;

    public FormDepartments(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Подразделения (отделы)", 860, 520);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 420,
            Padding = new Padding(8)
        };
        split.Panel1.Controls.Add(_tree);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(12)
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        right.Controls.Add(new Label { Text = "Параметры отдела", Font = UiStyle.BoldFont, AutoSize = true }, 0, 0);
        right.SetColumnSpan(right.Controls[0], 2);

        right.Controls.Add(new Label { Text = "Наименование:", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 1);
        right.Controls.Add(_txtName, 1, 1);
        right.Controls.Add(new Label { Text = "Вышестоящий:", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 2);
        right.Controls.Add(_cmbParent, 1, 2);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        btns.Controls.AddRange([_btnAdd, _btnSave, _btnDelete]);
        right.Controls.Add(btns, 0, 3);
        right.SetColumnSpan(btns, 2);

        bool canEdit = _ctx.Auth.CanEditHr;
        _txtName.ReadOnly = !canEdit;
        _cmbParent.Enabled = canEdit;
        btns.Visible = canEdit;

        split.Panel2.Controls.Add(right);
        Controls.Add(split);

        _tree.AfterSelect += OnTreeSelect;
        _btnAdd.Click += OnAdd;
        _btnSave.Click += OnSave;
        _btnDelete.Click += OnDelete;

        LoadTree();
    }

    private void LoadTree()
    {
        _all = _ctx.Departments.GetAll();
        _tree.BeginUpdate();
        _tree.Nodes.Clear();
        AddChildren(_tree.Nodes, null);
        _tree.ExpandAll();
        _tree.EndUpdate();

        var parents = new List<Department> { new() { Id = 0, Name = "(Корневое подразделение)" } };
        parents.AddRange(_all);
        _cmbParent.DataSource = parents;
        _cmbParent.DisplayMember = nameof(Department.Name);
        _cmbParent.ValueMember = nameof(Department.Id);

        if (_tree.Nodes.Count > 0)
            _tree.SelectedNode = _tree.Nodes[0];
    }

    private void AddChildren(TreeNodeCollection nodes, int? parentId)
    {
        foreach (var d in _all.Where(x => x.ParentId == parentId))
        {
            var node = new TreeNode(d.Name) { Tag = d };
            nodes.Add(node);
            AddChildren(node.Nodes, d.Id);
        }
    }

    private void OnTreeSelect(object? sender, TreeViewEventArgs e)
    {
        _selected = e.Node?.Tag as Department;
        if (_selected is null) return;
        _txtName.Text = _selected.Name;
        _cmbParent.SelectedValue = _selected.ParentId ?? 0;
    }

    private void OnAdd(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Введите наименование отдела.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            int? parentId = _cmbParent.SelectedValue is int p && p > 0 ? p : null;
            int id = _ctx.Departments.Add(new Department { Name = _txtName.Text.Trim(), ParentId = parentId });
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "CREATE_DEPT", "departments", id);
            LoadTree();
        }
        catch (SqliteException ex)
        {
            MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnSave(object? sender, EventArgs e)
    {
        if (_selected is null || string.IsNullOrWhiteSpace(_txtName.Text)) return;
        try
        {
            _selected.Name = _txtName.Text.Trim();
            _selected.ParentId = _cmbParent.SelectedValue is int p && p > 0 ? p : null;
            _ctx.Departments.Update(_selected);
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "UPDATE_DEPT", "departments", _selected.Id);
            LoadTree();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnDelete(object? sender, EventArgs e)
    {
        if (_selected is null) return;
        if (MessageBox.Show($"Удалить отдел «{_selected.Name}»?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            _ctx.Departments.Delete(_selected.Id);
            _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "DELETE_DEPT", "departments", _selected.Id);
            LoadTree();
        }
        catch (SqliteException)
        {
            MessageBox.Show("Нельзя удалить отдел, на который ссылаются сотрудники, штатное или подотделы.",
                "Ограничение целостности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
