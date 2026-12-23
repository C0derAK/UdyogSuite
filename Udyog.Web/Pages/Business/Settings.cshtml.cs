using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages.Business;

[Authorize(Roles = "Owner,SuperAdmin")]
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
    public List<AppUser> StaffMembers { get; set; } = new();

    // Staff / Cashier Sub-Account Inputs
    [BindProperty] public string StaffName { get; set; } = string.Empty;
    [BindProperty] public string StaffEmail { get; set; } = string.Empty;
    [BindProperty] public string StaffPassword { get; set; } = string.Empty;
    [BindProperty] public string StaffRole { get; set; } = "Cashier";

    [TempData] public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        Biz = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        Items = await _db.Items.Where(i => i.BusinessId == bizId).ToListAsync();
        Parties = await _db.Parties.Where(p => p.BusinessId == bizId).ToListAsync();
        StaffMembers = await _db.Users.Where(u => u.BusinessId == bizId).OrderBy(u => u.Id).ToListAsync();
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
        StatusMessage = "Workspace theme and industry preset applied.";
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
        StatusMessage = "Company & GST profile saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddItemAsync()
    {
        NewItem.BusinessId = _tenant.GetCurrentBusinessId();
        _db.Items.Add(NewItem);
        await _db.SaveChangesAsync();
        StatusMessage = $"Added '{NewItem.Name}' to catalog.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateItemAsync(int id, decimal salePrice, decimal stockQty, decimal taxRate, string? skuBarcode)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id && i.BusinessId == bizId);
        if (item != null)
        {
            item.SalePrice = salePrice;
            item.StockQty = stockQty;
            item.TaxRate = taxRate;
            item.SkuBarcode = string.IsNullOrWhiteSpace(skuBarcode) ? null : skuBarcode.Trim();
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated '{item.Name}'.";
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
            StatusMessage = $"Deleted '{item.Name}'.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddPartyAsync()
    {
        NewParty.BusinessId = _tenant.GetCurrentBusinessId();
        NewParty.GSTIN = string.IsNullOrWhiteSpace(NewParty.GSTIN) ? null : NewParty.GSTIN.Trim().ToUpperInvariant();
        _db.Parties.Add(NewParty);
        await _db.SaveChangesAsync();
        StatusMessage = $"Added '{NewParty.Name}'.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdatePartyAsync(int id, string name, string? phone, string? gstin, string stateCode, string partyType)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var party = await _db.Parties.FirstOrDefaultAsync(p => p.Id == id && p.BusinessId == bizId);
        if (party != null && !string.IsNullOrWhiteSpace(name))
        {
            party.Name = name.Trim();
            party.Phone = phone?.Trim() ?? string.Empty;
            party.GSTIN = string.IsNullOrWhiteSpace(gstin) ? null : gstin.Trim().ToUpperInvariant();
            party.StateCode = string.IsNullOrWhiteSpace(stateCode) ? "29" : stateCode.Trim();
            party.PartyType = partyType == "Supplier" ? "Supplier" : "Customer";
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated '{party.Name}'.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeletePartyAsync(int id)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var party = await _db.Parties.FirstOrDefaultAsync(p => p.Id == id && p.BusinessId == bizId);
        if (party != null)
        {
            bool hasBills = await _db.Invoices.AnyAsync(i => i.PartyId == id)
                         || await _db.PurchaseInvoices.AnyAsync(p => p.PartyId == id);
            if (hasBills)
            {
                StatusMessage = $"Cannot delete '{party.Name}' because invoices are linked to this party.";
                return RedirectToPage();
            }

            _db.Parties.Remove(party);
            await _db.SaveChangesAsync();
            StatusMessage = $"Deleted '{party.Name}'.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddStaffAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var email = StaffEmail.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(StaffName) || string.IsNullOrWhiteSpace(email) || StaffPassword.Length < 6)
        {
            StatusMessage = "Enter staff name, valid email, and a password of at least 6 characters.";
            return RedirectToPage();
        }

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email))
        {
            StatusMessage = "An account with this email already exists.";
            return RedirectToPage();
        }

        var hasher = new PasswordHasher<AppUser>();
        var staff = new AppUser
        {
            BusinessId = bizId,
            FullName = StaffName.Trim(),
            Email = email,
            Role = StaffRole == "Accountant" ? "Accountant" : "Cashier",
            IsActive = true
        };
        staff.PasswordHash = hasher.HashPassword(staff, StaffPassword);

        _db.Users.Add(staff);
        await _db.SaveChangesAsync();
        StatusMessage = $"Created {staff.Role} account for {staff.FullName} ({staff.Email}).";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleStaffAsync(int userId)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var staff = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.BusinessId == bizId && u.Role != "Owner");
        if (staff != null)
        {
            staff.IsActive = !staff.IsActive;
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated login status for {staff.FullName}.";
        }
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
