using HrApp.Models;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Журнал аудита действий пользователей с фильтрацией по периоду дат.</summary>
public sealed class FormAudit : Form
{
    private readonly AppContextServices _ctx;
    private readonly DataGridView _grid = UiStyle.CreateGrid();
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly Button _btnApply = UiStyle.CreateButton("Показать", 105, primary: true);
    private readonly Button _btnReset = UiStyle.CreateButton("Все записи", 105);

    public FormAudit(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Журнал аудита", 980, 560);

        _dtFrom.Value = DateTime.Today.AddDays(-30);
        _dtTo.Value = DateTime.Today;

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Период с:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_dtFrom);
        top.Controls.Add(new Label { Text = "по:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_dtTo);
        top.Controls.Add(_btnApply);
        top.Controls.Add(_btnReset);

        _btnApply.Click += (_, _) => LoadData(_dtFrom.Value.ToString("yyyy-MM-dd"), _dtTo.Value.ToString("yyyy-MM-dd"));
        _btnReset.Click += (_, _) => LoadData(null, null);

        _grid.AutoGenerateColumns = false;
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "ID", DataPropertyName = nameof(AuditEntry.Id), FillWeight = 40 },
            new DataGridViewTextBoxColumn { HeaderText = "Дата и время", DataPropertyName = nameof(AuditEntry.Ts), FillWeight = 115 },
            new DataGridViewTextBoxColumn { HeaderText = "Пользователь", DataPropertyName = nameof(AuditEntry.UserLogin), FillWeight = 95 },
            new DataGridViewTextBoxColumn { HeaderText = "Действие", DataPropertyName = nameof(AuditEntry.Action), FillWeight = 125 },
            new DataGridViewTextBoxColumn { HeaderText = "Сущность", DataPropertyName = nameof(AuditEntry.Entity), FillWeight = 95 },
            new DataGridViewTextBoxColumn { HeaderText = "ID записи", DataPropertyName = nameof(AuditEntry.EntityId), FillWeight = 65 }
        );

        Controls.Add(_grid);
        Controls.Add(top);
        LoadData(null, null);
    }

    private void LoadData(string? from, string? to) =>
        _grid.DataSource = _ctx.Audit.GetEntries(from, to);
}
