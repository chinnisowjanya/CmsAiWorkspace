using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using EodbFactory.Domain;
using UglyToad.PdfPig;

namespace EodbFactory.DocumentIntelligence;

public sealed class DocumentExtractor : IDocumentIntelligence
{
    public Task<ExtractedDocument> ExtractAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Requirement document was not found.", path);
        }

        var extension = Path.GetExtension(path).ToLowerInvariant();
        var document = extension switch
        {
            ".txt" or ".md" => Text(path),
            ".csv" => Csv(path),
            ".docx" => Docx(path),
            ".xlsx" => Xlsx(path),
            ".pdf" => Pdf(path),
            _ => throw new InvalidOperationException($"Unsupported document type '{extension}'. Use pdf, docx, xlsx, csv, md, or txt.")
        };
        return Task.FromResult(document);
    }

    private static ExtractedDocument Text(string path)
    {
        var lines = File.ReadAllLines(path);
        return new ExtractedDocument
        {
            FileName = Path.GetFileName(path),
            Segments = lines.Select((line, index) => new ExtractedSegment
            {
                Locator = $"line {index + 1}",
                Text = line
            }).Where(segment => !string.IsNullOrWhiteSpace(segment.Text)).ToList()
        };
    }

    private static ExtractedDocument Csv(string path)
    {
        var lines = File.ReadAllLines(path);
        return new ExtractedDocument
        {
            FileName = Path.GetFileName(path),
            Segments = lines.Select((line, index) => new ExtractedSegment
            {
                Locator = $"row {index + 1}",
                Text = line
            }).ToList()
        };
    }

    private static ExtractedDocument Docx(string path)
    {
        using var document = WordprocessingDocument.Open(path, false);
        var paragraphs = document.MainDocumentPart?.Document.Body?.Elements<Paragraph>().ToList() ?? [];
        return new ExtractedDocument
        {
            FileName = Path.GetFileName(path),
            Segments = paragraphs.Select((paragraph, index) => new ExtractedSegment
            {
                Locator = $"paragraph {index + 1}",
                Text = paragraph.InnerText
            }).Where(segment => !string.IsNullOrWhiteSpace(segment.Text)).ToList()
        };
    }

    private static ExtractedDocument Xlsx(string path)
    {
        var segments = new List<ExtractedSegment>();
        using var document = SpreadsheetDocument.Open(path, false);
        var workbook = document.WorkbookPart ?? throw new InvalidOperationException("Workbook is empty.");
        var shared = workbook.SharedStringTablePart?.SharedStringTable;
        foreach (var sheet in workbook.Workbook.Sheets?.OfType<Sheet>() ?? [])
        {
            if (workbook.GetPartById(sheet.Id!) is not WorksheetPart worksheet)
            {
                continue;
            }

            foreach (var row in worksheet.Worksheet.Descendants<Row>())
            {
                var cells = row.Elements<Cell>().Select(cell => CellText(cell, shared));
                segments.Add(new ExtractedSegment
                {
                    Locator = $"{sheet.Name}!row {row.RowIndex?.Value ?? 0}",
                    Text = string.Join(" | ", cells)
                });
            }
        }

        return new ExtractedDocument { FileName = Path.GetFileName(path), Segments = segments };
    }

    private static string CellText(Cell cell, SharedStringTable? shared)
    {
        var value = cell.CellValue?.Text ?? "";
        if (cell.DataType?.Value == CellValues.SharedString && int.TryParse(value, out var index) && shared is not null)
        {
            return shared.ElementAt(index).InnerText;
        }

        return value;
    }

    private static ExtractedDocument Pdf(string path)
    {
        var segments = new List<ExtractedSegment>();
        using var document = PdfDocument.Open(path);
        foreach (var page in document.GetPages())
        {
            segments.Add(new ExtractedSegment
            {
                Locator = $"page {page.Number}",
                Text = page.Text
            });
        }

        return new ExtractedDocument { FileName = Path.GetFileName(path), Segments = segments };
    }
}
