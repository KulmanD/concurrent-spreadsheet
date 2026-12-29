public class SharableSpreadSheetTests
{
    [Fact]
    public void ConstructorCreatesEmptySpreadsheet()
    {
        var sheet = new SharableSpreadSheet(2, 3);

        Assert.Equal(Tuple.Create(2, 3), sheet.getSize());
        Assert.Equal(string.Empty, sheet.getCell(0, 0));
        Assert.Equal(string.Empty, sheet.getCell(1, 2));
    }

    [Theory]
    [InlineData(0, 2, -1)]
    [InlineData(2, 0, -1)]
    [InlineData(2, 2, 0)]
    [InlineData(2, 2, -2)]
    public void ConstructorRejectsInvalidDimensionsAndUserLimits(int rows, int cols, int users)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SharableSpreadSheet(rows, cols, users));
    }

    [Fact]
    public void GetAndSetCellValidateIndexesAndValues()
    {
        var sheet = new SharableSpreadSheet(2, 2);

        sheet.setCell(1, 1, "value");

        Assert.Equal("value", sheet.getCell(1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.getCell(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.getCell(0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.setCell(2, 0, "value"));
        Assert.Throws<ArgumentNullException>(() => sheet.setCell(0, 0, null!));
    }

    [Fact]
    public void RowAndColumnInsertionPreserveValuesAndAddEmptyCells()
    {
        var sheet = new SharableSpreadSheet(2, 2);
        sheet.setCell(0, 0, "A");
        sheet.setCell(0, 1, "B");
        sheet.setCell(1, 0, "C");
        sheet.setCell(1, 1, "D");

        sheet.addRow(0);
        sheet.addCol(0);

        Assert.Equal(Tuple.Create(3, 3), sheet.getSize());
        Assert.Equal("A", sheet.getCell(0, 0));
        Assert.Equal(string.Empty, sheet.getCell(0, 1));
        Assert.Equal("B", sheet.getCell(0, 2));
        Assert.Equal(string.Empty, sheet.getCell(1, 0));
        Assert.Equal(string.Empty, sheet.getCell(1, 1));
        Assert.Equal("C", sheet.getCell(2, 0));
        Assert.Equal("D", sheet.getCell(2, 2));
    }

    [Fact]
    public void InsertionsRejectInvalidPositions()
    {
        var sheet = new SharableSpreadSheet(2, 2);

        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.addRow(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.addRow(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.addCol(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.addCol(2));
    }

    [Fact]
    public void ExchangeRowsAndColumnsSwapExpectedValues()
    {
        var sheet = new SharableSpreadSheet(2, 2);
        sheet.setCell(0, 0, "A");
        sheet.setCell(0, 1, "B");
        sheet.setCell(1, 0, "C");
        sheet.setCell(1, 1, "D");

        sheet.exchangeRows(0, 1);
        sheet.exchangeCols(0, 1);

        Assert.Equal("D", sheet.getCell(0, 0));
        Assert.Equal("C", sheet.getCell(0, 1));
        Assert.Equal("B", sheet.getCell(1, 0));
        Assert.Equal("A", sheet.getCell(1, 1));
    }

    [Fact]
    public void SearchOperationsFollowDocumentedCaseBehavior()
    {
        var sheet = new SharableSpreadSheet(3, 3);
        sheet.setCell(1, 2, "Target");

        Assert.Equal(Tuple.Create(1, 2), sheet.searchString("target"));
        Assert.Equal(2, sheet.searchInRow(1, "Target"));
        Assert.Equal(-1, sheet.searchInRow(1, "target"));
        Assert.Equal(1, sheet.searchInCol(2, "Target"));
        Assert.Equal(Tuple.Create(1, 2), sheet.searchInRange(1, 2, 0, 2, "Target"));
        Assert.Null(sheet.searchInRange(0, 1, 0, 2, "Target"));
    }

    [Fact]
    public void SearchRangeRejectsInvalidOrReversedBounds()
    {
        var sheet = new SharableSpreadSheet(3, 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.searchInRange(-1, 1, 0, 1, "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.searchInRange(0, 3, 0, 1, "x"));
        Assert.Throws<ArgumentException>(() => sheet.searchInRange(2, 1, 0, 1, "x"));
        Assert.Throws<ArgumentException>(() => sheet.searchInRange(0, 1, 2, 1, "x"));
    }

    [Fact]
    public void FindAllAndSetAllRespectCaseSensitivity()
    {
        var sheet = new SharableSpreadSheet(2, 3);
        sheet.setCell(0, 0, "red");
        sheet.setCell(0, 1, "RED");
        sheet.setCell(1, 2, "red");

        Assert.Equal(2, sheet.findAll("red", true).Length);
        Assert.Equal(3, sheet.findAll("red", false).Length);

        sheet.setAll("red", "blue", true);
        Assert.Equal("blue", sheet.getCell(0, 0));
        Assert.Equal("RED", sheet.getCell(0, 1));

        sheet.setAll("red", "green", false);
        Assert.Equal("green", sheet.getCell(0, 1));
    }

    [Fact]
    public void SaveAndLoadRoundTripBasicCsv()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"concurrent-spreadsheet-{Guid.NewGuid():N}.csv");
        try
        {
            var source = new SharableSpreadSheet(2, 2);
            source.setCell(0, 0, "A");
            source.setCell(0, 1, "B");
            source.setCell(1, 0, "C");
            source.setCell(1, 1, "D");
            source.save(filePath);

            var loaded = new SharableSpreadSheet(1, 1);
            loaded.load(filePath);

            Assert.Equal(Tuple.Create(2, 2), loaded.getSize());
            Assert.Equal("A", loaded.getCell(0, 0));
            Assert.Equal("D", loaded.getCell(1, 1));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void LoadRejectsEmptyAndUnevenCsvFiles()
    {
        string emptyPath = Path.Combine(Path.GetTempPath(), $"concurrent-spreadsheet-empty-{Guid.NewGuid():N}.csv");
        string unevenPath = Path.Combine(Path.GetTempPath(), $"concurrent-spreadsheet-uneven-{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(emptyPath, string.Empty);
            File.WriteAllText(unevenPath, "A,B\nC");
            var sheet = new SharableSpreadSheet(1, 1);

            Assert.Throws<InvalidDataException>(() => sheet.load(emptyPath));
            Assert.Throws<InvalidDataException>(() => sheet.load(unevenPath));
        }
        finally
        {
            File.Delete(emptyPath);
            File.Delete(unevenPath);
        }
    }
}
