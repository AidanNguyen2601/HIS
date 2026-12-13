using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace HIS.Web.Infrastructure;

/// <summary>Tệp .xlsx một trang tính, đủ cho việc xuất danh sách: dòng tiêu đề đậm, cột số là số</summary>
public static partial class XlsxWriter
{
    private const string Header = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Số theo cách viết trên màn hình: 1.234.567 hoặc 12,5</summary>
    [GeneratedRegex(@"^-?(\d{1,3}(\.\d{3})+|\d+)(,\d+)?$")]
    private static partial Regex ViNumber();

    public static byte[] Write(IReadOnlyList<string> head, IReadOnlyList<bool> numeric, IEnumerable<IReadOnlyList<string>> rows)
    {
        var sheet = new StringBuilder($"{Header}<worksheet xmlns=\"{Main}\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" state=\"frozen\"/></sheetView></sheetViews><cols><col min=\"1\" max=\"{head.Count}\" width=\"20\" customWidth=\"1\"/></cols><sheetData>");
        AddRow(sheet, head, null, style: 1);
        foreach (var row in rows) AddRow(sheet, row, numeric, style: 0);
        sheet.Append("</sheetData></worksheet>");

        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string path, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                writer.Write(xml);
            }
            Add("[Content_Types].xml", $"{Header}<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
            Add("_rels/.rels", $"{Header}<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{Rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/workbook.xml", $"{Header}<workbook xmlns=\"{Main}\" xmlns:r=\"{Rel}\"><sheets><sheet name=\"HIS\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", $"{Header}<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"{Rel}/styles\" Target=\"styles.xml\"/></Relationships>");
            Add("xl/styles.xml", $"{Header}<styleSheet xmlns=\"{Main}\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"3\"><xf/><xf fontId=\"1\" applyFont=\"1\"/><xf numFmtId=\"3\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>");
            Add("xl/worksheets/sheet1.xml", sheet.ToString());
        }
        return buffer.ToArray();
    }

    private static void AddRow(StringBuilder sheet, IReadOnlyList<string> cells, IReadOnlyList<bool>? numeric, int style)
    {
        sheet.Append("<row>");
        for (var i = 0; i < cells.Count; i++)
        {
            var text = cells[i] ?? "";
            if (numeric != null && i < numeric.Count && numeric[i] && ViNumber().IsMatch(text) && text.Length <= 19)
            {
                var value = decimal.Parse(text.Replace(".", "").Replace(',', '.'), CultureInfo.InvariantCulture);
                // Số nguyên hiển thị có phân nghìn; số lẻ để Excel hiển thị đủ
                sheet.Append(value == Math.Truncate(value) ? "<c s=\"2\"><v>" : "<c><v>").Append(value.ToString(CultureInfo.InvariantCulture)).Append("</v></c>");
                continue;
            }
            // Chuỗi nội tuyến: nội dung bắt đầu bằng "=" vẫn là chữ, không thành công thức
            sheet.Append("<c t=\"inlineStr\"").Append(style == 0 ? "" : $" s=\"{style}\"").Append("><is><t xml:space=\"preserve\">");
            foreach (var ch in text)
                sheet.Append(ch switch { '&' => "&amp;", '<' => "&lt;", '>' => "&gt;", < ' ' when ch is not ('\t' or '\n') => " ", '￾' or '￿' => " ", _ => ch.ToString() });
            sheet.Append("</t></is></c>");
        }
        sheet.Append("</row>");
    }
}
