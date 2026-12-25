using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages.Purchases;

[Authorize(Roles = "Owner,SuperAdmin")]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly ITenantService _tenant;
    private readonly BillingService _billing;

    public CreateModel(AppDbContext db, ITenantService tenant, BillingService billing)
    {
        _db = db;
        _tenant = tenant;
        _billing = billing;
    }

    public List<Party> Suppliers { get; set; } = new();
    public List<Item> Items { get; set; } = new();
    public List<PurchaseInvoice> RecentPurchases { get; set; } = new();

    // Purchase Bill Form
    [BindProperty] public int SupplierId { get; set; }
    [BindProperty] public string SupplierBillNumber { get; set; } = string.Empty;
    [BindProperty] public decimal AmountPaid { get; set; }
    [BindProperty] public string ItemsJson { get; set; } = "[]";

    // Quick-Add Supplier Form (Core + Optional Rich B2B Details)
    [BindProperty] public string NewSupplierName { get; set; } = string.Empty;
    [BindProperty] public string? NewSupplierPhone { get; set; }
    [BindProperty] public string? NewSupplierEmail { get; set; }
    [BindProperty] public string? NewSupplierGstin { get; set; }
    [BindProperty] public string NewSupplierState { get; set; } = "29";
    [BindProperty] public string? NewSupplierCity { get; set; }
    [BindProperty] public string? NewSupplierAddress { get; set; }
    [BindProperty] public string? NewSupplierBankOrUpi { get; set; }
    [BindProperty] public decimal NewSupplierOpeningBalance { get; set; }
    [BindProperty] public decimal NewSupplierCreditLimit { get; set; }

    [TempData] public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        Suppliers = await _db.Parties
            .Where(p => p.BusinessId == bizId && p.PartyType == "Supplier")
            .OrderBy(p => p.Name)
            .ToListAsync();

        Items = await _db.Items
            .Where(i => i.BusinessId == bizId)
            .OrderBy(i => i.Name)
            .ToListAsync();

        RecentPurchases = await _db.PurchaseInvoices
            .Include(p => p.Party)
            .Where(p => p.BusinessId == bizId)
            .OrderByDescending(p => p.PurchaseDate)
            .Take(10)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostAddSupplierAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        if (string.IsNullOrWhiteSpace(NewSupplierName))
        {
            StatusMessage = "Supplier name is required.";
            return RedirectToPage();
        }

        _db.Parties.Add(new Party
        {
            BusinessId = bizId,
            Name = NewSupplierName.Trim(),
            Phone = NewSupplierPhone?.Trim() ?? string.Empty,
            Email = string.IsNullOrWhiteSpace(NewSupplierEmail) ? null : NewSupplierEmail.Trim(),
            GSTIN = string.IsNullOrWhiteSpace(NewSupplierGstin) ? null : NewSupplierGstin.Trim().ToUpperInvariant(),
            StateCode = string.IsNullOrWhiteSpace(NewSupplierState) ? "29" : NewSupplierState.Trim(),
            CityTownVillage = string.IsNullOrWhiteSpace(NewSupplierCity) ? null : NewSupplierCity.Trim(),
            Address = string.IsNullOrWhiteSpace(NewSupplierAddress) ? null : NewSupplierAddress.Trim(),
            BankDetailsOrUpi = string.IsNullOrWhiteSpace(NewSupplierBankOrUpi) ? null : NewSupplierBankOrUpi.Trim(),
            OpeningBalance = NewSupplierOpeningBalance,
            CurrentBalance = NewSupplierOpeningBalance,
            CreditLimit = NewSupplierCreditLimit,
            PartyType = "Supplier"
        });
        await _db.SaveChangesAsync();

        StatusMessage = $"Added supplier '{NewSupplierName.Trim()}'.";
        return RedirectToPage();
    }

    public class PurchaseCartLine
    {
        public int ItemId { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal TaxRate { get; set; }
    }

    public async Task<IActionResult> OnPostSavePurchaseAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var lines = JsonSerializer.Deserialize<List<PurchaseCartLine>>(ItemsJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new();

        if (SupplierId <= 0 || !lines.Any())
        {
            StatusMessage = "Please select a supplier and add at least one item to stock in.";
            return RedirectToPage();
        }

        var draft = new PurchaseInvoice
        {
            BusinessId = bizId,
            PartyId = SupplierId,
            SupplierBillNumber = string.IsNullOrWhiteSpace(SupplierBillNumber)
                ? $"PUR-{DateTime.UtcNow:yyyyMMddHHmm}"
                : SupplierBillNumber.Trim(),
            AmountPaid = AmountPaid,
            Items = lines.Select(l => new PurchaseItem
            {
                ItemId = l.ItemId,
                Qty = l.Qty,
                PurchaseRate = l.PurchaseRate,
                TaxRate = l.TaxRate
            }).ToList()
        };

        var saved = await _billing.CreatePurchaseInvoiceAsync(draft);
        StatusMessage = $"Purchase Bill '{saved.SupplierBillNumber}' saved! Stock replenished (+{lines.Sum(x => x.Qty)} units) & Input GST ₹{(saved.TotalCGST + saved.TotalSGST + saved.TotalIGST):N2} logged.";
        return RedirectToPage();
    }
}
