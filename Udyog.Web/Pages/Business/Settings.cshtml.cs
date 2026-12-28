using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QRCoder;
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

    public static readonly List<(string Code, string Label)> UnitOptions = new()
    {
        ("PCS", "PCS (Pieces)"),
        ("KG",  "KG (Kilogram)"),
        ("GM",  "GM (Gram)"),
        ("LTR", "LTR (Litre)"),
        ("ML",  "ML (Millilitre)"),
        ("BAG", "BAG (Bag / Sack)"),
        ("BOX", "BOX (Box / Case)"),
        ("QTL", "QTL (Quintal)"),
        ("TON", "TON (Metric Ton)"),
        ("DOZ", "DOZ (Dozen)"),
        ("MTR", "MTR (Meter)")
    };

    [BindProperty] public Models.Business Biz { get; set; } = new();
    [BindProperty] public Item NewItem { get; set; } = new();
    [BindProperty] public Party NewParty { get; set; } = new();
    public List<Item> Items { get; set; } = new();
    public List<Party> Parties { get; set; } = new();
    public List<AppUser> StaffMembers { get; set; } = new();
    public List<PlanUpgradeRequest> UpgradeHistory { get; set; } = new();
    public List<PaymentMethodOption> ActivePaymentOptions { get; set; } = new();

    public string PlatformUpiId { get; set; } = "udyog-saas@upi";
    public string PayeeBusinessName { get; set; } = "Udyog Business Suite";
    public decimal ProPrice { get; set; } = 499m;
    public decimal EnterprisePrice { get; set; } = 1499m;
    public string ProQrBase64 { get; set; } = string.Empty;
    public string EnterpriseQrBase64 { get; set; } = string.Empty;
    public string? BankAccountDetails { get; set; }
    public string? CustomQrBase64 { get; set; }
    public bool EnableUpiQr { get; set; } = true;
    public bool EnableBankTransfer { get; set; } = true;
    public bool EnableRazorpay { get; set; } = false;
    public string? RazorpayKeyId { get; set; }
    public string CheckoutInstructions { get; set; } = "Scan the UPI QR code using GPay, PhonePe, Paytm, or BHIM and enter your 12-digit UTR number.";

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
        UpgradeHistory = await _db.PlanUpgradeRequests
            .Where(r => r.BusinessId == bizId)
            .OrderByDescending(r => r.Id)
            .Take(5)
            .ToListAsync();

        var cfg = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync() ?? new PlatformSetting();
        PlatformUpiId = string.IsNullOrWhiteSpace(cfg.PlatformUpiId) ? "udyog-saas@upi" : cfg.PlatformUpiId;
        PayeeBusinessName = string.IsNullOrWhiteSpace(cfg.PayeeBusinessName) ? "Udyog Business Suite" : cfg.PayeeBusinessName;
        ProPrice = cfg.ProMonthlyPrice > 0 ? cfg.ProMonthlyPrice : 499m;
        EnterprisePrice = cfg.EnterpriseMonthlyPrice > 0 ? cfg.EnterpriseMonthlyPrice : 1499m;
        BankAccountDetails = cfg.BankAccountDetails;
        CustomQrBase64 = cfg.CustomQrBase64;
        EnableUpiQr = cfg.EnableUpiQr;
        EnableBankTransfer = cfg.EnableBankTransfer;
        EnableRazorpay = cfg.EnableRazorpay;
        RazorpayKeyId = cfg.RazorpayKeyId;
        CheckoutInstructions = string.IsNullOrWhiteSpace(cfg.CheckoutInstructions)
            ? "Scan the UPI QR code using GPay, PhonePe, Paytm, or BHIM and enter your 12-digit UTR number."
            : cfg.CheckoutInstructions;

        ActivePaymentOptions = await _db.PaymentMethodOptions
            .AsNoTracking()
            .Where(p => p.IsEnabled && (p.Scope == "All" || p.Scope == "Upgrades"))
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.Id)
            .ToListAsync();

        ProQrBase64 = BuildSaasUpiQr(PlatformUpiId, PayeeBusinessName, ProPrice, "Pro");
        EnterpriseQrBase64 = BuildSaasUpiQr(PlatformUpiId, PayeeBusinessName, EnterprisePrice, "Enterprise");
    }

    private static string BuildSaasUpiQr(string upiId, string payeeName, decimal amount, string plan)
    {
        string payload = $"upi://pay?pa={Uri.EscapeDataString(upiId)}&pn={Uri.EscapeDataString(payeeName)}&am={amount:F2}&cu=INR&tn={Uri.EscapeDataString($"Udyog {plan} Plan")}";
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        using var qr = new PngByteQRCode(data);
        return Convert.ToBase64String(qr.GetGraphic(6));
    }

    public async Task<IActionResult> OnPostRequestUpgradeAsync(string requestedPlan, string paymentMethodUsed, string utrReference)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        if (string.IsNullOrWhiteSpace(utrReference) || utrReference.Trim().Length < 6)
        {
            StatusMessage = "Please enter your valid UPI / Bank / Payment Reference number (min 6 characters).";
            return RedirectToPage();
        }

        var cfg = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync() ?? new PlatformSetting();
        string plan = requestedPlan == "Enterprise" ? "Enterprise" : "Pro";
        decimal amt = plan == "Enterprise" ? cfg.EnterpriseMonthlyPrice : cfg.ProMonthlyPrice;
        string methodTag = string.IsNullOrWhiteSpace(paymentMethodUsed) ? "" : $"[{paymentMethodUsed.Trim()}] ";

        _db.PlanUpgradeRequests.Add(new PlanUpgradeRequest
        {
            BusinessId = bizId,
            RequestedPlan = plan,
            AmountPaid = amt,
            UtrReference = $"{methodTag}{utrReference.Trim().ToUpperInvariant()}",
            Status = "Pending"
        });
        await _db.SaveChangesAsync();
        StatusMessage = $"Upgrade request to {plan} (Ref: {utrReference.Trim().ToUpperInvariant()}) submitted! Super Admin will verify and activate your workspace shortly.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSaveAppearanceAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var dbBiz = await _db.Businesses.FirstAsync(b => b.Id == bizId);
        dbBiz.IndustryPreset = Biz.IndustryPreset;
        dbBiz.CustomIndustryName = Biz.IndustryPreset == "Custom" ? (Biz.CustomIndustryName?.Trim() ?? string.Empty) : string.Empty;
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
        dbBiz.Name = Biz.Name.Trim();
        dbBiz.GSTIN = string.IsNullOrWhiteSpace(Biz.GSTIN) ? "URP" : Biz.GSTIN.Trim().ToUpperInvariant();
        dbBiz.StateCode = Biz.StateCode.Trim();
        dbBiz.Phone = Biz.Phone?.Trim() ?? string.Empty;
        dbBiz.Country = string.IsNullOrWhiteSpace(Biz.Country) ? "India" : Biz.Country.Trim();
        dbBiz.CityTownVillage = Biz.CityTownVillage?.Trim() ?? string.Empty;
        dbBiz.Address = Biz.Address?.Trim() ?? string.Empty;
        dbBiz.CoOwners = Biz.CoOwners?.Trim() ?? string.Empty;
        dbBiz.UpiId = Biz.UpiId.Trim();
        dbBiz.InvoicePrefix = Biz.InvoicePrefix.Trim();

        dbBiz.ShowGstinOnBill = Biz.ShowGstinOnBill;
        dbBiz.ShowPhoneOnBill = Biz.ShowPhoneOnBill;
        dbBiz.ShowAddressOnBill = Biz.ShowAddressOnBill;
        dbBiz.ShowOwnersOnBill = Biz.ShowOwnersOnBill;
        dbBiz.ShowUpiQrOnBill = Biz.ShowUpiQrOnBill;
        dbBiz.ThermalWidthMm = Biz.ThermalWidthMm == 58 ? 58 : 80;
        dbBiz.InvoiceFooterNote = Biz.InvoiceFooterNote?.Trim() ?? string.Empty;

        await _db.SaveChangesAsync();
        StatusMessage = "Company profile, thermal paper width, and invoice display settings saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddItemAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var biz = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == bizId);
        if (string.Equals(biz.PlanName, "Free", StringComparison.OrdinalIgnoreCase)
            && await _db.Items.CountAsync(i => i.BusinessId == bizId) >= 50)
        {
            StatusMessage = "Free plan allows up to 50 catalog items. Upgrade to Pro above for unlimited items.";
            return RedirectToPage();
        }

        NewItem.BusinessId = bizId;
        NewItem.Name = NewItem.Name.Trim();
        NewItem.Unit = string.IsNullOrWhiteSpace(NewItem.Unit) ? "PCS" : NewItem.Unit.Trim().ToUpperInvariant();
        NewItem.SkuBarcode = string.IsNullOrWhiteSpace(NewItem.SkuBarcode) ? null : NewItem.SkuBarcode.Trim();
        NewItem.BatchNumber = string.IsNullOrWhiteSpace(NewItem.BatchNumber) ? null : NewItem.BatchNumber.Trim();
        if (string.IsNullOrWhiteSpace(NewItem.HsnSac)) NewItem.HsnSac = "8471";
        _db.Items.Add(NewItem);
        await _db.SaveChangesAsync();
        StatusMessage = $"Added '{NewItem.Name}' ({NewItem.StockQty} {NewItem.Unit}) to catalog.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateItemAsync(int id, decimal salePrice, decimal stockQty, decimal taxRate, string? unit, string? skuBarcode, string? batchNumber, DateTime? expiryDate)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id && i.BusinessId == bizId);
        if (item != null)
        {
            item.SalePrice = salePrice;
            item.StockQty = stockQty;
            item.TaxRate = taxRate;
            if (!string.IsNullOrWhiteSpace(unit)) item.Unit = unit.Trim().ToUpperInvariant();
            item.SkuBarcode = string.IsNullOrWhiteSpace(skuBarcode) ? null : skuBarcode.Trim();
            item.BatchNumber = string.IsNullOrWhiteSpace(batchNumber) ? null : batchNumber.Trim();
            item.ExpiryDate = expiryDate;
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated '{item.Name}' ({item.StockQty} {item.Unit}).";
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
        if (string.IsNullOrWhiteSpace(NewParty.Name))
        {
            StatusMessage = "Party name is required.";
            return RedirectToPage();
        }

        NewParty.BusinessId = _tenant.GetCurrentBusinessId();
        NewParty.Name = NewParty.Name.Trim();
        NewParty.Phone = NewParty.Phone?.Trim() ?? string.Empty;
        NewParty.GSTIN = string.IsNullOrWhiteSpace(NewParty.GSTIN) ? null : NewParty.GSTIN.Trim().ToUpperInvariant();
        NewParty.Email = string.IsNullOrWhiteSpace(NewParty.Email) ? null : NewParty.Email.Trim();
        NewParty.CityTownVillage = string.IsNullOrWhiteSpace(NewParty.CityTownVillage) ? null : NewParty.CityTownVillage.Trim();
        NewParty.Address = string.IsNullOrWhiteSpace(NewParty.Address) ? null : NewParty.Address.Trim();
        NewParty.BankDetailsOrUpi = string.IsNullOrWhiteSpace(NewParty.BankDetailsOrUpi) ? null : NewParty.BankDetailsOrUpi.Trim();
        if (string.IsNullOrWhiteSpace(NewParty.StateCode)) NewParty.StateCode = "29";
        NewParty.CurrentBalance = NewParty.OpeningBalance;

        _db.Parties.Add(NewParty);
        await _db.SaveChangesAsync();
        StatusMessage = $"Added '{NewParty.Name}'.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdatePartyAsync(int id, string name, string? phone, string? email, string? gstin, string stateCode, string? cityTownVillage, string? bankDetailsOrUpi, string partyType)
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var party = await _db.Parties.FirstOrDefaultAsync(p => p.Id == id && p.BusinessId == bizId);
        if (party != null && !string.IsNullOrWhiteSpace(name))
        {
            party.Name = name.Trim();
            party.Phone = phone?.Trim() ?? string.Empty;
            party.Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
            party.GSTIN = string.IsNullOrWhiteSpace(gstin) ? null : gstin.Trim().ToUpperInvariant();
            party.StateCode = string.IsNullOrWhiteSpace(stateCode) ? "29" : stateCode.Trim();
            party.CityTownVillage = string.IsNullOrWhiteSpace(cityTownVillage) ? null : cityTownVillage.Trim();
            party.BankDetailsOrUpi = string.IsNullOrWhiteSpace(bankDetailsOrUpi) ? null : bankDetailsOrUpi.Trim();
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
        var biz = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == bizId);
        int currentStaff = await _db.Users.CountAsync(u => u.BusinessId == bizId && u.Role != "Owner");

        if (string.Equals(biz.PlanName, "Free", StringComparison.OrdinalIgnoreCase))
        {
            StatusMessage = "Staff & Cashier logins require Pro or Enterprise plan. Upgrade your plan above to unlock multi-user counters.";
            return RedirectToPage();
        }
        if (string.Equals(biz.PlanName, "Pro", StringComparison.OrdinalIgnoreCase) && currentStaff >= 3)
        {
            StatusMessage = "Pro plan supports up to 3 staff accounts. Upgrade to Enterprise for unlimited staff.";
            return RedirectToPage();
        }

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
            .Where(i => i.BusinessId == bizId && i.DocumentType == "TaxInvoice" && i.InvoiceDate.Month == DateTime.UtcNow.Month && i.InvoiceDate.Year == DateTime.UtcNow.Year)
            .ToListAsync();

        var bytes = _exporter.ExportGstr1Excel(invoices);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Udyog_GSTR1_{DateTime.UtcNow:yyyy_MM}.xlsx");
    }
}
