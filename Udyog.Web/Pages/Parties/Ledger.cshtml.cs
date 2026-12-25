using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages.Parties;

[Authorize]
public class LedgerModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly ITenantService _tenant;
    private readonly BillingService _billing;

    public LedgerModel(AppDbContext db, ITenantService tenant, BillingService billing)
    {
        _db = db;
        _tenant = tenant;
        _billing = billing;
    }

    public Models.Business CurrentBusiness { get; set; } = new();
    public List<Party> Customers { get; set; } = new();
    public List<KhataPayment> RecentPayments { get; set; } = new();
    public Dictionary<int, string> WhatsAppLinks { get; set; } = new();

    [BindProperty] public int SelectedPartyId { get; set; }
    [BindProperty] public decimal PaymentAmount { get; set; }
    [BindProperty] public string PaymentMode { get; set; } = "UPI";
    [BindProperty] public string? ReferenceNote { get; set; }

    // Edit Party Inputs (Core + Optional Rich Details)
    [BindProperty] public int EditPartyId { get; set; }
    [BindProperty] public string EditPartyName { get; set; } = string.Empty;
    [BindProperty] public string? EditPartyPhone { get; set; }
    [BindProperty] public string? EditPartyEmail { get; set; }
    [BindProperty] public string? EditPartyGstin { get; set; }
    [BindProperty] public string EditPartyState { get; set; } = "29";
    [BindProperty] public string? EditPartyCity { get; set; }
    [BindProperty] public string? EditPartyAddress { get; set; }
    [BindProperty] public string? EditPartyBankOrUpi { get; set; }
    [BindProperty] public decimal EditPartyCreditLimit { get; set; }

    [TempData] public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        CurrentBusiness = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == bizId);

        Customers = (await _db.Parties
            .Where(p => p.BusinessId == bizId && p.PartyType == "Customer")
            .ToListAsync())
            .OrderByDescending(p => p.CurrentBalance)
            .ThenBy(p => p.Name)
            .ToList();

        foreach (var c in Customers.Where(x => x.CurrentBalance > 0))
        {
            WhatsAppLinks[c.Id] = _billing.BuildWhatsAppReminderUrl(CurrentBusiness, c, c.CurrentBalance);
        }

        RecentPayments = await _db.KhataPayments
            .Include(k => k.Party)
            .Where(k => k.BusinessId == bizId)
            .OrderByDescending(k => k.PaidAt)
            .Take(15)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostRecordPaymentAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        if (SelectedPartyId <= 0 || PaymentAmount <= 0)
        {
            StatusMessage = "Please select a valid customer and enter an amount greater than ₹0.";
            return RedirectToPage();
        }

        await _billing.RecordKhataPaymentAsync(bizId, SelectedPartyId, PaymentAmount, PaymentMode, ReferenceNote);
        StatusMessage = $"Recorded payment of ₹{PaymentAmount:N2} via {PaymentMode} and updated Khata balance!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditPartyAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var party = await _db.Parties.FirstOrDefaultAsync(p => p.Id == EditPartyId && p.BusinessId == bizId);
        if (party != null && !string.IsNullOrWhiteSpace(EditPartyName))
        {
            party.Name = EditPartyName.Trim();
            party.Phone = EditPartyPhone?.Trim() ?? string.Empty;
            party.Email = string.IsNullOrWhiteSpace(EditPartyEmail) ? null : EditPartyEmail.Trim();
            party.GSTIN = string.IsNullOrWhiteSpace(EditPartyGstin) ? null : EditPartyGstin.Trim().ToUpperInvariant();
            party.StateCode = string.IsNullOrWhiteSpace(EditPartyState) ? "29" : EditPartyState.Trim();
            party.CityTownVillage = string.IsNullOrWhiteSpace(EditPartyCity) ? null : EditPartyCity.Trim();
            party.Address = string.IsNullOrWhiteSpace(EditPartyAddress) ? null : EditPartyAddress.Trim();
            party.BankDetailsOrUpi = string.IsNullOrWhiteSpace(EditPartyBankOrUpi) ? null : EditPartyBankOrUpi.Trim();
            party.CreditLimit = EditPartyCreditLimit;
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated details for '{party.Name}'.";
        }
        return RedirectToPage();
    }
}
