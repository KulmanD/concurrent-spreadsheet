namespace SpreadsheetApp;

public partial class MainForm : Form
{
    private readonly SharableSpreadSheet _sheet = new(20, 10);

    public MainForm()
    {
        InitializeComponent();
        LoadToGrid();
    }

    private void LoadToGrid()
    {
        dataGridView.Rows.Clear();
        dataGridView.Columns.Clear();

        Tuple<int, int> size = _sheet.getSize();
        for (int col = 0; col < size.Item2; col++)
        {
            dataGridView.Columns.Add($"col{col}", $"Col {col}");
        }

        for (int row = 0; row < size.Item1; row++)
        {
            var cells = new string[size.Item2];
            for (int col = 0; col < size.Item2; col++)
            {
                cells[col] = _sheet.getCell(row, col);
            }

            dataGridView.Rows.Add(cells);
        }
    }

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            AddExtension = true,
            DefaultExt = "csv",
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            Title = "Save spreadsheet"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            UpdateSheetFromGrid();
            _sheet.save(dialog.FileName);
            MessageBox.Show(this, "Spreadsheet saved successfully.", "Save", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            ShowError("The spreadsheet could not be saved.", exception);
        }
    }

    private void LoadButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            Title = "Load spreadsheet"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _sheet.load(dialog.FileName);
            LoadToGrid();
            MessageBox.Show(this, "Spreadsheet loaded successfully.", "Load", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            ShowError("The selected file could not be loaded.", exception);
        }
    }

    private void ApplyButton_Click(object? sender, EventArgs e)
    {
        try
        {
            UpdateSheetFromGrid();
            MessageBox.Show(this, "Changes applied to the spreadsheet.", "Apply", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            ShowError("The changes could not be applied.", exception);
        }
    }

    private void UpdateSheetFromGrid()
    {
        Tuple<int, int> size = _sheet.getSize();
        if (dataGridView.Rows.Count != size.Item1 || dataGridView.Columns.Count != size.Item2)
        {
            throw new InvalidOperationException("The grid dimensions no longer match the spreadsheet.");
        }

        for (int row = 0; row < size.Item1; row++)
        {
            for (int col = 0; col < size.Item2; col++)
            {
                string value = Convert.ToString(dataGridView.Rows[row].Cells[col].Value) ?? string.Empty;
                _sheet.setCell(row, col, value);
            }
        }
    }

    private void ShowError(string message, Exception exception)
    {
        MessageBox.Show(
            this,
            $"{message}{Environment.NewLine}{Environment.NewLine}{exception.Message}",
            "Spreadsheet error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
