using System;
using System.Data;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text;

namespace SpreadsheetApp
{
    public partial class Form1 : Form
    {
        DataTable sheetData = new DataTable();

        public Form1()
        {
            InitializeComponent();
            CreateSheet(10, 10);
            dataGridView1.DataSource = sheetData;
            dataGridView1.AllowUserToAddRows = false;
            dataGridView1.AllowUserToDeleteRows = false;
            dataGridView1.AutoResizeColumns();
        }

        private void CreateSheet(int rows, int cols)
        {
            sheetData = new DataTable();
            for (int c = 0; c < cols; c++)
                sheetData.Columns.Add($"Col {c+1}");
            for (int r = 0; r < rows; r++)
                sheetData.Rows.Add(sheetData.NewRow());
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "CSV files|*.csv" })
            {
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    using (StreamWriter sw = new StreamWriter(sfd.FileName))
                    {
                        // Write headers
                        for (int i = 0; i < sheetData.Columns.Count; i++)
                        {
                            sw.Write(EscapeCsv(sheetData.Columns[i].ColumnName));
                            if (i < sheetData.Columns.Count - 1) sw.Write(",");
                        }
                        sw.WriteLine();
                        // Write rows
                        foreach (DataRow row in sheetData.Rows)
                        {
                            for (int i = 0; i < sheetData.Columns.Count; i++)
                            {
                                sw.Write(EscapeCsv(row[i]?.ToString() ?? ""));
                                if (i < sheetData.Columns.Count - 1) sw.Write(",");
                            }
                            sw.WriteLine();
                        }
                    }
                }
            }
        }

        private string EscapeCsv(string field)
        {
            if (field.Contains("""))
                field = field.Replace(""", """");
            if (field.Contains(",") || field.Contains(""") || field.Contains("\n"))
                field = $""{field}"";
            return field;
        }

        private void btnLoad_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog { Filter = "CSV files|*.csv" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    DataTable dt = new DataTable();
                    using (StreamReader sr = new StreamReader(ofd.FileName))
                    {
                        string headerLine = sr.ReadLine();
                        if (headerLine == null) return;
                        string[] headers = ParseCsvLine(headerLine);

                        foreach (string header in headers)
                            dt.Columns.Add(header);

                        while (!sr.EndOfStream)
                        {
                            string line = sr.ReadLine();
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            string[] fields = ParseCsvLine(line);
                            Array.Resize(ref fields, dt.Columns.Count);
                            dt.Rows.Add(fields);
                        }
                    }
                    sheetData = dt;
                    dataGridView1.DataSource = sheetData;
                }
            }
        }

        private string[] ParseCsvLine(string line)
        {
            var fields = new List<string>();
            bool inQuotes = false;
            var cur = new StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                    inQuotes = !inQuotes;
                else if (c == ',' && !inQuotes)
                {
                    fields.Add(cur.ToString());
                    cur.Clear();
                }
                else
                {
                    cur.Append(c);
                }
            }
            fields.Add(cur.ToString());
            for (int i = 0; i < fields.Count; i++)
                fields[i] = fields[i].Trim(' ', '"');
            return fields.ToArray();
        }
    }
}
