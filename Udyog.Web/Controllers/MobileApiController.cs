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
    private readonly ITenantService _tenant;
    private readonly BillingService _billing;
    private readonly SalesForecastService _forecast;
    private readonly BusinessThemeService _theme;

    public MobileApiController(
        AppDbContext db,
        ITenantService tenant,
        BillingService billing,
        SalesForecastService forecast,
        BusinessThemeService theme)
    {
        _db = db;
        _tenant = tenant;
        _billing = billing;
        _forecast = forecast;
        _theme = theme;
    }

    [HttpGet("theme")]
    public async Task<IActionResult> GetTheme() => Ok(await _theme.GetCurrentUiAsync());

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var biz = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == bizId);

        var allDocs = await _db.Invoices
            .Include(i => i.Party)
            .Include(i => i.Items)
            .Where(i => i.BusinessId == bizId)
            .OrderByDescending(i => i.InvoiceDate)
            .ToListAsync();

        var sales = allDocs.Where(i => i.DocumentType == "TaxInvoice").ToList();
        var returns = allDocs.Where(i => i.DocumentType == "CreditNote").ToList();

        decimal totalRevenue = Math.Max(0, sales.Sum(i => i.GrandTotal) - returns.Sum(i => i.GrandTotal));
        decimal totalPurchases = (await _db.PurchaseInvoices
            .Where(p => p.BusinessId == bizId)
            .Select(p => p.GrandTotal)
            .ToListAsync()).Sum();
        decimal totalExpenses = (await _db.Expenses
            .Where(e => e.BusinessId == bizId)
            .Select(e => e.Amount)
            .ToListAsync()).Sum();
        decimal netProfit = totalRevenue - totalPurchases - totalExpenses;

        var lowStock = (await _db.Items
            .Where(i => i.BusinessId == bizId && i.StockQty <= i.LowStockAlert)
            .ToListAsync())
            .OrderBy(i => i.StockQty)
            .Select(i => new { i.Id, i.Name, i.StockQty, i.Unit })
            .ToList();

        return Ok(new
        {
            planName = biz.PlanName,
            upiId = biz.UpiId,
            totalRevenue,
            totalPurchases,
            totalExpenses,
            netProfit,
            totalGst = Math.Max(0, sales.Sum(i => i.TotalCGST + i.TotalSGST + i.TotalIGST) - returns.Sum(i => i.TotalCGST + i.TotalSGST + i.TotalIGST)),
            pendingKhata = sales.Sum(i => i.BalanceDue),
            invoiceCount = sales.Count,
            lowStockCount = lowStock.Count,
            lowStockItems = lowStock,
            recentInvoices = allDocs.Take(10).Select(i => new
            {
                i.Id,
                i.DocumentType,
                i.InvoiceNumber,
                partyName = i.Party?.Name ?? "Walk-in",
                partyPhone = i.Party?.Phone ?? "",
                date = i.InvoiceDate.ToLocalTime().ToString("dd MMM"),
                i.GrandTotal,
                i.AmountPaid,
                i.BalanceDue,
                items = i.Items.Select(l => new { l.ItemName, l.Qty, l.LineTotal })
            })
        });
    }

    public class MobileExpensePayload
    {
        public string Category { get; set; } = "General";
        public string Title { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string PaymentMode { get; set; } = "Cash";
    }

    [HttpPost("expenses")]
    public async Task<IActionResult> AddExpense([FromBody] MobileExpensePayload payload)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        if (string.IsNullOrWhiteSpace(payload.Title) || payload.Amount <= 0)
            return BadRequest(new { message = "Title and positive amount are required." });

        _db.Expenses.Add(new BusinessExpense
        {
            BusinessId = bizId,
            Category = string.IsNullOrWhiteSpace(payload.Category) ? "General" : payload.Category.Trim(),
            Title = payload.Title.Trim(),
            Amount = payload.Amount,
            PaymentMode = string.IsNullOrWhiteSpace(payload.PaymentMode) ? "Cash" : payload.PaymentMode.Trim(),
            ExpenseDate = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }

    [HttpGet("parties")]
    public async Task<IActionResult> GetParties()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var parties = await _db.Parties
            .Where(p => p.BusinessId == bizId)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.Phone, p.StateCode, p.GSTIN, p.PartyType })
            .ToListAsync();
        return Ok(parties);
    }

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var items = await _db.Items
            .Where(i => i.BusinessId == bizId)
            .OrderBy(i => i.Name)
            .Select(i => new { i.Id, i.Name, i.SkuBarcode, i.HsnSac, i.BatchNumber, i.SalePrice, i.TaxRate, i.StockQty, i.Unit })
            .ToListAsync();
        return Ok(items);
    }

    public class MobileInvoicePayload
    {
        public Guid ClientUuid { get; set; } = Guid.NewGuid();
        public int PartyId { get; set; }
        public string DocumentType { get; set; } = "TaxInvoice";
        public decimal AmountPaid { get; set; }
        public List<MobileLineDto> Items { get; set; } = new();
    }

    public class MobileLineDto
    {
        public int ItemId { get; set; }
        public decimal Qty { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxRate { get; set; }
    }

    [HttpPost("sync-invoices")]
    public async Task<IActionResult> SyncInvoices([FromBody] List<MobileInvoicePayload> batch)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var synced = new List<object>();
        var syncedUuids = new List<Guid>();

        foreach (var p in batch)
        {
            var inv = new Invoice
            {
                BusinessId = bizId,
                ClientUuid = p.ClientUuid == Guid.Empty ? Guid.NewGuid() : p.ClientUuid,
                PartyId = p.PartyId,
                DocumentType = string.IsNullOrWhiteSpace(p.DocumentType) ? "TaxInvoice" : p.DocumentType,
                AmountPaid = p.AmountPaid,
                Items = p.Items.Select(l => new InvoiceItem
                {
                    ItemId = l.ItemId,
                    Qty = l.Qty,
                    Rate = l.Rate,
                    DiscountPercent = l.DiscountPercent,
                    TaxRate = l.TaxRate
                }).ToList()
            };
            var created = await _billing.CreateSaleInvoiceAsync(inv);
            syncedUuids.Add(created.ClientUuid);
            synced.Add(new { created.ClientUuid, created.InvoiceNumber, created.GrandTotal });
        }
        return Ok(new { syncedCount = synced.Count, syncedUuids, invoices = synced });
    }

    [HttpGet("forecast")]
    [HttpGet("ai-forecast")]
    public async Task<IActionResult> GetAiForecast([FromQuery] int days = 7)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var model = await _db.AiModels
            .Where(m => m.BusinessId == bizId && m.IsActive)
            .OrderByDescending(m => m.Id)
            .FirstOrDefaultAsync();

        if (model == null)
            return Ok(new { modelName = "None", engine = "None", predictedTotal = 0, daily = Array.Empty<object>() });

        var invoices = await _db.Invoices
            .AsNoTracking()
            .Where(i => i.BusinessId == bizId && i.DocumentType == "TaxInvoice")
            .ToListAsync();

        var orderedDaily = invoices
            .GroupBy(i => i.InvoiceDate.Date)
            .OrderBy(g => g.Key)
            .Select(g => (Date: g.Key, Sales: (float)g.Sum(x => x.GrandTotal)))
            .ToList();

        var history = _forecast.BuildFeatures(orderedDaily);
        var predictions = _forecast.PredictNextDaysFromBytes(
            model.ModelBytes,
            model.EngineType,
            model.DisplayName,
            history,
            Math.Clamp(days, 1, 30));

        return Ok(new
        {
            model.DisplayName,
            modelName = model.DisplayName,
            engine = model.EngineType,
            predictedTotal = predictions.Sum(x => x.PredictedAmount),
            daily = predictions.Select(x => new { date = x.Date.ToString("dd MMM"), predictedAmount = x.PredictedAmount })
        });
    }
}



