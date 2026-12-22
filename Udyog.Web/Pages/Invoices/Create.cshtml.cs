using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;
using Udyog.Services;

namespace Udyog.Pages.Invoices;

[Authorize]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly BillingService _billing;
    private readonly ITenantService _tenant;

    public CreateModel(AppDbContext db, BillingService billing, ITenantService tenant)
    {
        _db = db;
        _billing = billing;
        _tenant = tenant;
    }

    public Models.Business CurrentBusiness { get; set; } = new();
    public List<Party> Parties { get; set; } = new();
    public List<Item> Items { get; set; } = new();

    [BindProperty] public int SelectedPartyId { get; set; }
    [BindProperty] public decimal AmountPaid { get; set; }
    [BindProperty] public List<LineInput> Lines { get; set; } = new();

    public Invoice? SavedInvoice { get; set; }
    public string? UpiQrBase64 { get; set; }

    public class LineInput
    {
        public int ItemId { get; set; }
        public decimal Qty { get; set; }
        public decimal Rate { get; set; }
        public decimal TaxRate { get; set; }
    }

    public async Task OnGetAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        CurrentBusiness = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        Parties = await _db.Parties.Where(p => p.BusinessId == bizId).ToListAsync();
        Items = await _db.Items.Where(i => i.BusinessId == bizId).ToListAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await OnGetAsync();
        var validLines = Lines.Where(l => l.ItemId > 0 && l.Qty > 0).ToList();
        if (!validLines.Any()) return Page();

        var draft = new Invoice
        {
            BusinessId = CurrentBusiness.Id,
            PartyId = SelectedPartyId,
            AmountPaid = AmountPaid,
            Items = validLines.Select(l => new InvoiceItem
            {
                ItemId = l.ItemId,
                Qty = l.Qty,
                Rate = l.Rate,
                TaxRate = l.TaxRate
            }).ToList()
        };

        SavedInvoice = await _billing.CreateSaleInvoiceAsync(draft);
        SavedInvoice.Party = Parties.First(p => p.Id == SelectedPartyId);
        UpiQrBase64 = _billing.GenerateUpiQrBase64(CurrentBusiness, SavedInvoice);
        return Page();
    }
}
