using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Controllers;

[ApiController]
[Route("api/mobile")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class MobileApiController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BillingService _billing;
    private readonly SalesForecastService _forecast;
    private readonly ITenantService _tenant;

    public MobileApiController(AppDbContext db, BillingService billing, SalesForecastService forecast, ITenantService tenant)
    {
        _db = db;
        _billing = billing;
        _forecast = forecast;
        _tenant = tenant;
    }

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        return Ok(new
        {
            items = await _db.Items.Where(i => i.BusinessId == bizId).ToListAsync(),
            parties = await _db.Parties.Where(p => p.BusinessId == bizId).ToListAsync()
        });
    }

    [HttpGet("theme")]
    public async Task<IActionResult> GetBusinessTheme()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var biz = await _db.Businesses.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bizId);
        if (biz == null) return NotFound();

        var (itemLabel, partyLabel) = biz.IndustryPreset switch
        {
            "Pharma"      => ("Medicine / Drug", "Patient / Chemist"),
            "Wholesale"   => ("Bulk SKU / Case", "Distributor / Dealer"),
            "Electronics" => ("Product / Model", "Client / Enterprise"),
            _             => ("Item / Product", "Customer / Party")
        };

        return Ok(new
        {
            businessName = biz.Name,
            industryPreset = biz.IndustryPreset,
            brandColor = biz.BrandColor,
            defaultColorMode = biz.DefaultColorMode,
            itemLabel,
            partyLabel
        });
    }

    [HttpPost("sync-invoices")]
    public async Task<IActionResult> SyncInvoices([FromBody] List<Invoice> offlineInvoices)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var syncedIds = new List<Guid>();
        foreach (var inv in offlineInvoices)
        {
            inv.BusinessId = bizId;
            await _billing.CreateSaleInvoiceAsync(inv);
            syncedIds.Add(inv.ClientUuid);
        }
        return Ok(new { syncedCount = syncedIds.Count, syncedUuids = syncedIds });
    }

    [HttpGet("forecast")]
    public async Task<IActionResult> GetMobileForecast([FromQuery] int days = 7)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var active = await _db.AiModels.FirstOrDefaultAsync(m => m.BusinessId == bizId && m.IsActive);
        if (active == null)
            return Ok(new { modelName = "None", engine = "-", predictedTotal = 0, daily = Array.Empty<object>() });

        var grouped = await _db.Invoices
            .Where(i => i.BusinessId == bizId)
            .GroupBy(i => i.InvoiceDate.Date)
            .Select(g => new { Date = g.Key, Total = (float)g.Sum(x => (double)x.GrandTotal) })
            .OrderBy(x => x.Date)
            .ToListAsync();

        var history = _forecast.BuildFeatures(grouped.Select(x => (x.Date, x.Total)).ToList());
        var preds = _forecast.PredictNextDaysFromBytes(active.ModelBytes, active.EngineType, active.DisplayName, history, days);

        return Ok(new
        {
            modelName = active.DisplayName,
            engine = active.EngineType,
            predictedTotal = preds.Sum(p => p.PredictedAmount),
            daily = preds
        });
    }
}
