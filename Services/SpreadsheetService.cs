using HrDatabaseApp.Models;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace HrDatabaseApp.Services;

public class SpreadsheetService
{
    private static readonly string[] Headers =
    [
        "員工編號",
        "姓名",
        "部門",
        "職稱",
        "Email",
        "電話",
        "到職日",
        "月薪",
        "備註"
    ];

    public byte[] BuildXlsx(IEnumerable<EmployeeRecord> employees)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            AddEntry(archive, "[Content_Types].xml", ContentTypesXml);
            AddEntry(archive, "_rels/.rels", RelationshipsXml);
            AddEntry(archive, "xl/workbook.xml", WorkbookXml);
            AddEntry(archive, "xl/_rels/workbook.xml.rels", WorkbookRelationshipsXml);
            AddEntry(archive, "xl/styles.xml", StylesXml);
            AddEntry(archive, "docProps/core.xml", CoreXml);
            AddEntry(archive, "docProps/app.xml", AppXml);
            AddEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheetXml(employees));
        }

        return stream.ToArray();
    }

    public byte[] BuildLegacyXls(IEnumerable<EmployeeRecord> employees)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<html><head><meta charset=\"utf-8\"></head><body><table border='1'>");
        builder.AppendLine("<tr>");
        foreach (var header in Headers)
        {
            builder.Append("<th>").Append(WebUtility.HtmlEncode(header)).AppendLine("</th>");
        }
        builder.AppendLine("</tr>");

        foreach (var employee in employees)
        {
            builder.AppendLine("<tr>");
            foreach (var value in GetRowValues(employee))
            {
                builder.Append("<td>").Append(WebUtility.HtmlEncode(value)).AppendLine("</td>");
            }
            builder.AppendLine("</tr>");
        }

        builder.AppendLine("</table></body></html>");
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    public byte[] BuildWordDocument(IEnumerable<EmployeeRecord> employees)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<html><head><meta charset='utf-8'><style>");
        builder.AppendLine("body{font-family:'Microsoft JhengHei',sans-serif;padding:24px;}h1{color:#0f3d62;}table{border-collapse:collapse;width:100%;}th,td{border:1px solid #9fb0c9;padding:8px;text-align:left;}th{background:#eaf1fb;}");
        builder.AppendLine("</style></head><body>");
        builder.AppendLine("<h1>人力資料庫報表</h1>");
        builder.AppendLine($"<p>匯出時間：{DateTime.Now:yyyy/MM/dd HH:mm:ss}</p>");
        builder.AppendLine("<table><tr>");
        foreach (var header in Headers)
        {
            builder.Append("<th>").Append(WebUtility.HtmlEncode(header)).AppendLine("</th>");
        }
        builder.AppendLine("</tr>");
        foreach (var employee in employees)
        {
            builder.AppendLine("<tr>");
            foreach (var value in GetRowValues(employee))
            {
                builder.Append("<td>").Append(WebUtility.HtmlEncode(value)).AppendLine("</td>");
            }
            builder.AppendLine("</tr>");
        }
        builder.AppendLine("</table></body></html>");
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    public List<EmployeeRecord> ParseFile(Stream stream, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".xlsx" => ParseXlsx(stream),
            ".xls" => ParseLegacyXls(stream),
            _ => throw new InvalidOperationException("只支援 xls 或 xlsx 檔案")
        };
    }

    private List<EmployeeRecord> ParseXlsx(Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, true);
        var sharedStrings = ReadSharedStrings(archive);
        var sheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml")
            ?? throw new InvalidOperationException("找不到工作表資料");

        using var sheetStream = sheetEntry.Open();
        var document = XDocument.Load(sheetStream);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        var rows = document.Descendants(ns + "row").ToList();

        if (rows.Count <= 1)
        {
            return [];
        }

        var headerMap = ExtractHeaderMap(rows[0], ns, sharedStrings);
        var result = new List<EmployeeRecord>();

        foreach (var row in rows.Skip(1))
        {
            var employee = MapRowToEmployee(row, ns, sharedStrings, headerMap);
            if (!string.IsNullOrWhiteSpace(employee.EmployeeNo) && !string.IsNullOrWhiteSpace(employee.FullName))
            {
                result.Add(employee);
            }
        }

        return result;
    }

    private List<EmployeeRecord> ParseLegacyXls(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, true, leaveOpen: true);
        var content = reader.ReadToEnd();

        if (content.Contains("<table", StringComparison.OrdinalIgnoreCase))
        {
            return ParseHtmlTable(content);
        }

        return ParseDelimitedText(content);
    }

    private List<EmployeeRecord> ParseHtmlTable(string html)
    {
        var rowMatches = Regex.Matches(html, "<tr[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var rows = rowMatches.Select(match =>
            Regex.Matches(match.Groups[1].Value, "<t[hd][^>]*>(.*?)</t[hd]>", RegexOptions.Singleline | RegexOptions.IgnoreCase)
                .Select(cell => WebUtility.HtmlDecode(Regex.Replace(cell.Groups[1].Value, "<.*?>", string.Empty)).Trim())
                .ToList())
            .Where(cells => cells.Count > 0)
            .ToList();

        return ParseRows(rows);
    }

    private List<EmployeeRecord> ParseDelimitedText(string content)
    {
        var lines = content.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        var rows = lines
            .Select(line => line.Split(['\t', ',']).Select(value => value.Trim()).ToList())
            .ToList();

        return ParseRows(rows);
    }

    private List<EmployeeRecord> ParseRows(List<List<string>> rows)
    {
        if (rows.Count <= 1)
        {
            return [];
        }

        var headerMap = new Dictionary<int, string>();
        for (var i = 0; i < rows[0].Count; i++)
        {
            headerMap[i] = rows[0][i];
        }

        return rows.Skip(1)
            .Select(row => MapColumnsToEmployee(index => index < row.Count ? row[index] : string.Empty, headerMap))
            .Where(employee => !string.IsNullOrWhiteSpace(employee.EmployeeNo) && !string.IsNullOrWhiteSpace(employee.FullName))
            .ToList();
    }

    private EmployeeRecord MapRowToEmployee(XElement row, XNamespace ns, IReadOnlyList<string> sharedStrings, Dictionary<int, string> headerMap)
    {
        var cellValues = new Dictionary<int, string>();
        foreach (var cell in row.Elements(ns + "c"))
        {
            var reference = cell.Attribute("r")?.Value ?? string.Empty;
            var columnIndex = GetColumnIndex(reference);
            cellValues[columnIndex] = GetCellValue(cell, ns, sharedStrings);
        }

        return MapColumnsToEmployee(index => cellValues.TryGetValue(index, out var value) ? value : string.Empty, headerMap);
    }

    private EmployeeRecord MapColumnsToEmployee(Func<int, string> getValue, Dictionary<int, string> headerMap)
    {
        string FindValue(params string[] candidates)
        {
            foreach (var pair in headerMap)
            {
                if (candidates.Contains(pair.Value, StringComparer.OrdinalIgnoreCase))
                {
                    return getValue(pair.Key);
                }
            }

            return string.Empty;
        }

        var employee = new EmployeeRecord
        {
            EmployeeNo = FindValue("員工編號", "EmployeeNo", "員編"),
            FullName = FindValue("姓名", "FullName", "Name"),
            Department = FindValue("部門", "Department"),
            JobTitle = FindValue("職稱", "JobTitle", "Title"),
            Email = FindValue("Email", "電子郵件"),
            Phone = FindValue("電話", "Phone"),
            Notes = FindValue("備註", "Notes")
        };

        var hireDateText = FindValue("到職日", "HireDate");
        if (!DateTime.TryParse(hireDateText, out var hireDate))
        {
            hireDate = DateTime.Today;
        }
        employee.HireDate = hireDate;

        var salaryText = FindValue("月薪", "Salary").Replace(",", string.Empty, StringComparison.Ordinal);
        if (!decimal.TryParse(salaryText, NumberStyles.Any, CultureInfo.InvariantCulture, out var salary) &&
            !decimal.TryParse(salaryText, NumberStyles.Any, CultureInfo.CurrentCulture, out salary))
        {
            salary = 0;
        }
        employee.Salary = salary;

        employee.CreatedAt = DateTime.UtcNow;
        employee.UpdatedAt = DateTime.UtcNow;
        return employee;
    }

    private static Dictionary<int, string> ExtractHeaderMap(XElement headerRow, XNamespace ns, IReadOnlyList<string> sharedStrings)
    {
        var map = new Dictionary<int, string>();
        foreach (var cell in headerRow.Elements(ns + "c"))
        {
            var reference = cell.Attribute("r")?.Value ?? string.Empty;
            var index = GetColumnIndex(reference);
            map[index] = GetCellValue(cell, ns, sharedStrings);
        }

        return map;
    }

    private static IReadOnlyList<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return [];
        }

        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        return document.Descendants(ns + "t").Select(node => node.Value).ToList();
    }

    private static string GetCellValue(XElement cell, XNamespace ns, IReadOnlyList<string> sharedStrings)
    {
        var type = cell.Attribute("t")?.Value;
        if (type == "inlineStr")
        {
            return cell.Descendants(ns + "t").FirstOrDefault()?.Value ?? string.Empty;
        }

        var raw = cell.Element(ns + "v")?.Value ?? string.Empty;
        if (type == "s" && int.TryParse(raw, out var sharedIndex) && sharedIndex >= 0 && sharedIndex < sharedStrings.Count)
        {
            return sharedStrings[sharedIndex];
        }

        return raw;
    }

    private static int GetColumnIndex(string reference)
    {
        var letters = new string(reference.TakeWhile(char.IsLetter).ToArray());
        var index = 0;
        foreach (var letter in letters)
        {
            index = (index * 26) + (char.ToUpperInvariant(letter) - 'A' + 1);
        }
        return Math.Max(index - 1, 0);
    }

    private static IEnumerable<string> GetRowValues(EmployeeRecord employee)
    {
        yield return employee.EmployeeNo;
        yield return employee.FullName;
        yield return employee.Department;
        yield return employee.JobTitle;
        yield return employee.Email;
        yield return employee.Phone;
        yield return employee.HireDate.ToString("yyyy-MM-dd");
        yield return employee.Salary.ToString("0.##", CultureInfo.InvariantCulture);
        yield return employee.Notes;
    }

    private static string BuildWorksheetXml(IEnumerable<EmployeeRecord> employees)
    {
        var rows = new List<string>
        {
            BuildRow(1, Headers)
        };

        var rowIndex = 2;
        foreach (var employee in employees)
        {
            rows.Add(BuildRow(rowIndex++, GetRowValues(employee)));
        }

        return $$"""
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <sheetData>
            {{string.Join(Environment.NewLine, rows)}}
          </sheetData>
        </worksheet>
        """;
    }

    private static string BuildRow(int rowIndex, IEnumerable<string> values)
    {
        var cells = values
            .Select((value, columnIndex) =>
            {
                var cellReference = $"{GetColumnLetter(columnIndex)}{rowIndex}";
                return $"<c r=\"{cellReference}\" t=\"inlineStr\"><is><t>{SecurityElement.Escape(value)}</t></is></c>";
            });

        return $"<row r=\"{rowIndex}\">{string.Join(string.Empty, cells)}</row>";
    }

    private static string GetColumnLetter(int index)
    {
        var dividend = index + 1;
        var columnName = string.Empty;

        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            columnName = Convert.ToChar('A' + modulo) + columnName;
            dividend = (dividend - modulo) / 26;
        }

        return columnName;
    }

    private static void AddEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private const string ContentTypesXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
      <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml" />
      <Default Extension="xml" ContentType="application/xml" />
      <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml" />
      <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml" />
      <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml" />
      <Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml" />
      <Override PartName="/docProps/app.xml" ContentType="application/vnd.openxmlformats-officedocument.extended-properties+xml" />
    </Types>
    """;

    private const string RelationshipsXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
      <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml" />
      <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml" />
      <Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties" Target="docProps/app.xml" />
    </Relationships>
    """;

    private const string WorkbookXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
      <sheets>
        <sheet name="Employees" sheetId="1" r:id="rId1" />
      </sheets>
    </workbook>
    """;

    private const string WorkbookRelationshipsXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
      <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml" />
      <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml" />
    </Relationships>
    """;

    private const string StylesXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
      <fonts count="1">
        <font><sz val="11" /><name val="Calibri" /></font>
      </fonts>
      <fills count="1">
        <fill><patternFill patternType="none" /></fill>
      </fills>
      <borders count="1">
        <border><left /><right /><top /><bottom /><diagonal /></border>
      </borders>
      <cellStyleXfs count="1">
        <xf numFmtId="0" fontId="0" fillId="0" borderId="0" />
      </cellStyleXfs>
      <cellXfs count="1">
        <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0" />
      </cellXfs>
      <cellStyles count="1">
        <cellStyle name="Normal" xfId="0" builtinId="0" />
      </cellStyles>
    </styleSheet>
    """;

    private const string CoreXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:dcmitype="http://purl.org/dc/dcmitype/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
      <dc:creator>Codex</dc:creator>
      <cp:lastModifiedBy>Codex</cp:lastModifiedBy>
    </cp:coreProperties>
    """;

    private const string AppXml = """
    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
    <Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties" xmlns:vt="http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes">
      <Application>Codex</Application>
    </Properties>
    """;
}
