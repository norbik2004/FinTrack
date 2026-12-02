using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace FinTrack.Modules.Portfolio.Api.Export;

internal static class TabularExport
{
    public static byte[] ToCsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        var builder = new StringBuilder();
        builder.Append('\uFEFF');
        builder.AppendLine(string.Join(';', headers.Select(EscapeCsv)));
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(';', row.Select(EscapeCsv)));
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    public static byte[] ToExcel(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SanitizeSheetName(sheetName));
        for (var column = 0; column < headers.Count; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
            sheet.Cell(1, column + 1).Style.Font.Bold = true;
        }

        var rowIndex = 2;
        foreach (var row in rows)
        {
            for (var column = 0; column < row.Count; column++)
            {
                var value = row[column];
                if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var number))
                {
                    sheet.Cell(rowIndex, column + 1).Value = number;
                }
                else
                {
                    sheet.Cell(rowIndex, column + 1).Value = value;
                }
            }

            rowIndex++;
        }

        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static string Format(decimal? value) =>
        value is decimal amount ? amount.ToString(CultureInfo.InvariantCulture) : "";

    public static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static string EscapeCsv(string? value)
    {
        var text = value ?? "";
        if (text.Contains('"') || text.Contains(';') || text.Contains('\n') || text.Contains('\r'))
        {
            return $"\"{text.Replace("\"", "\"\"")}\"";
        }

        return text;
    }

    private static string SanitizeSheetName(string name)
    {
        var cleaned = string.Concat(name.Where(ch => ch is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':')));
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return "Dane";
        }

        return cleaned.Length <= 31 ? cleaned : cleaned[..31];
    }
}
