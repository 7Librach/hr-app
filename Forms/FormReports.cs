using System.Drawing.Printing;
using HrApp.Services;

namespace HrApp.Forms;

/// <summary>Формирование кадровых отчётов, просмотр на экране, печать и экспорт в HTML/CSV.</summary>
public sealed class FormReports : Form
{
    private readonly AppContextServices _ctx;
    private readonly ComboBox _cmbType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 105 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 105 };
    private readonly NumericUpDown _numYear = new() { Minimum = 2020, Maximum = 2035, Value = DateTime.Today.Year, Width = 72 };
    private readonly ComboBox _cmbMonth = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 105 };
    private readonly Button _btnBuild = UiStyle.CreateButton("Сформировать", 120, primary: true);
    private readonly Button _btnHtml = UiStyle.CreateButton("Экспорт HTML", 115);
    private readonly Button _btnCsv = UiStyle.CreateButton("Экспорт CSV", 110);
    private readonly Button _btnPrint = UiStyle.CreateButton("Печать", 90);
    private readonly Label _lblHeader = new() { Dock = DockStyle.Top, Height = 30, Padding = new Padding(10, 6, 10, 0), Font = UiStyle.BoldFont, ForeColor = UiStyle.AccentColor };
    private readonly DataGridView _grid = UiStyle.CreateGrid();

    private ReportData? _current;
    private int _printRowIndex;

    public FormReports(AppContextServices ctx)
    {
        _ctx = ctx;
        UiStyle.ApplyForm(this, "Кадровые отчёты", 1120, 640);

        _cmbType.Items.AddRange([
            "Список сотрудников",
            "Штатное расписание (Т-3)",
            "График отпусков (Т-7)",
            "Табель рабочего времени (Т-13)",
            "Движение кадров за период"
        ]);
        _cmbType.SelectedIndex = 0;

        _cmbMonth.Items.AddRange([
            "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь",
            "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь"
        ]);
        _cmbMonth.SelectedIndex = DateTime.Today.Month - 1;
        _dtFrom.Value = new DateTime(DateTime.Today.Year, 1, 1);
        _dtTo.Value = DateTime.Today;

        var top = UiStyle.CreateTopBar();
        top.Controls.Add(new Label { Text = "Отчёт:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        top.Controls.Add(_cmbType);
        top.Controls.Add(new Label { Text = "Год:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_numYear);
        top.Controls.Add(new Label { Text = "Месяц:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_cmbMonth);
        top.Controls.Add(new Label { Text = "Период с:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_dtFrom);
        top.Controls.Add(new Label { Text = "по:", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        top.Controls.Add(_dtTo);
        top.Controls.Add(_btnBuild);
        top.Controls.Add(_btnHtml);
        top.Controls.Add(_btnCsv);
        top.Controls.Add(_btnPrint);

        _cmbType.SelectedIndexChanged += (_, _) => { UpdateParamControls(); BuildReport(); };
        _btnBuild.Click += (_, _) => BuildReport();
        _btnHtml.Click += OnExportHtml;
        _btnCsv.Click += OnExportCsv;
        _btnPrint.Click += OnPrint;

        Controls.Add(_grid);
        Controls.Add(_lblHeader);
        Controls.Add(top);

        UpdateParamControls();
        BuildReport();
    }

    private void UpdateParamControls()
    {
        int idx = _cmbType.SelectedIndex;
        _numYear.Enabled = idx is 2 or 3;
        _cmbMonth.Enabled = idx == 3;
        _dtFrom.Enabled = idx == 4;
        _dtTo.Enabled = idx == 4;
    }

    private void BuildReport()
    {
        _current = _cmbType.SelectedIndex switch
        {
            0 => _ctx.Reports.BuildEmployeesReport(),
            1 => _ctx.Reports.BuildStaffingReport(),
            2 => _ctx.Reports.BuildVacationsReport((int)_numYear.Value),
            3 => _ctx.Reports.BuildTimesheetReport((int)_numYear.Value, _cmbMonth.SelectedIndex + 1),
            4 => _ctx.Reports.BuildMovementReport(_dtFrom.Value.ToString("yyyy-MM-dd"), _dtTo.Value.ToString("yyyy-MM-dd")),
            _ => _ctx.Reports.BuildEmployeesReport()
        };

        _lblHeader.Text = $"{_current.Title} — {_current.Subtitle}";
        _grid.Columns.Clear();
        _grid.Rows.Clear();
        foreach (var col in _current.Columns)
            _grid.Columns.Add(col, col);
        foreach (var row in _current.Rows)
            _grid.Rows.Add(row);
    }

    private void OnExportHtml(object? sender, EventArgs e)
    {
        if (_current is null) return;
        using var dlg = new SaveFileDialog { Filter = "HTML-документ (*.html)|*.html", FileName = "report.html" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _ctx.Reports.ExportHtml(_current, dlg.FileName);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "EXPORT_HTML", "reports");
        MessageBox.Show($"Отчёт сохранён: {dlg.FileName}", "Экспорт HTML", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnExportCsv(object? sender, EventArgs e)
    {
        if (_current is null) return;
        using var dlg = new SaveFileDialog { Filter = "CSV (UTF-8 BOM) (*.csv)|*.csv", FileName = "report.csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _ctx.Reports.ExportCsv(_current, dlg.FileName);
        _ctx.Audit.Log(_ctx.Auth.CurrentUser!.Id, "EXPORT_CSV", "reports");
        MessageBox.Show($"Отчёт сохранён: {dlg.FileName}", "Экспорт CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnPrint(object? sender, EventArgs e)
    {
        if (_current is null) return;
        _printRowIndex = 0;
        using var doc = new PrintDocument { DocumentName = _current.Title };
        doc.DefaultPageSettings.Landscape = true;
        doc.PrintPage += OnPrintPage;
        using var preview = new PrintPreviewDialog { Document = doc, Width = 960, Height = 640 };
        preview.ShowDialog(this);
    }

    private void OnPrintPage(object? sender, PrintPageEventArgs e)
    {
        if (_current is null || e.Graphics is null) return;
        var g = e.Graphics;
        var bounds = e.MarginBounds;
        float y = bounds.Top;

        g.DrawString(_current.Title, UiStyle.TitleFont, Brushes.Black, bounds.Left, y);
        y += 24;
        g.DrawString(_current.Subtitle, UiStyle.BaseFont, Brushes.DimGray, bounds.Left, y);
        y += 24;

        int cols = Math.Max(1, _current.Columns.Length);
        float colW = (float)bounds.Width / cols;
        using var pen = new Pen(Color.Gray);

        // Заголовки таблицы
        for (int c = 0; c < cols; c++)
        {
            var rect = new RectangleF(bounds.Left + c * colW, y, colW, 22);
            g.FillRectangle(Brushes.LightSteelBlue, rect);
            g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            g.DrawString(_current.Columns[c], UiStyle.BoldFont, Brushes.Black, rect);
        }
        y += 22;

        // Строки таблицы
        while (_printRowIndex < _current.Rows.Count)
        {
            if (y + 20 > bounds.Bottom)
            {
                e.HasMorePages = true;
                return;
            }
            var row = _current.Rows[_printRowIndex];
            for (int c = 0; c < cols; c++)
            {
                var rect = new RectangleF(bounds.Left + c * colW, y, colW, 20);
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
                string val = c < row.Length ? row[c] : "";
                g.DrawString(val, UiStyle.BaseFont, Brushes.Black, rect);
            }
            y += 20;
            _printRowIndex++;
        }
        e.HasMorePages = false;
    }
}
