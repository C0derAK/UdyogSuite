using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    public decimal TotalPurchases { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal NetProfit { get; set; }
    public decimal TotalGstCollected { get; set; }
    public decimal TotalCgst { get; set; }
    public decimal TotalSgst { get; set; }
    public decimal TotalIgst { get; set; }
    public decimal PendingReceivables { get; set; }
    public int TotalInvoicesCount { get; set; }
    public int ThisMonthInvoicesCount { get; set; }

    public List<Invoice> RecentInvoices { get; set; } = new();
    public List<Item> LowStockItems { get; set; } = new();
    public List<Item> ExpiringSoonItems { get; set; } = new();
    public List<BusinessExpense> RecentExpenses { get; set; } = new();
    public List<string> ChartDates { get; set; } = new();
    public List<decimal> ChartRevenues { get; set; } = new();

    [BindProperty] public string ExpenseCategory { get; set; } = "General";
    [BindProperty] public string ExpenseTitle { get; set; } = string.Empty;
    [BindProperty] public decimal ExpenseAmount { get; set; }
    [BindProperty] public string ExpenseMode { get; set; } = "Cash";
    [TempData] public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        CurrentBusiness = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == bizId);

        var allDocs = await _db.Invoices
            .Include(i => i.Party)
            .Where(i => i.BusinessId == bizId)
            .OrderByDescending(i => i.InvoiceDate)
            .ToListAsync();

        var salesInvoices = allDocs.Where(i => i.DocumentType == "TaxInvoice").ToList();
        var creditNotes = allDocs.Where(i => i.DocumentType == "CreditNote").ToList();

        var now = DateTime.UtcNow;
        TotalInvoicesCount = salesInvoices.Count;
        ThisMonthInvoicesCount = salesInvoices.Count(i => i.InvoiceDate.Month == now.Month && i.InvoiceDate.Year == now.Year);

        decimal grossSales = salesInvoices.Sum(i => i.GrandTotal);
        decimal returnsTotal = creditNotes.Sum(i => i.GrandTotal);
        TotalRevenue = Math.Max(0, grossSales - returnsTotal);

        ThisMonthRevenue = salesInvoices
            .Where(i => i.InvoiceDate.Month == now.Month && i.InvoiceDate.Year == now.Year)
            .Sum(i => i.GrandTotal)
            - creditNotes
            .Where(i => i.InvoiceDate.Month == now.Month && i.InvoiceDate.Year == now.Year)
            .Sum(i => i.GrandTotal);

        var purchaseTotals = await _db.PurchaseInvoices
            .Where(p => p.BusinessId == bizId)
            .Select(p => p.GrandTotal)
            .ToListAsync();
        TotalPurchases = purchaseTotals.Sum();

        RecentExpenses = await _db.Expenses
            .Where(e => e.BusinessId == bizId)
            .OrderByDescending(e => e.ExpenseDate)
            .ToListAsync();

        TotalExpenses = RecentExpenses.Sum(e => e.Amount);
        NetProfit = TotalRevenue - TotalPurchases - TotalExpenses;

        TotalCgst = Math.Max(0, salesInvoices.Sum(i => i.TotalCGST) - creditNotes.Sum(i => i.TotalCGST));
        TotalSgst = Math.Max(0, salesInvoices.Sum(i => i.TotalSGST) - creditNotes.Sum(i => i.TotalSGST));
        TotalIgst = Math.Max(0, salesInvoices.Sum(i => i.TotalIGST) - creditNotes.Sum(i => i.TotalIGST));
        TotalGstCollected = TotalCgst + TotalSgst + TotalIgst;
        PendingReceivables = salesInvoices.Sum(i => i.BalanceDue);

        RecentInvoices = allDocs.Take(8).ToList();

        var allItems = await _db.Items.Where(i => i.BusinessId == bizId).ToListAsync();
        LowStockItems = allItems
            .Where(i => i.StockQty <= i.LowStockAlert)
            .OrderBy(i => i.StockQty)
            .ToList();

        ExpiringSoonItems = allItems
            .Where(i => i.ExpiryDate.HasValue && i.ExpiryDate.Value <= now.AddDays(30))
            .OrderBy(i => i.ExpiryDate)
            .ToList();

        var dailyTrend = salesInvoices
            .GroupBy(i => i.InvoiceDate.Date)
            .OrderBy(g => g.Key)
            .TakeLast(10)
            .ToList();

        ChartDates = dailyTrend.Select(g => g.Key.ToString("dd MMM")).ToList();
        ChartRevenues = dailyTrend.Select(g => g.Sum(x => x.GrandTotal)).ToList();
    }

    public async Task<IActionResult> OnPostAddExpenseAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        if (string.IsNullOrWhiteSpace(ExpenseTitle) || ExpenseAmount <= 0)
        {
            StatusMessage = "Enter a valid expense title and amount.";
            return RedirectToPage();
        }

        _db.Expenses.Add(new BusinessExpense
        {
            BusinessId = bizId,
            Category = string.IsNullOrWhiteSpace(ExpenseCategory) ? "General" : ExpenseCategory,
            Title = ExpenseTitle.Trim(),
            Amount = ExpenseAmount,
            PaymentMode = string.IsNullOrWhiteSpace(ExpenseMode) ? "Cash" : ExpenseMode,
            ExpenseDate = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        StatusMessage = $"Logged expense '{ExpenseTitle.Trim()}' (₹{ExpenseAmount:N2}).";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteExpenseAsync(int id)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var exp = await _db.Expenses.FirstOrDefaultAsync(e => e.Id == id && e.BusinessId == bizId);
        if (exp != null)
        {
            _db.Expenses.Remove(exp);
            await _db.SaveChangesAsync();
            StatusMessage = $"Removed expense '{exp.Title}'.";
        }
        return RedirectToPage();
    }
}
