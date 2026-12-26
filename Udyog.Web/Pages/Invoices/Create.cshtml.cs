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
    public List<Invoice> OpenEstimates { get; set; } = new();

    [BindProperty] public int SelectedPartyId { get; set; }
    [BindProperty] public string DocumentType { get; set; } = "TaxInvoice"; // TaxInvoice | Estimate | CreditNote
    [BindProperty] public decimal AmountPaid { get; set; }
    [BindProperty] public decimal ShippingCharges { get; set; }
    [BindProperty] public string? VehicleNumber { get; set; }
    [BindProperty] public string? TransporterName { get; set; }
    [BindProperty] public string? EWayBillNumber { get; set; }
    [BindProperty] public List<LineInput> Lines { get; set; } = new();

    public Invoice? SavedInvoice { get; set; }
    public string? UpiQrBase64 { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public class LineInput
    {
        public int ItemId { get; set; }
        public decimal Qty { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxRate { get; set; }
    }

    public async Task OnGetAsync(int? id = null)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        CurrentBusiness = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        Parties = await _db.Parties.Where(p => p.BusinessId == bizId).OrderBy(p => p.Name).ToListAsync();
        Items = await _db.Items.Where(i => i.BusinessId == bizId).OrderBy(i => i.Name).ToListAsync();
        OpenEstimates = await _db.Invoices
            .Include(i => i.Party)
            .Where(i => i.BusinessId == bizId && i.DocumentType == "Estimate")
            .OrderByDescending(i => i.Id)
            .Take(10)
            .ToListAsync();

        if (id.HasValue && id.Value > 0)
        {
            SavedInvoice = await _db.Invoices
                .Include(i => i.Party)
                .Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.Id == id.Value && i.BusinessId == bizId);

            if (SavedInvoice != null)
            {
                UpiQrBase64 = _billing.GenerateUpiQrBase64(CurrentBusiness, SavedInvoice);
            }
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await OnGetAsync();
        var validLines = Lines.Where(l => l.ItemId > 0 && l.Qty > 0).ToList();
        if (!validLines.Any())
        {
            StatusMessage = "Please add at least one item with a valid quantity.";
            return Page();
        }

        var draft = new Invoice
        {
            BusinessId = CurrentBusiness.Id,
            PartyId = SelectedPartyId,
            DocumentType = string.IsNullOrWhiteSpace(DocumentType) ? "TaxInvoice" : DocumentType,
            AmountPaid = AmountPaid,
            ShippingCharges = ShippingCharges,
            VehicleNumber = string.IsNullOrWhiteSpace(VehicleNumber) ? null : VehicleNumber.Trim().ToUpperInvariant(),
            TransporterName = string.IsNullOrWhiteSpace(TransporterName) ? null : TransporterName.Trim(),
            EWayBillNumber = string.IsNullOrWhiteSpace(EWayBillNumber) ? null : EWayBillNumber.Trim(),
            Items = validLines.Select(l => new InvoiceItem
            {
                ItemId = l.ItemId,
                Qty = l.Qty,
                Rate = l.Rate,
                DiscountPercent = l.DiscountPercent,
                TaxRate = l.TaxRate
            }).ToList()
        };

        try
        {
            SavedInvoice = await _billing.CreateSaleInvoiceAsync(draft);
            SavedInvoice.Party = Parties.FirstOrDefault(p => p.Id == SavedInvoice.PartyId);
            UpiQrBase64 = _billing.GenerateUpiQrBase64(CurrentBusiness, SavedInvoice);
            StatusMessage = null;
        }
        catch (InvalidOperationException ex)
        {
            SavedInvoice = null;
            StatusMessage = ex.Message;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostConvertEstimateAsync(int estimateId)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        try
        {
            var converted = await _billing.ConvertEstimateToInvoiceAsync(estimateId, bizId);
            if (converted != null)
            {
                StatusMessage = $"Converted Quotation into Tax Invoice {converted.InvoiceNumber}.";
                return RedirectToPage(new { id = converted.Id });
            }
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
        return RedirectToPage();
    }
}
