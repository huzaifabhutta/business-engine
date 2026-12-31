using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>A workbook as Excel itself saves it: packed, with all texts in a list of their own, and numbers that are not exact.</summary>
internal static class ExcelFile
{
    /// <summary>Makes a file that a page can take. A cell that starts with "#" becomes a number, and an empty one is left out.</summary>
    public static FilePayload Create(string name, params IEnumerable<string[]> rows)
    {
        var texts = new List<string>();
        var data = new StringBuilder();
        var number = 0;
        foreach (var row in rows)
        {
            number++;
            if (row.Length == 0) continue;
            data.Append(CultureInfo.InvariantCulture, $"<row r=\"{number}\" spans=\"1:10\">");
            for (var i = 0; i < row.Length; i++)
            {
                if (row[i].Length == 0) continue;
                var at = $"{(char)('A' + i)}{number}";
                if (row[i][0] == '#')
                {
                    data.Append(CultureInfo.InvariantCulture, $"<c r=\"{at}\" s=\"1\"><v>{row[i][1..]}</v></c>");
                    continue;
                }

                texts.Add($"<si><r><t xml:space=\"preserve\">{SecurityElement.Escape(row[i][..1])}</t></r><r><t xml:space=\"preserve\">{SecurityElement.Escape(row[i][1..])}</t></r></si>");
                data.Append(CultureInfo.InvariantCulture, $"<c r=\"{at}\" t=\"s\"><v>{texts.Count - 1}</v></c>");
            }

            data.Append("</row>");
        }

        const string Main = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
        const string Links = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "xl/workbook.xml", $"<workbook {Main} xmlns:r=\"{Links}\"><sheets><sheet name=\"Menu\" sheetId=\"4\" r:id=\"rId7\"/><sheet name=\"Notes\" sheetId=\"5\" r:id=\"rId8\"/></sheets></workbook>");
            Write(zip, "xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId8\" Type=\"{Links}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId7\" Type=\"{Links}/worksheet\" Target=\"worksheets/sheet4.xml\"/></Relationships>");
            Write(zip, "xl/worksheets/sheet1.xml", $"<worksheet {Main}><sheetData/></worksheet>");
            Write(zip, "xl/worksheets/sheet4.xml", $"<worksheet {Main}><sheetData>{data}</sheetData></worksheet>");
            Write(zip, "xl/sharedStrings.xml", $"<sst {Main} count=\"{texts.Count}\">{string.Concat(texts)}</sst>");
        }

        return new FilePayload { Name = name, MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Buffer = file.ToArray() };
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        using var part = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open());
        part.Write($"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n{content}");
    }
}