// using Microsoft.AspNetCore.Authentication.JwtBearer;
// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.Mvc;
// using Microsoft.EntityFrameworkCore;
// using Udyog.Data;
// using Udyog.Models;
// using Udyog.Services;

// namespace Udyog.Controllers;

// [ApiController]
// [Route("api/mobile")]
// [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
// public class MobileApiController : ControllerBase
// {
//     private readonly AppDbContext _db;
//     private readonly ITenantService _tenant;
//     private readonly BillingService _billing;
//     private readonly SalesForecastService _forecast;
//     private readonly BusinessThemeService _theme;

//     public MobileApiController(
//         AppDbContext db,
//         ITenantService tenant,
//         BillingService billing,
//         SalesForecastService forecast,
//         BusinessThemeService theme)
//     {
//         _db = db;
//         _tenant = tenant;
//         _billing = billing;
//         _forecast = forecast;
//         _theme = theme;
//     }

//     [HttpGet("theme")]
//     public async Task<IActionResult> GetTheme() => Ok(await _theme.GetCurrentUiAsync());

//     [HttpGet("dashboard")]
//     public async Task<IActionResult> GetDashboard()
//     {
//         int bizId = _tenant.GetCurrentBusinessId();
//         var invoices = await _db.Invoices
//             .Include(i => i.Party)
//             .Where(i => i.BusinessId == bizId)
//             .OrderByDescending(i => i.InvoiceDate)
//             .ToListAsync();

//         var lowStock = (await _db.Items
//             .Where(i => i.BusinessId == bizId && i.StockQty <= i.LowStockAlert)
//             .ToListAsync())
//             .OrderBy(i => i.StockQty)
//             .Select(i => new { i.Id, i.Name, i.StockQty, i.Unit })
//             .ToList();

