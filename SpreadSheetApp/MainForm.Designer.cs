#nullable enable

namespace SpreadsheetApp;

partial class MainForm
{
    private System.ComponentModel.IContainer? components;
    private DataGridView dataGridView = null!;
    private Button saveButton = null!;
    private Button loadButton = null!;
    private Button applyButton = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        dataGridView = new DataGridView();
        saveButton = new Button();
        loadButton = new Button();
        applyButton = new Button();
        ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
        SuspendLayout();
        //
        // dataGridView
        //
        dataGridView.AllowUserToAddRows = false;
        dataGridView.AllowUserToDeleteRows = false;
        dataGridView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        dataGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        dataGridView.Location = new Point(12, 12);
        dataGridView.Name = "dataGridView";
        dataGridView.RowHeadersWidth = 51;
        dataGridView.Size = new Size(760, 387);
        dataGridView.TabIndex = 0;
        //
        // saveButton
        //
        saveButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        saveButton.Location = new Point(12, 414);
        saveButton.Name = "saveButton";
        saveButton.Size = new Size(90, 30);
        saveButton.TabIndex = 1;
        saveButton.Text = "Save";
        saveButton.UseVisualStyleBackColor = true;
        saveButton.Click += SaveButton_Click;
        //
        // loadButton
        //
        loadButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        loadButton.Location = new Point(108, 414);
        loadButton.Name = "loadButton";
        loadButton.Size = new Size(90, 30);
        loadButton.TabIndex = 2;
        loadButton.Text = "Load";
        loadButton.UseVisualStyleBackColor = true;
        loadButton.Click += LoadButton_Click;
        //
        // applyButton
        //
        applyButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        applyButton.Location = new Point(204, 414);
        applyButton.Name = "applyButton";
        applyButton.Size = new Size(150, 30);
        applyButton.TabIndex = 3;
        applyButton.Text = "Apply changes";
        applyButton.UseVisualStyleBackColor = true;
        applyButton.Click += ApplyButton_Click;
        //
        // MainForm
        //
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(784, 461);
        Controls.Add(applyButton);
        Controls.Add(loadButton);
        Controls.Add(saveButton);
        Controls.Add(dataGridView);
        MinimumSize = new Size(640, 400);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Concurrent Spreadsheet";
        ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
        ResumeLayout(false);
    }
}
