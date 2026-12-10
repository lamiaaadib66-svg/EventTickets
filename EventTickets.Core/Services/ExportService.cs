using System.Collections;
using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;

namespace EventTickets.Core.Services;

/// <summary>Export / import Excel (.xlsx) et CSV pour n'importe quelle entité (par réflexion).</summary>
public static class ExportService
{
    public static void ExportExcel(IEnumerable items, Type type, string path)
    {
        var props = Reflect.GridProps(type);
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Export");
        for (var c = 0; c < props.Count; c++)
        {
            ws.Cell(1, c + 1).Value = props[c].Name;
            ws.Cell(1, c + 1).Style.Font.Bold = true;
        }
        var r = 2;
        foreach (var item in items)
        {
            for (var c = 0; c < props.Count; c++)
            {
                var v = props[c].GetValue(item);
                if (v is Enum) v = v.ToString();
                ws.Cell(r, c + 1).Value = XLCellValue.FromObject(v);
            }
            r++;
        }
        ws.Columns().AdjustToContents();
        wb.SaveAs(path);
    }

    public static void ExportCsv(IEnumerable items, Type type, string path)
    {
        var props = Reflect.GridProps(type);
        using var w = new StreamWriter(path, false, new UTF8Encoding(true));
        using var csv = new CsvWriter(w, new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = ";" });
        foreach (var p in props) csv.WriteField(p.Name);
        csv.NextRecord();
        foreach (var item in items)
        {
            foreach (var p in props)
            {
                var v = p.GetValue(item);
                csv.WriteField(v is DateTime d ? d.ToString("yyyy-MM-dd HH:mm") : Convert.ToString(v, CultureInfo.InvariantCulture));
            }
            csv.NextRecord();
        }
    }

    public static List<object> Import(Type type, string path)
        => Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase) ? ImportCsv(type, path) : ImportExcel(type, path);

    public static List<object> ImportExcel(Type type, string path)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheet(1);
        var headers = ws.Row(1).CellsUsed().ToDictionary(c => c.Address.ColumnNumber, c => c.GetString().Trim());
        var list = new List<object>();
        foreach (var row in ws.RowsUsed().Skip(1))
        {
            var d = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var (col, name) in headers)
            {
                var cell = row.Cell(col);
                d[name] = cell.DataType == XLDataType.DateTime ? cell.GetDateTime().ToString("o") : cell.GetString();
            }
            list.Add(Reflect.Build(type, d));
        }
        return list;
    }

    public static List<object> ImportCsv(Type type, string path)
    {
        var first = File.ReadLines(path).FirstOrDefault() ?? "";
        var delimiter = first.Contains(';') ? ";" : ",";
        using var reader = new StreamReader(path, Encoding.UTF8);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = delimiter });
        csv.Read(); csv.ReadHeader();
        var headers = csv.HeaderRecord ?? Array.Empty<string>();
        var list = new List<object>();
        while (csv.Read())
        {
            var d = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in headers) d[h.Trim()] = csv.GetField(h);
            list.Add(Reflect.Build(type, d));
        }
        return list;
    }
}