//         return Ok(new
//         {
//             totalRevenue = invoices.Sum(i => i.GrandTotal),
//             totalGst = invoices.Sum(i => i.TotalCGST + i.TotalSGST + i.TotalIGST),
//             pendingKhata = invoices.Sum(i => i.BalanceDue),
//             invoiceCount = invoices.Count,
//             lowStockCount = lowStock.Count,
//             lowStockItems = lowStock,
//             recentInvoices = invoices.Take(8).Select(i => new
//             {
//                 i.Id,
//                 i.InvoiceNumber,
//                 partyName = i.Party?.Name ?? "Walk-in",
//                 date = i.InvoiceDate.ToLocalTime().ToString("dd MMM"),
//                 i.GrandTotal,
//                 i.BalanceDue
//             })
//         });
//     }

//     [HttpGet("parties")]
//     public async Task<IActionResult> GetParties()
//     {
//         int bizId = _tenant.GetCurrentBusinessId();
//         var parties = await _db.Parties
//             .Where(p => p.BusinessId == bizId)
//             .OrderBy(p => p.Id)
//             .Select(p => new { p.Id, p.Name, p.StateCode, p.GSTIN })
//             .ToListAsync();
//         return Ok(parties);
//     }

//     [HttpGet("catalog")]
//     public async Task<IActionResult> GetCatalog()
//     {
//         int bizId = _tenant.GetCurrentBusinessId();
//         var items = await _db.Items
//             .Where(i => i.BusinessId == bizId)
//             .OrderBy(i => i.Name)
//             .Select(i => new
//             {
//                 i.Id,
//                 i.Name,
//                 hsnCode = i.HsnSac,
//                 skuBarcode = i.SkuBarcode,
//                 i.SalePrice,
//                 i.TaxRate,
//                 i.StockQty,
//                 i.Unit
//             })
//             .ToListAsync();
//         return Ok(items);
//     }

//     public class MobileInvoicePayload
//     {
//         public string ClientUuid { get; set; } = Guid.NewGuid().ToString();
//         public int PartyId { get; set; }
//         public decimal AmountPaid { get; set; }
//         public List<MobileLineDto> Items { get; set; } = new();
//     }

//     public class MobileLineDto
//     {
//         public int ItemId { get; set; }
//         public decimal Qty { get; set; }
//         public decimal Rate { get; set; }
//         public decimal TaxRate { get; set; }
//     }

//     [HttpPost("sync-invoices")]
//     public async Task<IActionResult> SyncInvoices([FromBody] List<MobileInvoicePayload> batch)
//     {
//         int bizId = _tenant.GetCurrentBusinessId();
//         var synced = new List<object>();
//         var syncedUuids = new List<string>();

//         foreach (var p in batch)
//         {
//             var clientGuid = Guid.TryParse(p.ClientUuid, out var parsed) ? parsed : Guid.NewGuid();
//             var inv = new Invoice
//             {
//                 BusinessId = bizId,
//                 ClientUuid = clientGuid,
//                 PartyId = p.PartyId,
//                 AmountPaid = p.AmountPaid,
//                 Items = p.Items.Select(l => new InvoiceItem
//                 {
//                     ItemId = l.ItemId,
//                     Qty = l.Qty,
//                     Rate = l.Rate,
//                     TaxRate = l.TaxRate
//                 }).ToList()
//             };
//             var created = await _billing.CreateSaleInvoiceAsync(inv);
//             syncedUuids.Add(created.ClientUuid.ToString());
//             synced.Add(new { clientUuid = created.ClientUuid.ToString(), created.InvoiceNumber, created.GrandTotal });
//         }
//         return Ok(new { syncedCount = synced.Count, syncedUuids, invoices = synced });
//     }

//     [HttpGet("forecast")]
//     [HttpGet("ai-forecast")]
//     public async Task<IActionResult> GetAiForecast([FromQuery] int days = 7)
//     {
//         int bizId = _tenant.GetCurrentBusinessId();
//         var model = await _db.AiModels
//             .Where(m => m.BusinessId == bizId && m.IsActive)
//             .OrderByDescending(m => m.Id)
//             .FirstOrDefaultAsync();

//         if (model == null)
//             return Ok(new { modelName = "None", engine = "None", predictedTotal = 0, daily = Array.Empty<object>() });

//         var rawSales = (await _db.Invoices
//             .Where(i => i.BusinessId == bizId)
//             .ToListAsync())
//             .GroupBy(i => i.InvoiceDate.Date)
//             .OrderBy(g => g.Key)
//             .Select(g => (g.Key, (float)g.Sum(x => x.GrandTotal)))
//             .ToList();

//         var history = _forecast.BuildFeatures(rawSales);
//         var predictions = _forecast.PredictNextDaysFromBytes(
//             model.ModelBytes,
//             model.EngineType,
//             model.DisplayName,
//             history,
//             Math.Clamp(days, 1, 30));

//         return Ok(new
//         {
//             model.DisplayName,
//             modelName = model.DisplayName,
//             engine = model.EngineType,
//             predictedTotal = predictions.Sum(x => x.PredictedAmount),
//             daily = predictions.Select(x => new { date = x.Date.ToString("dd MMM"), x.PredictedAmount })
//         });
//     }
// }
