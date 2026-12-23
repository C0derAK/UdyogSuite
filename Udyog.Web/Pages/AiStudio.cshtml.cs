using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Text;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages;

[Authorize(Roles = "Owner,SuperAdmin")]
[RequestSizeLimit(52_428_800)] // 50 MB upload cap for custom .onnx / .zip models
public class AiStudioModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly SalesForecastService _forecast;
    private readonly ReportExportService _exporter;
    private readonly ITenantService _tenant;

    public AiStudioModel(AppDbContext db, SalesForecastService forecast, ReportExportService exporter, ITenantService tenant)
    {
        _db = db;
        _forecast = forecast;
        _exporter = exporter;
        _tenant = tenant;
    }

    public List<AiModelMetadata> AvailableModels { get; set; } = new();
    public List<DailySalesRecord> HistoricalSales { get; set; } = new();
    public List<ForecastResultDto> Predictions { get; set; } = new();

    [BindProperty(SupportsGet = true)] public int ForecastDays { get; set; } = 14;
    [BindProperty(SupportsGet = true)] public int? SelectedModelId { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        AvailableModels = await _db.AiModels
            .Where(m => m.BusinessId == bizId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();

        HistoricalSales = await GetNormalizedDbHistoryAsync(bizId);

        var activeModel = SelectedModelId.HasValue
            ? AvailableModels.FirstOrDefault(m => m.Id == SelectedModelId)
            : AvailableModels.FirstOrDefault(m => m.IsActive) ?? AvailableModels.FirstOrDefault();

        if (activeModel != null && HistoricalSales.Any() && activeModel.ModelBytes.Length > 0)
        {
            Predictions = _forecast.PredictNextDaysFromBytes(
                activeModel.ModelBytes,
                activeModel.EngineType,
                activeModel.DisplayName,
                HistoricalSales,
                ForecastDays);
        }
    }

    // 1. Train ML.NET model directly from live SQL billing records
    public async Task<IActionResult> OnPostTrainFromDbAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var history = await GetNormalizedDbHistoryAsync(bizId);
        if (history.Count < 5)
        {
            StatusMessage = "Need at least 5 days of billing invoices to train a model.";
            return RedirectToPage();
        }

        byte[] modelBytes = _forecast.TrainMlNetToBytes(history);
        await DeactivateBusinessModelsAsync(bizId);

        _db.AiModels.Add(new AiModelMetadata
        {
            BusinessId = bizId,
            DisplayName = $"Billing DB Auto-Model ({DateTime.Now:dd MMM HH:mm})",
            FileName = $"db_mlnet_{DateTime.UtcNow:yyyyMMddHHmmss}.zip",
            EngineType = "MLNET",
            SourceType = "BillingDB",
            ModelBytes = modelBytes,
            IsActive = true
        });
        await _db.SaveChangesAsync();
        StatusMessage = "Trained new ML.NET model from live billing records!";
        return RedirectToPage();
    }

    // 2. Train from uploaded CSV or Excel (.xlsx) sales dataset
    public async Task<IActionResult> OnPostTrainFromFileAsync(IFormFile salesDataFile)
    {
        if (salesDataFile == null || salesDataFile.Length == 0) return RedirectToPage();
        int bizId = _tenant.GetCurrentBusinessId();
        var records = _forecast.ParseUploadedFile(salesDataFile);

        byte[] modelBytes = _forecast.TrainMlNetToBytes(records);
        await DeactivateBusinessModelsAsync(bizId);

        _db.AiModels.Add(new AiModelMetadata
        {
            BusinessId = bizId,
            DisplayName = $"Dataset Model ({salesDataFile.FileName})",
            FileName = $"csv_mlnet_{DateTime.UtcNow:yyyyMMddHHmmss}.zip",
            EngineType = "MLNET",
            SourceType = "UploadedCSV",
            ModelBytes = modelBytes,
            IsActive = true
        });
        await _db.SaveChangesAsync();
        StatusMessage = $"Model trained from {salesDataFile.FileName}!";
        return RedirectToPage();
    }

    // 3. Upload externally trained Python (.onnx) or C# ML.NET (.zip) model into SQL
    public async Task<IActionResult> OnPostUploadModelAsync(IFormFile modelFile, string customLabel)
    {
        if (modelFile == null || modelFile.Length == 0) return RedirectToPage();
        int bizId = _tenant.GetCurrentBusinessId();

        byte[] bytes = await _forecast.ReadUploadedModelBytesAsync(modelFile);
        string ext = Path.GetExtension(modelFile.FileName).ToLowerInvariant();
        await DeactivateBusinessModelsAsync(bizId);

        _db.AiModels.Add(new AiModelMetadata
        {
            BusinessId = bizId,
            DisplayName = string.IsNullOrWhiteSpace(customLabel) ? Path.GetFileNameWithoutExtension(modelFile.FileName) : customLabel.Trim(),
            FileName = modelFile.FileName,
            EngineType = ext == ".onnx" ? "ONNX" : "MLNET",
            SourceType = "UploadedModel",
            ModelBytes = bytes,
            IsActive = true
        });
        await _db.SaveChangesAsync();
        StatusMessage = $"Uploaded {(ext == ".onnx" ? "Python ONNX" : "ML.NET")} model ({Math.Round(bytes.Length / 1024.0, 1)} KB)!";
        return RedirectToPage();
    }

    // 4. Export normalized 4-feature CSV for local Python training
    public async Task<IActionResult> OnGetExportTrainingCsvAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var history = await GetNormalizedDbHistoryAsync(bizId);
        var sb = new StringBuilder();
        sb.AppendLine("Date,DayIndex,DayOfWeek,Month,Prev7DayAvg,TotalSales");
        foreach (var r in history)
            sb.AppendLine($"{r.Date:yyyy-MM-dd},{r.DayIndex},{r.DayOfWeek},{r.Month},{r.Prev7DayAvg:F2},{r.TotalSales:F2}");

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "udyog_training_data.csv");
    }

    // 5. Download Forecast Report (CSV, Excel, or PDF)
    public async Task<IActionResult> OnGetDownloadAsync(string format = "csv", int days = 14)
    {
        ForecastDays = days;
        await OnGetAsync();
        int bizId = _tenant.GetCurrentBusinessId();
        var bizName = await _db.Businesses.Where(b => b.Id == bizId).Select(b => b.Name).FirstOrDefaultAsync() ?? "Udyog";

        return format.ToLowerInvariant() switch
        {
            "xlsx" => File(_exporter.ExportExcel(Predictions), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Udyog_Forecast.xlsx"),
            "pdf"  => File(_exporter.ExportPdf(Predictions, bizName), "application/pdf", "Udyog_Forecast.pdf"),
            _      => File(_exporter.ExportCsv(Predictions), "text/csv", "Udyog_Forecast.csv")
        };
    }

    private async Task<List<DailySalesRecord>> GetNormalizedDbHistoryAsync(int bizId)
    {
        var grouped = await _db.Invoices
            .Where(i => i.BusinessId == bizId)
            .GroupBy(i => i.InvoiceDate.Date)
            .Select(g => new { Date = g.Key, Total = (float)g.Sum(x => (double)x.GrandTotal) })
            .OrderBy(x => x.Date)
            .ToListAsync();

        return _forecast.BuildFeatures(grouped.Select(x => (x.Date, x.Total)).ToList());
    }

    private async Task DeactivateBusinessModelsAsync(int bizId)
    {
        foreach (var m in await _db.AiModels.Where(x => x.BusinessId == bizId && x.IsActive).ToListAsync())
            m.IsActive = false;
    }
}
