using ClosedXML.Excel;
using NineTapTour.Core.Export;
using NineTapTour.Core.QueryPlayground;
using NineTapTour.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace NineTapTour.Forms;

/// <summary>
/// Build-your-own reports without SQL: pick what to report on, the columns, conditions,
/// grouping with totals and sorting, then run and export. Read-only.
/// </summary>
public class FrmQueryPlayground : Form
{
    private const string BlankReport = "(blank report)";
    private const string SavedPrefix = "Saved: ";
    private const string ExamplePrefix = "Example: ";

    private readonly IQueryPlaygroundService playgroundService;
    private readonly IFormFactory formFactory;

    private ComboBox cbxStartFrom;
    private ComboBox cbxSource;
    private Label lblSourceDescription;
    private CheckedListBox clbColumns;
    private DataGridView dgvFilters;
    private CheckedListBox clbGroupBy;
    private DataGridView dgvTotals;
    private ComboBox cbxSortBy;
    private CheckBox cbSortDescending;
    private NumericUpDown nudTop;
    private Button btnRun;
    private Button btnExport;
    private Button btnSave;
    private Button btnDeleteSaved;
    private Button btnAdvanced;
    private Label lblDescription;
    private DataGridView dgvResults;
    private Label lblStatus;

    // Stops change events from rebuilding the screen while a report is being loaded into it
    private bool loading;
    private string resultTitle = "Custom Report";

    public FrmQueryPlayground(IQueryPlaygroundService playgroundService, IFormFactory formFactory)
    {
        this.playgroundService = playgroundService;
        this.formFactory = formFactory;
        BuildLayout();
        Load += FrmQueryPlayground_Load;
    }

    private PlaygroundSource CurrentSource => (PlaygroundSource)cbxSource.SelectedItem ?? PlaygroundSources.Entries;

    #region Layout

    private void BuildLayout()
    {
        Text = "Query Playground";
        ClientSize = new Size(1200, 780);
        MinimumSize = new Size(1000, 600);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9F);

