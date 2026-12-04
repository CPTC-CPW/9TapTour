using ClosedXML.Excel;
using NineTapTour.Core.Export;
using NineTapTour.Core.QueryPlayground;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace NineTapTour.Forms;

/// <summary>
/// Runs a SELECT written by the CPTC team and shows the rows. The SQL is checked and run
/// read-only by <see cref="ISqlReportService"/>, so nothing here can change data.
/// </summary>
public class FrmAdvancedSqlReport : Form
{
    private const string Warning =
        "Advanced: this screen runs SQL code. Most reports can be made with the Query Playground instead. " +
        "If you can't get the report you want there, ask the CPTC team for help writing the SQL, then paste it below. " +
        "Only reports that read data can be run here; data cannot be updated, added or deleted through this screen.";

    // Excel can't hold more text than this in one cell
    private const int MaxExcelCellLength = 32767;

    private readonly ISqlReportService sqlReportService;

    private TextBox txtSql;
    private Button btnRun;
    private Button btnExport;
    private TreeView tvTables;
    private DataGridView dgvResults;
    private Label lblStatus;

    public FrmAdvancedSqlReport(ISqlReportService sqlReportService)
    {
        this.sqlReportService = sqlReportService;
        BuildLayout();
        Load += FrmAdvancedSqlReport_Load;
    }

    #region Layout

    private void BuildLayout()
    {
        Text = "Advanced Report (SQL)";
        ClientSize = new Size(1200, 780);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9F);
        KeyPreview = true;
        KeyDown += FrmAdvancedSqlReport_KeyDown;

