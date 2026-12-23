using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages;

[Authorize(Roles = "Owner,SuperAdmin")]
public class DashboardModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly ITenantService _tenant;

    public DashboardModel(AppDbContext db, ITenantService tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public Models.Business CurrentBusiness { get; set; } = new();
    public decimal TotalRevenue { get; set; }
    public decimal ThisMonthRevenue { get; set; }
    public decimal TotalGstCollected { get; set; }
    public decimal TotalCgst { get; set; }
    public decimal TotalSgst { get; set; }
    public decimal TotalIgst { get; set; }
    public decimal PendingReceivables { get; set; }
    public int TotalInvoicesCount { get; set; }

    public List<Invoice> RecentInvoices { get; set; } = new();
    public List<Item> LowStockItems { get; set; } = new();
    public List<string> ChartDates { get; set; } = new();
    public List<decimal> ChartRevenues { get; set; } = new();

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        CurrentBusiness = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == bizId);

        var allInvoices = await _db.Invoices
            .Include(i => i.Party)
            .Where(i => i.BusinessId == bizId)
            .OrderByDescending(i => i.InvoiceDate)
            .ToListAsync();

        var now = DateTime.UtcNow;
        TotalInvoicesCount = allInvoices.Count;
        TotalRevenue = allInvoices.Sum(i => i.GrandTotal);
        ThisMonthRevenue = allInvoices
            .Where(i => i.InvoiceDate.Month == now.Month && i.InvoiceDate.Year == now.Year)
            .Sum(i => i.GrandTotal);

        TotalCgst = allInvoices.Sum(i => i.TotalCGST);
        TotalSgst = allInvoices.Sum(i => i.TotalSGST);
        TotalIgst = allInvoices.Sum(i => i.TotalIGST);
        TotalGstCollected = TotalCgst + TotalSgst + TotalIgst;
        PendingReceivables = allInvoices.Sum(i => i.BalanceDue);

        RecentInvoices = allInvoices.Take(8).ToList();

        LowStockItems = (await _db.Items
            .Where(i => i.BusinessId == bizId && i.StockQty <= i.LowStockAlert)
            .ToListAsync())
            .OrderBy(i => i.StockQty)
            .ToList();

        // Last 10 active billing days for trend chart
        var dailyTrend = allInvoices
            .GroupBy(i => i.InvoiceDate.Date)
            .OrderBy(g => g.Key)
            .TakeLast(10)
            .ToList();

        ChartDates = dailyTrend.Select(g => g.Key.ToString("dd MMM")).ToList();
        ChartRevenues = dailyTrend.Select(g => g.Sum(x => x.GrandTotal)).ToList();
    }
}