        Controls.Add(new Label { Text = "Start from:", Location = new Point(12, 16), AutoSize = true });
        cbxStartFrom = new ComboBox { Location = new Point(95, 12), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
        cbxStartFrom.SelectedIndexChanged += CbxStartFrom_SelectedIndexChanged;
        btnSave = new Button { Text = "Save Report...", Location = new Point(465, 10), Size = new Size(110, 27) };
        btnSave.Click += BtnSave_Click;
        btnDeleteSaved = new Button { Text = "Delete Saved", Location = new Point(580, 10), Size = new Size(100, 27), Enabled = false };
        btnDeleteSaved.Click += BtnDeleteSaved_Click;
        btnAdvanced = new Button { Text = "Advanced (SQL)...", Location = new Point(1058, 10), Size = new Size(130, 27), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        btnAdvanced.Click += BtnAdvanced_Click;
        Controls.AddRange([cbxStartFrom, btnSave, btnDeleteSaved, btnAdvanced]);

        Controls.Add(new Label { Text = "Report on:", Location = new Point(12, 50), AutoSize = true });
        cbxSource = new ComboBox { Location = new Point(95, 46), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        cbxSource.Items.AddRange([.. PlaygroundSources.All]);
        cbxSource.SelectedIndexChanged += CbxSource_SelectedIndexChanged;
        lblSourceDescription = new Label { Location = new Point(305, 50), AutoSize = true, ForeColor = SystemColors.GrayText };
        Controls.AddRange([cbxSource, lblSourceDescription]);

        // 1. Columns
        GroupBox grpColumns = new() { Text = "1. Columns to show", Location = new Point(12, 80), Size = new Size(220, 270) };
        clbColumns = new CheckedListBox { Location = new Point(10, 22), Size = new Size(200, 205), CheckOnClick = true, IntegralHeight = false };
        clbColumns.ItemCheck += (_, _) => BeginInvoke(QueryChanged);
        grpColumns.Controls.Add(clbColumns);
        grpColumns.Controls.Add(new Label { Text = "None ticked shows them all.", Location = new Point(10, 235), AutoSize = true, ForeColor = SystemColors.GrayText });
        Controls.Add(grpColumns);

        // 2. Conditions
        GroupBox grpFilters = new() { Text = "2. Only include rows where... (all must match)", Location = new Point(240, 80), Size = new Size(450, 270) };
        dgvFilters = NewEditGrid(new Point(10, 22), new Size(430, 238));
        dgvFilters.Columns.Add(new DataGridViewComboBoxColumn { Name = "Field", HeaderText = "Column", FlatStyle = FlatStyle.Flat, Width = 150 });
        dgvFilters.Columns.Add(new DataGridViewComboBoxColumn { Name = "Operator", HeaderText = "Condition", FlatStyle = FlatStyle.Flat, Width = 120 });
        dgvFilters.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        dgvFilters.CellValueChanged += DgvFilters_CellValueChanged;
        dgvFilters.DefaultValuesNeeded += (_, e) => e.Row.Cells["Operator"].Value = PlaygroundText.Describe(PlaygroundOperator.Is);
        grpFilters.Controls.Add(dgvFilters);
        Controls.Add(grpFilters);

        // 3. Group and total
        GroupBox grpGroup = new() { Text = "3. Group and total (optional)", Location = new Point(698, 80), Size = new Size(300, 270) };
        grpGroup.Controls.Add(new Label { Text = "One row for each different:", Location = new Point(10, 22), AutoSize = true });
        clbGroupBy = new CheckedListBox { Location = new Point(10, 40), Size = new Size(280, 92), CheckOnClick = true, IntegralHeight = false };
        clbGroupBy.ItemCheck += (_, _) => BeginInvoke(QueryChanged);
        grpGroup.Controls.Add(clbGroupBy);
        grpGroup.Controls.Add(new Label { Text = "With these totals:", Location = new Point(10, 138), AutoSize = true });
        dgvTotals = NewEditGrid(new Point(10, 156), new Size(280, 104));
        dgvTotals.Columns.Add(new DataGridViewComboBoxColumn
        {
            Name = "Function", HeaderText = "Total", FlatStyle = FlatStyle.Flat, Width = 120,
            DataSource = Enum.GetValues<PlaygroundTotalFunction>().Select(PlaygroundText.Describe).ToList()
        });
        dgvTotals.Columns.Add(new DataGridViewComboBoxColumn { Name = "Field", HeaderText = "Of column", FlatStyle = FlatStyle.Flat, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        dgvTotals.CellValueChanged += (_, _) => QueryChanged();
        grpGroup.Controls.Add(dgvTotals);
        Controls.Add(grpGroup);

        // 4. Sort and run
        GroupBox grpRun = new() { Text = "4. Sort and run", Location = new Point(1006, 80), Size = new Size(182, 270) };
        grpRun.Controls.Add(new Label { Text = "Sort by:", Location = new Point(10, 24), AutoSize = true });
        cbxSortBy = new ComboBox { Location = new Point(10, 42), Width = 162, DropDownStyle = ComboBoxStyle.DropDownList };
        cbxSortBy.SelectedIndexChanged += (_, _) => QueryChanged();
        cbSortDescending = new CheckBox { Text = "Highest / newest first", Location = new Point(10, 70), AutoSize = true };
        cbSortDescending.CheckedChanged += (_, _) => QueryChanged();
        grpRun.Controls.Add(new Label { Text = "Show top (0 = all):", Location = new Point(10, 100), AutoSize = true });
        nudTop = new NumericUpDown { Location = new Point(10, 118), Width = 80, Maximum = 100000 };
        nudTop.ValueChanged += (_, _) => QueryChanged();
        btnRun = new Button { Text = "Run Report", Location = new Point(10, 160), Size = new Size(162, 40), Font = new Font(Font, FontStyle.Bold) };
        btnRun.Click += BtnRun_Click;
        btnExport = new Button { Text = "Export to Excel", Location = new Point(10, 210), Size = new Size(162, 32), Enabled = false };
        btnExport.Click += BtnExport_Click;
        grpRun.Controls.AddRange([cbxSortBy, cbSortDescending, nudTop, btnRun, btnExport]);
        Controls.Add(grpRun);
        AcceptButton = btnRun;

        lblDescription = new Label
        {
            Location = new Point(12, 358), Size = new Size(1176, 36),
            Font = new Font(Font, FontStyle.Italic), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        Controls.Add(lblDescription);

        dgvResults = new DataGridView
        {
            Location = new Point(12, 398), Size = new Size(1176, 350),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
            BackgroundColor = SystemColors.Window
        };
        Controls.Add(dgvResults);

        lblStatus = new Label { Location = new Point(12, 754), AutoSize = true, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
        Controls.Add(lblStatus);
    }

    private static DataGridView NewEditGrid(Point location, Size size)
    {
        DataGridView grid = new()
        {
            Location = location, Size = size, AllowUserToAddRows = true, AllowUserToDeleteRows = true,
            RowHeadersWidth = 24, BackgroundColor = SystemColors.Window,
            EditMode = DataGridViewEditMode.EditOnEnter
        };
        // Commit combo box picks straight away so the screen updates as soon as one is chosen
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
            {
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };
        grid.UserDeletedRow += (_, _) => (grid.FindForm() as FrmQueryPlayground)?.QueryChanged();
        // A loaded value missing from a list is shown blank rather than raising an error dialog
        grid.DataError += (_, e) => e.ThrowException = false;
        return grid;
    }

    #endregion

    #region Loading and building queries

    private void FrmQueryPlayground_Load(object sender, EventArgs e)
    {
        RefreshStartFrom(null);
        cbxStartFrom.SelectedIndex = 0;
    }

    private void RefreshStartFrom(string selectName)
    {
        loading = true;
        cbxStartFrom.Items.Clear();
        cbxStartFrom.Items.Add(BlankReport);
        foreach (PlaygroundQuery saved in playgroundService.LoadSaved())
        {
            cbxStartFrom.Items.Add(SavedPrefix + saved.Name);
        }
        foreach (PlaygroundQuery example in playgroundService.Examples)
        {
            cbxStartFrom.Items.Add(ExamplePrefix + example.Name);
        }
        loading = false;

        if (selectName != null)
        {
            cbxStartFrom.SelectedItem = SavedPrefix + selectName;
        }
    }

    private void CbxStartFrom_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (loading)
        {
            return;
        }

        string choice = cbxStartFrom.SelectedItem as string ?? BlankReport;
        btnDeleteSaved.Enabled = choice.StartsWith(SavedPrefix);

        PlaygroundQuery query;
        if (choice.StartsWith(SavedPrefix))
        {
            string name = choice[SavedPrefix.Length..];
            query = playgroundService.LoadSaved().FirstOrDefault(q => q.Name == name) ?? new PlaygroundQuery();
        }
        else if (choice.StartsWith(ExamplePrefix))
        {
            string name = choice[ExamplePrefix.Length..];
            query = playgroundService.Examples.First(q => q.Name == name);
        }
        else
        {
            query = new PlaygroundQuery { Source = CurrentSource.Name };
        }

        LoadQuery(query);
    }

    private void CbxSource_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (loading)
        {
            return;
        }
        PopulateFieldLists();
        QueryChanged();
    }

    /// <summary>
    /// Fills every column list on the screen from the chosen data set.
    /// </summary>
    private void PopulateFieldLists()
    {
        PlaygroundSource source = CurrentSource;
        lblSourceDescription.Text = source.Description;

        List<string> labels = [.. source.Fields.Select(f => f.Label)];
        clbColumns.Items.Clear();
        clbColumns.Items.AddRange([.. labels]);
        clbGroupBy.Items.Clear();
        clbGroupBy.Items.AddRange([.. labels]);

        dgvFilters.Rows.Clear();
        ((DataGridViewComboBoxColumn)dgvFilters.Columns["Field"]).DataSource = labels;
        ((DataGridViewComboBoxColumn)dgvFilters.Columns["Operator"]).DataSource =
            Enum.GetValues<PlaygroundOperator>().Select(PlaygroundText.Describe).ToList();

        dgvTotals.Rows.Clear();
        ((DataGridViewComboBoxColumn)dgvTotals.Columns["Field"]).DataSource = new List<string> { "" }.Concat(labels).ToList();
    }

    private void LoadQuery(PlaygroundQuery query)
    {
        loading = true;
        try
        {
            cbxSource.SelectedItem = PlaygroundSources.Find(query.Source) ?? PlaygroundSources.Entries;
            PopulateFieldLists();
            PlaygroundSource source = CurrentSource;

            string Label(string key) => source.FindField(key)?.Label ?? key;

            foreach (string column in query.Columns)
            {
                int index = clbColumns.Items.IndexOf(Label(column));
                if (index >= 0)
                {
                    clbColumns.SetItemChecked(index, true);
                }
            }
            foreach (string group in query.GroupBy)
            {
                int index = clbGroupBy.Items.IndexOf(Label(group));
                if (index >= 0)
                {
                    clbGroupBy.SetItemChecked(index, true);
                }
            }
            foreach (PlaygroundFilter filter in query.Filters)
            {
                dgvFilters.Rows.Add(Label(filter.Field), PlaygroundText.Describe(filter.Operator), filter.Value);
            }
            foreach (PlaygroundTotal total in query.Totals)
            {
                dgvTotals.Rows.Add(PlaygroundText.Describe(total.Function), PlaygroundText.NeedsField(total.Function) ? Label(total.Field) : "");
            }

            RefreshSortChoices(query);
            cbxSortBy.SelectedItem = Label(query.SortBy);
            if (cbxSortBy.SelectedIndex < 0)
            {
                cbxSortBy.SelectedIndex = 0;
            }
            cbSortDescending.Checked = query.SortDescending;
            nudTop.Value = Math.Min(nudTop.Maximum, Math.Max(0, query.Top));
        }
        finally
        {
            loading = false;
        }
        QueryChanged();
    }

    /// <summary>
    /// Reads the screen into a query.
    /// </summary>
    private PlaygroundQuery BuildQuery()
    {
        PlaygroundSource source = CurrentSource;
        string Key(string label) => source.FindField(label)?.Key ?? label;

        PlaygroundQuery query = new()
        {
            Source = source.Name,
            Columns = [.. clbColumns.CheckedItems.Cast<string>().Select(Key)],
            GroupBy = [.. clbGroupBy.CheckedItems.Cast<string>().Select(Key)],
            SortDescending = cbSortDescending.Checked,
            Top = (int)nudTop.Value,
        };

        foreach (DataGridViewRow row in dgvFilters.Rows)
        {
            if (row.IsNewRow || row.Cells["Field"].Value is not string field || field.Length == 0)
            {
                continue;
            }
            query.Filters.Add(new PlaygroundFilter
            {
                Field = Key(field),
                Operator = ParseOperator(row.Cells["Operator"].Value as string),
                Value = row.Cells["Value"].Value as string ?? "",
            });
        }

        foreach (DataGridViewRow row in dgvTotals.Rows)
        {
            if (row.IsNewRow || row.Cells["Function"].Value is not string function || function.Length == 0)
            {
                continue;
            }
            PlaygroundTotalFunction parsed = Enum.GetValues<PlaygroundTotalFunction>().First(f => PlaygroundText.Describe(f) == function);
            query.Totals.Add(new PlaygroundTotal
            {
                Function = parsed,
                Field = PlaygroundText.NeedsField(parsed) ? Key(row.Cells["Field"].Value as string ?? "") : "",
            });
        }

        string sort = cbxSortBy.SelectedItem as string ?? "";
        query.SortBy = sort == "(none)" ? "" : query.IsSummary ? sort : Key(sort);
        return query;
    }

    private static PlaygroundOperator ParseOperator(string text) =>
        Enum.GetValues<PlaygroundOperator>().FirstOrDefault(o => PlaygroundText.Describe(o) == text);

    /// <summary>
    /// Sort choices are every column for a plain list, or the result columns for a summary.
    /// </summary>
    private void RefreshSortChoices(PlaygroundQuery query)
    {
        PlaygroundSource source = CurrentSource;
        List<string> choices = query.IsSummary
            ? PlaygroundEngine.OutputColumns(source, query)
            : [.. source.Fields.Select(f => f.Label)];

        string selected = cbxSortBy.SelectedItem as string;
        bool wasLoading = loading;
        loading = true;
        cbxSortBy.Items.Clear();
        cbxSortBy.Items.Add("(none)");
        cbxSortBy.Items.AddRange([.. choices]);
        cbxSortBy.SelectedItem = selected != null && choices.Contains(selected) ? selected : "(none)";
        loading = wasLoading;
    }

    /// <summary>
    /// Keeps the sort list and the plain-English description in step with the screen.
    /// </summary>
    private void QueryChanged()
    {
        if (loading)
        {
            return;
        }
        PlaygroundQuery query = BuildQuery();
        RefreshSortChoices(query);
        query = BuildQuery();
        lblDescription.Text = PlaygroundText.Describe(CurrentSource, query);
    }

    private void DgvFilters_CellValueChanged(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            return;
        }

        // Picking a column limits the conditions to ones that make sense for it
        if (dgvFilters.Columns[e.ColumnIndex].Name == "Field")
        {
            DataGridViewRow row = dgvFilters.Rows[e.RowIndex];
            PlaygroundField field = CurrentSource.FindField(row.Cells["Field"].Value as string);
            if (field != null)
            {
                List<string> allowed = [.. PlaygroundEngine.AllowedOperators(field.Type).Select(PlaygroundText.Describe)];
                DataGridViewComboBoxCell operatorCell = (DataGridViewComboBoxCell)row.Cells["Operator"];
                string current = operatorCell.Value as string;
                operatorCell.DataSource = allowed;
                operatorCell.Value = allowed.Contains(current) ? current : allowed[0];
                if (field.Type == PlaygroundFieldType.YesNo && string.IsNullOrEmpty(row.Cells["Value"].Value as string))
                {
                    row.Cells["Value"].Value = "Yes";
                }
            }
        }
        QueryChanged();
    }

    #endregion

    #region Run, export, save

    private void BtnRun_Click(object sender, EventArgs e)
    {
        dgvFilters.EndEdit();
        dgvTotals.EndEdit();
        PlaygroundQuery query = BuildQuery();
        lblDescription.Text = PlaygroundText.Describe(CurrentSource, query);

        PlaygroundResult result;
        Cursor = Cursors.WaitCursor;
        try
        {
            result = playgroundService.Run(query);
        }
        catch (Exception ex)
        {
            MessageBox.Show("The report could not be run:\n" + ex.Message, "Query Playground", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        if (!result.Succeeded)
        {
            MessageBox.Show(result.Error, "Check the report", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        dgvResults.DataSource = result.Table;
        FormatResults(query);
        resultTitle = cbxStartFrom.SelectedItem is string start && start != BlankReport
            ? start.Replace(SavedPrefix, "").Replace(ExamplePrefix, "")
            : "Custom Report";

        int rows = result.Table!.Rows.Count;
        lblStatus.Text = result.Truncated
            ? $"Showing the first {rows:N0} rows. Add a condition or a \"Show top\" number to narrow it down."
            : $"{rows:N0} row{(rows == 1 ? "" : "s")}.";
        btnExport.Enabled = rows > 0;
    }

    /// <summary>
    /// Shows money as dollars and dates without times.
    /// </summary>
    private void FormatResults(PlaygroundQuery query)
    {
        PlaygroundSource source = CurrentSource;
        HashSet<string> moneyColumns = [.. source.Fields.Where(f => f.Type == PlaygroundFieldType.Money).Select(f => f.Label)];
        foreach (PlaygroundTotal total in query.Totals)
        {
            if (total.Function is PlaygroundTotalFunction.Sum or PlaygroundTotalFunction.Average
                or PlaygroundTotalFunction.Highest or PlaygroundTotalFunction.Lowest
                && source.FindField(total.Field)?.Type == PlaygroundFieldType.Money)
            {
                moneyColumns.Add(PlaygroundText.TotalLabel(source, total));
            }
        }

        foreach (DataGridViewColumn column in dgvResults.Columns)
        {
            if (moneyColumns.Contains(column.Name))
            {
                column.DefaultCellStyle.Format = "C2";
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (column.ValueType == typeof(DateTime))
            {
                column.DefaultCellStyle.Format = "d";
            }
            else if (column.ValueType == typeof(decimal))
            {
                column.DefaultCellStyle.Format = "#,##0.##";
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private void BtnExport_Click(object sender, EventArgs e)
    {
        if (dgvResults.DataSource is not DataTable table || table.Rows.Count == 0)
        {
            MessageBox.Show("Run a report before exporting.");
            return;
        }

        try
        {
            using XLWorkbook workbook = new();
            IXLWorksheet ws = workbook.Worksheets.Add("Report");
            ws.Cell(1, 1).Value = "9 Tap Tour Report";
            ws.Cell(1, 1).Style.Font.SetBold();
            ws.Cell(2, 1).Value = lblDescription.Text;

            const int HEADER_ROW = 4;
            for (int col = 0; col < dgvResults.Columns.Count; col++)
            {
                IXLCell header = ws.Cell(HEADER_ROW, col + 1);
                header.Value = dgvResults.Columns[col].HeaderText;
                header.Style.Font.SetBold();
            }

            for (int row = 0; row < table.Rows.Count; row++)
            {
                for (int col = 0; col < dgvResults.Columns.Count; col++)
                {
                    object value = table.Rows[row][col];
                    IXLCell cell = ws.Cell(HEADER_ROW + 1 + row, col + 1);
                    cell.Value = value == DBNull.Value ? Blank.Value : XLCellValue.FromObject(value);
                    string format = dgvResults.Columns[col].DefaultCellStyle.Format;
                    if (format == "C2")
                    {
                        cell.Style.NumberFormat.Format = "$#,##0.00";
                    }
                    else if (value is DateTime)
                    {
                        cell.Style.DateFormat.Format = "m/d/yyyy";
                    }
                }
            }
            ws.Columns().AdjustToContents();

            string safeTitle = string.Join("_", resultTitle.Split(System.IO.Path.GetInvalidFileNameChars()));
            using SaveFileDialog saveFile = new()
            {
                Filter = FileHelper.GetExcelFilterStringForFileDialogs(),
                FileName = safeTitle + ".xlsx"
            };
            if (saveFile.ShowDialog() == DialogResult.OK)
            {
                workbook.SaveAs(saveFile.FileName);
                MessageBox.Show("Excel file created, you can find the file at: " + saveFile.FileName);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("An error occurred during the export process:\n" + ex.Message,
                "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnSave_Click(object sender, EventArgs e)
    {
        dgvFilters.EndEdit();
        dgvTotals.EndEdit();
        PlaygroundQuery query = BuildQuery();

        string current = cbxStartFrom.SelectedItem as string ?? "";
        string suggested = current.StartsWith(SavedPrefix) ? current[SavedPrefix.Length..]
            : current.StartsWith(ExamplePrefix) ? current[ExamplePrefix.Length..] + " (mine)"
            : "";
        string name = PromptForName(suggested);
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        string error = PlaygroundEngine.Validate(CurrentSource, query);
        if (error != null)
        {
            MessageBox.Show(error, "Check the report", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        query.Name = name.Trim();
        playgroundService.Save(query);
        RefreshStartFrom(query.Name);
        lblStatus.Text = $"Saved \"{query.Name}\".";
    }

    private void BtnDeleteSaved_Click(object sender, EventArgs e)
    {
        if (cbxStartFrom.SelectedItem is not string choice || !choice.StartsWith(SavedPrefix))
        {
            return;
        }
        string name = choice[SavedPrefix.Length..];
        if (MessageBox.Show($"Delete the saved report \"{name}\"?", "Delete Saved Report",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }
        playgroundService.DeleteSaved(name);
        RefreshStartFrom(null);
        cbxStartFrom.SelectedIndex = 0;
    }

    /// <summary>
    /// Opens the screen for running SQL that the CPTC team has written, for reports the playground can't make.
    /// </summary>
    private void BtnAdvanced_Click(object sender, EventArgs e)
    {
        using FrmAdvancedSqlReport advanced = formFactory.Create<FrmAdvancedSqlReport>();
        advanced.ShowDialog(this);
    }

    private string PromptForName(string suggested)
    {
        using Form prompt = new()
        {
            Text = "Save Report", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(360, 110), MaximizeBox = false, MinimizeBox = false, Font = Font
        };
        TextBox txtName = new() { Text = suggested, Location = new Point(12, 36), Width = 336 };
        Button btnOk = new() { Text = "Save", DialogResult = DialogResult.OK, Location = new Point(192, 72), Width = 75 };
        Button btnCancel = new() { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(273, 72), Width = 75 };
        prompt.Controls.AddRange([new Label { Text = "Name for this report:", Location = new Point(12, 14), AutoSize = true }, txtName, btnOk, btnCancel]);
        prompt.AcceptButton = btnOk;
        prompt.CancelButton = btnCancel;
        return prompt.ShowDialog(this) == DialogResult.OK ? txtName.Text : null;
    }

    #endregion
}
