using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages.Business;

[Authorize]
public class SettingsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly ITenantService _tenant;
    private readonly ReportExportService _exporter;

    public SettingsModel(AppDbContext db, ITenantService tenant, ReportExportService exporter)
    {
        _db = db;
        _tenant = tenant;
        _exporter = exporter;
    }

    [BindProperty] public Models.Business Biz { get; set; } = new();
    [BindProperty] public Item NewItem { get; set; } = new();
    [BindProperty] public Party NewParty { get; set; } = new();
    public List<Item> Items { get; set; } = new();
    public List<Party> Parties { get; set; } = new();

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        Biz = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        Items = await _db.Items.Where(i => i.BusinessId == bizId).ToListAsync();
        Parties = await _db.Parties.Where(p => p.BusinessId == bizId).ToListAsync();
    }

    public async Task<IActionResult> OnPostSaveAppearanceAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var dbBiz = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        dbBiz.IndustryPreset = Biz.IndustryPreset;
        dbBiz.BrandColor = Biz.BrandColor;
        dbBiz.SidebarStyle = Biz.SidebarStyle;
        dbBiz.DefaultColorMode = Biz.DefaultColorMode;
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSaveBusinessAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var dbBiz = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        dbBiz.Name = Biz.Name;
        dbBiz.GSTIN = Biz.GSTIN;
        dbBiz.StateCode = Biz.StateCode;
        dbBiz.Address = Biz.Address;
        dbBiz.UpiId = Biz.UpiId;
        dbBiz.InvoicePrefix = Biz.InvoicePrefix;
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddItemAsync()
    {
        NewItem.BusinessId = _tenant.GetCurrentBusinessId();
        _db.Items.Add(NewItem);
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateItemAsync(int id, decimal salePrice, decimal stockQty, decimal taxRate)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id && i.BusinessId == bizId);
        if (item != null)
        {
            item.SalePrice = salePrice;
            item.StockQty = stockQty;
            item.TaxRate = taxRate;
            await _db.SaveChangesAsync();
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteItemAsync(int id)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id && i.BusinessId == bizId);
        if (item != null)
        {
            _db.Items.Remove(item);
            await _db.SaveChangesAsync();
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddPartyAsync()
    {
        NewParty.BusinessId = _tenant.GetCurrentBusinessId();
        _db.Parties.Add(NewParty);
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnGetDownloadGstr1Async()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var invoices = await _db.Invoices
            .Include(i => i.Party)
            .Include(i => i.Items)
            .Where(i => i.BusinessId == bizId && i.InvoiceDate.Month == DateTime.UtcNow.Month && i.InvoiceDate.Year == DateTime.UtcNow.Year)
            .ToListAsync();

        var bytes = _exporter.ExportGstr1Excel(invoices);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Udyog_GSTR1_{DateTime.UtcNow:yyyy_MM}.xlsx");
    }
}