        Label lblWarning = new()
        {
            Text = Warning,
            Dock = DockStyle.Fill,
            Padding = new Padding(4, 6, 8, 6),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Bold),
            ForeColor = SystemColors.InfoText,
        };
        PictureBox picWarning = new()
        {
            Dock = DockStyle.Left,
            Width = 48,
            Image = SystemIcons.Warning.ToBitmap(),
            SizeMode = PictureBoxSizeMode.CenterImage,
        };
        Panel pnlWarning = new()
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = SystemColors.Info,
            BorderStyle = BorderStyle.FixedSingle,
        };
        pnlWarning.Controls.Add(lblWarning);
        pnlWarning.Controls.Add(picWarning);

        // Top half: the SQL box with its buttons, and the list of tables beside it
        txtSql = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsReturn = true,
            AcceptsTab = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            Font = new Font(FontFamily.GenericMonospace, 10F),
            MaxLength = 0,
        };

        btnRun = new Button { Text = "Run (F5)", Size = new Size(110, 32), Font = new Font(Font, FontStyle.Bold) };
        btnRun.Click += (_, _) => RunReport();
        btnExport = new Button { Text = "Export to Excel", Size = new Size(130, 32), Enabled = false };
        btnExport.Click += BtnExport_Click;
        FlowLayoutPanel flpButtons = new() { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 4, 0, 0) };
        flpButtons.Controls.AddRange([btnRun, btnExport]);

        Label lblSql = new() { Text = "SQL to run (one SELECT):", Dock = DockStyle.Top, Height = 20 };
        Panel pnlSql = new() { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 4, 0) };
        pnlSql.Controls.Add(txtSql);
        pnlSql.Controls.Add(flpButtons);
        pnlSql.Controls.Add(lblSql);

        tvTables = new TreeView { Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        // The list is for reference only, so stop names being edited
        tvTables.BeforeLabelEdit += (_, e) => e.CancelEdit = true;
        Label lblTables = new() { Text = "Tables and columns:", Dock = DockStyle.Top, Height = 20 };
        Panel pnlTables = new() { Dock = DockStyle.Right, Width = 300, Padding = new Padding(4, 6, 8, 4) };
        pnlTables.Controls.Add(tvTables);
        pnlTables.Controls.Add(lblTables);

        // Bottom half: the results
        dgvResults = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
            BackgroundColor = SystemColors.Window
        };
        // Odd values (for example binary data) are shown blank rather than raising an error dialog
        dgvResults.DataError += (_, e) => e.ThrowException = false;
        lblStatus = new Label { Dock = DockStyle.Bottom, Height = 24, TextAlign = ContentAlignment.MiddleLeft };
        Panel pnlResults = new() { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4) };
        pnlResults.Controls.Add(dgvResults);
        pnlResults.Controls.Add(lblStatus);

        SplitContainer split = new()
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
        };
        split.Panel1.Controls.Add(pnlSql);
        split.Panel1.Controls.Add(pnlTables);
        split.Panel2.Controls.Add(pnlResults);

        // Docked controls added last are placed first, so the banner stays on top
        Controls.Add(split);
        Controls.Add(pnlWarning);

        Shown += (_, _) =>
        {
            split.SplitterDistance = 280;
            txtSql.Focus();
        };
    }

    #endregion

    private void FrmAdvancedSqlReport_Load(object sender, EventArgs e)
    {
        tvTables.BeginUpdate();
        try
        {
            foreach (SqlTableInfo table in sqlReportService.GetTables())
            {
                TreeNode node = tvTables.Nodes.Add(table.Name);
                foreach (SqlColumnInfo column in table.Columns)
                {
                    node.Nodes.Add($"{column.Name}  ({column.DataType})");
                }
            }
        }
        catch (Exception ex)
        {
            tvTables.Nodes.Add("(the list of tables could not be loaded)");
            tvTables.Nodes.Add(ex.Message);
        }
        finally
        {
            tvTables.EndUpdate();
        }
    }

    private void FrmAdvancedSqlReport_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            RunReport();
        }
    }

    private void RunReport()
    {
        PlaygroundResult result;
        Cursor = Cursors.WaitCursor;
        lblStatus.Text = "Running...";
        lblStatus.Refresh();
        try
        {
            result = sqlReportService.Run(txtSql.Text);
        }
        catch (Exception ex)
        {
            lblStatus.Text = "";
            MessageBox.Show("The report could not be run:\n" + ex.Message, "Advanced Report", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        if (!result.Succeeded)
        {
            lblStatus.Text = "The report was not run.";
            MessageBox.Show(result.Error, "Check the SQL", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        dgvResults.DataSource = result.Table;
        FormatResults(result.Table!);

        int rows = result.Table!.Rows.Count;
        lblStatus.Text = result.Truncated
            ? $"Showing the first {rows:N0} rows; there are more. Ask the CPTC team to narrow the SQL down if you need them all."
            : $"{rows:N0} row{(rows == 1 ? "" : "s")}.";
        btnExport.Enabled = rows > 0;
    }

    /// <summary>
    /// Shows dates without times when there are none, and numbers with separators.
    /// </summary>
    private void FormatResults(DataTable table)
    {
        foreach (DataGridViewColumn column in dgvResults.Columns)
        {
            if (column.ValueType == typeof(DateTime))
            {
                bool hasTimes = table.AsEnumerable().Any(r => r[column.DataPropertyName] is DateTime d && d.TimeOfDay != TimeSpan.Zero);
                column.DefaultCellStyle.Format = hasTimes ? "g" : "d";
            }
            else if (column.ValueType == typeof(decimal) || column.ValueType == typeof(double))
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
            ws.Cell(2, 1).Value = $"Advanced (SQL) report, run {DateTime.Now:g}";

            const int HEADER_ROW = 4;
            for (int col = 0; col < table.Columns.Count; col++)
            {
                IXLCell header = ws.Cell(HEADER_ROW, col + 1);
                header.Value = table.Columns[col].ColumnName;
                header.Style.Font.SetBold();
            }

            for (int row = 0; row < table.Rows.Count; row++)
            {
                for (int col = 0; col < table.Columns.Count; col++)
                {
                    object value = table.Rows[row][col];
                    IXLCell cell = ws.Cell(HEADER_ROW + 1 + row, col + 1);
                    cell.Value = ToCellValue(value);
                    if (value is DateTime date)
                    {
                        cell.Style.DateFormat.Format = date.TimeOfDay == TimeSpan.Zero ? "m/d/yyyy" : "m/d/yyyy h:mm AM/PM";
                    }
                }
            }
            ws.Columns().AdjustToContents();

            using SaveFileDialog saveFile = new()
            {
                Filter = FileHelper.GetExcelFilterStringForFileDialogs(),
                FileName = "Advanced Report.xlsx"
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

    /// <summary>
    /// Numbers, dates and yes/no go to Excel as they are; anything else as text.
    /// </summary>
    private static XLCellValue ToCellValue(object value)
    {
        switch (value)
        {
            case null:
            case DBNull:
                return Blank.Value;
            case string text:
                return text.Length > MaxExcelCellLength ? text[..MaxExcelCellLength] : text;
            case bool or DateTime or TimeSpan or byte or short or int or long or decimal or float or double:
                return XLCellValue.FromObject(value);
            default:
                string other = value.ToString() ?? "";
                return other.Length > MaxExcelCellLength ? other[..MaxExcelCellLength] : other;
        }
    }
}
