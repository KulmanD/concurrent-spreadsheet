// using System;
// using System.Data;
// using System.IO;
// using System.Windows.Forms;
//
// namespace SpreadsheetApp
// {
//     public partial class Form1 : Form
//     {
//         DataTable sheetData = new DataTable();
//
//         public Form1()
//         {
//             InitializeComponent();
//
//             // Initialize a 10x10 spreadsheet for demo purposes
//             CreateSheet(10, 10);
//
//             // Setup DataGridView
//             dataGridView1.DataSource = sheetData;
//             dataGridView1.AllowUserToAddRows = false;
//             dataGridView1.AllowUserToDeleteRows = false;
//             dataGridView1.AutoResizeColumns();
//         }
//
//         // Create new spreadsheet with given rows and columns
//         private void CreateSheet(int rows, int cols)
//         {
//             sheetData = new DataTable();
//             for (int c = 0; c < cols; c++)
//                 sheetData.Columns.Add($"Col {c+1}");
//             for (int r = 0; r < rows; r++)
//                 sheetData.Rows.Add(sheetData.NewRow());
//         }
//
//         // Save to CSV
//         private void btnSave_Click(object sender, EventArgs e)
//         {
//             using (SaveFileDialog sfd = new SaveFileDialog { Filter = "CSV files|*.csv" })
//             {
//                 if (sfd.ShowDialog() == DialogResult.OK)
//                 {
//                     using (StreamWriter sw = new StreamWriter(sfd.FileName))
//                     {
//                         // Write headers
//                         for (int i = 0; i < sheetData.Columns.Count; i++)
//                         {
//                             sw.Write(sheetData.Columns[i].ColumnName);
//                             if (i < sheetData.Columns.Count - 1) sw.Write(",");
//                         }
//                         sw.WriteLine();
//                         // Write rows
//                         foreach (DataRow row in sheetData.Rows)
//                         {
//                             for (int i = 0; i < sheetData.Columns.Count; i++)
//                             {
//                                 sw.Write(row[i]?.ToString());
//                                 if (i < sheetData.Columns.Count - 1) sw.Write(",");
//                             }
//                             sw.WriteLine();
//                         }
//                     }
//                 }
//             }
//         }
//
//         // Load from CSV
//         private void btnLoad_Click(object sender, EventArgs e)
//         {
//             using (OpenFileDialog ofd = new OpenFileDialog { Filter = "CSV files|*.csv" })
//             {
//                 if (ofd.ShowDialog() == DialogResult.OK)
//                 {
//                     DataTable dt = new DataTable();
//                     using (StreamReader sr = new StreamReader(ofd.FileName))
//                     {
//                         string headerLine = sr.ReadLine();
//                         if (headerLine == null) return;
//                         string[] headers = headerLine.Split(',');
//
//                         foreach (string header in headers)
//                             dt.Columns.Add(header);
//
//                         while (!sr.EndOfStream)
//                         {
//                             string[] fields = sr.ReadLine().Split(',');
//                             dt.Rows.Add(fields);
//                         }
//                     }
//                     sheetData = dt;
//                     dataGridView1.DataSource = sheetData;
//                 }
//             }
//         }
//     }
// }