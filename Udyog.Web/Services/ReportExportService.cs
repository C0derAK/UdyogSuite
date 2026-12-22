using ClosedXML.Excel;
using CsvHelper;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using Udyog.Models;

namespace Udyog.Services;

public class ReportExportService
{
    public byte[] ExportCsv(IEnumerable<ForecastResultDto> rows)
    {
        using var ms = new MemoryStream();
        using var writer = new StreamWriter(ms);
        using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
        csv.WriteRecords(rows);
        writer.Flush();
        return ms.ToArray();
    }

    public byte[] ExportExcel(IEnumerable<ForecastResultDto> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Sales Forecast");
        ws.Cell(1, 1).Value = "Date";
        ws.Cell(1, 2).Value = "Predicted Sales (INR)";
        ws.Cell(1, 3).Value = "Model Used";
        ws.Row(1).Style.Font.Bold = true;

        int r = 2;
        foreach (var item in rows)
        {
            ws.Cell(r, 1).Value = item.Date.ToString("yyyy-MM-dd");
            ws.Cell(r, 2).Value = Math.Round(item.PredictedAmount, 2);
            ws.Cell(r, 3).Value = item.ModelUsed;
            r++;
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportPdf(List<ForecastResultDto> rows, string businessName)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Header().Text($"{businessName} — AI Sales Forecast Report").FontSize(18).Bold().FontColor(Colors.Blue.Darken2);
                page.Content().PaddingVertical(15).Table(table =>
                {
                    table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(2); });
                    table.Header(h =>
                    {
                        h.Cell().Text("Date").Bold();
                        h.Cell().Text("Predicted Sales (INR)").Bold();
                        h.Cell().Text("AI Model").Bold();
                    });
                    foreach (var row in rows)
                    {
                        table.Cell().Text(row.Date.ToString("dd MMM yyyy"));
                        table.Cell().Text($"INR {row.PredictedAmount:N2}");
                        table.Cell().Text(row.ModelUsed);
                    }
                });
            });
        }).GeneratePdf();
    }

    public byte[] ExportGstr1Excel(List<Invoice> invoices)
    {
        using var wb = new XLWorkbook();

        // Tab 1: All Sales Register (B2B & B2C)
        var ws1 = wb.Worksheets.Add("GSTR1_Sales_Register");
        string[] headers = { "Invoice No", "Invoice Date", "Customer Name", "Customer GSTIN", "Place of Supply", "Taxable Value", "CGST", "SGST", "IGST", "Invoice Total" };
        for (int c = 0; c < headers.Length; c++)
        {
            ws1.Cell(1, c + 1).Value = headers[c];
            ws1.Cell(1, c + 1).Style.Font.Bold = true;
        }

        int row = 2;
        foreach (var inv in invoices.OrderBy(i => i.InvoiceDate))
        {
            ws1.Cell(row, 1).Value = inv.InvoiceNumber;
            ws1.Cell(row, 2).Value = inv.InvoiceDate.ToString("dd-MMM-yyyy");
            ws1.Cell(row, 3).Value = inv.Party?.Name ?? "Walk-in";
            ws1.Cell(row, 4).Value = string.IsNullOrWhiteSpace(inv.Party?.GSTIN) ? "URP (B2C)" : inv.Party.GSTIN;
            ws1.Cell(row, 5).Value = inv.PlaceOfSupplyStateCode;
            ws1.Cell(row, 6).Value = inv.SubTotal;
            ws1.Cell(row, 7).Value = inv.TotalCGST;
            ws1.Cell(row, 8).Value = inv.TotalSGST;
            ws1.Cell(row, 9).Value = inv.TotalIGST;
            ws1.Cell(row, 10).Value = inv.GrandTotal;
            row++;
        }
        ws1.Columns().AdjustToContents();

        // Tab 2: GST Rate-Wise Summary
        var ws2 = wb.Worksheets.Add("Tax_Rate_Summary");
        ws2.Cell(1, 1).Value = "GST Rate (%)";
        ws2.Cell(1, 2).Value = "Total Taxable Value";
        ws2.Cell(1, 3).Value = "Total CGST";
        ws2.Cell(1, 4).Value = "Total SGST";
        ws2.Cell(1, 5).Value = "Total IGST";
        ws2.Row(1).Style.Font.Bold = true;

        var rateGroups = invoices.SelectMany(i => i.Items)
            .GroupBy(li => li.TaxRate)
            .OrderBy(g => g.Key);

        int r2 = 2;
        foreach (var g in rateGroups)
        {
            ws2.Cell(r2, 1).Value = g.Key;
            ws2.Cell(r2, 2).Value = g.Sum(x => x.TaxableValue);
            ws2.Cell(r2, 3).Value = g.Sum(x => x.CGST);
            ws2.Cell(r2, 4).Value = g.Sum(x => x.SGST);
            ws2.Cell(r2, 5).Value = g.Sum(x => x.IGST);
            r2++;
        }
        ws2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
