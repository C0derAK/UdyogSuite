using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Udyog.Data;
using Udyog.Models;

namespace Udyog.Pages.Admin;

[Authorize(Roles = "SuperAdmin")]
public class DashboardModel : PageModel
{
    private readonly AppDbContext _db;
    public DashboardModel(AppDbContext db) => _db = db;

    public int TotalBusinesses { get; set; }
    public int TotalUsers { get; set; }
    public int TotalInvoices { get; set; }
    public decimal PlatformGmv { get; set; }
    public double ModelsStorageMb { get; set; }
    public int CurrentUserId { get; set; }

    public List<BusinessRow> Businesses { get; set; } = new();
    public List<ModelRow> AllModels { get; set; } = new();
    public List<PasswordResetRequest> PendingResets { get; set; } = new();
    public List<PlanUpgradeRequest> PendingUpgrades { get; set; } = new();
    public List<AppUser> SuperAdmins { get; set; } = new();

    [BindProperty] public PlatformSetting GreetingSettings { get; set; } = new();
    [BindProperty] public IFormFile? CustomQrFile { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public class BusinessRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string IndustryPreset { get; set; } = "Retail";
        public string GSTIN { get; set; } = string.Empty;
        public string OwnerEmail { get; set; } = string.Empty;
        public string PlanName { get; set; } = "Free";
        public bool IsSuspended { get; set; }
        public string? SuspensionReason { get; set; }
        public bool HasSuperAdmin { get; set; }
        public bool AllowPosBilling { get; set; }
        public bool AllowAiForecast { get; set; }
        public bool AllowKhata { get; set; }
        public bool AllowPurchases { get; set; }
        public int InvoiceCount { get; set; }
        public int ItemCount { get; set; }
        public int StaffCount { get; set; }
        public int AiModelCount { get; set; }
        public decimal TotalSales { get; set; }
    }

    public class ModelRow
    {
        public int Id { get; set; }
        public int BusinessId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string EngineType { get; set; } = string.Empty;
        public string SourceType { get; set; } = string.Empty;
        public double SizeKb { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public async Task OnGetAsync()
    {
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid);
        CurrentUserId = uid;

        TotalBusinesses = await _db.Businesses.CountAsync();
        TotalUsers = await _db.Users.CountAsync();
        TotalInvoices = await _db.Invoices.CountAsync();

        var allGrandTotals = await _db.Invoices.Select(i => i.GrandTotal).ToListAsync();
        PlatformGmv = allGrandTotals.Sum();

        long totalBytes = await _db.AiModels.SumAsync(m => (long?)m.ModelBytes.Length) ?? 0L;
        ModelsStorageMb = Math.Round(totalBytes / (1024.0 * 1024.0), 2);

        GreetingSettings = await _db.PlatformSettings.FirstOrDefaultAsync() ?? new PlatformSetting();

        var bizList = await _db.Businesses.OrderByDescending(x => x.Id).ToListAsync();
        var usersList = await _db.Users.ToListAsync();
        var itemsList = await _db.Items.Select(i => new { i.BusinessId }).ToListAsync();
        var invoicesList = await _db.Invoices.Select(i => new { i.BusinessId, i.GrandTotal }).ToListAsync();

        SuperAdmins = usersList
            .Where(u => u.Role == "SuperAdmin")
            .OrderBy(u => u.Id)
            .ToList();

        AllModels = await _db.AiModels
            .Select(m => new ModelRow
            {
                Id = m.Id,
                BusinessId = m.BusinessId,
                DisplayName = m.DisplayName,
                FileName = m.FileName,
                EngineType = m.EngineType,
                SourceType = m.SourceType,
                SizeKb = Math.Round(m.ModelBytes.Length / 1024.0, 1),
                IsActive = m.IsActive,
                CreatedAt = m.CreatedAt
            })
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();

        Businesses = bizList.Select(b =>
        {
            var bizInvoices = invoicesList.Where(i => i.BusinessId == b.Id).ToList();
            return new BusinessRow
            {
                Id = b.Id,
                Name = b.Name,
                IndustryPreset = b.IndustryPreset == "Custom" && !string.IsNullOrWhiteSpace(b.CustomIndustryName)
                    ? b.CustomIndustryName
                    : b.IndustryPreset,
                GSTIN = b.GSTIN,
                PlanName = b.PlanName,
                IsSuspended = b.IsSuspended,
                SuspensionReason = b.SuspensionReason,
                HasSuperAdmin = usersList.Any(u => u.BusinessId == b.Id && u.Role == "SuperAdmin"),
                AllowPosBilling = b.AllowPosBilling,
                AllowAiForecast = b.AllowAiForecast,
                AllowKhata = b.AllowKhata,
                AllowPurchases = b.AllowPurchases,
                OwnerEmail = usersList.FirstOrDefault(u => u.BusinessId == b.Id && u.Role == "Owner")?.Email
                             ?? usersList.FirstOrDefault(u => u.BusinessId == b.Id)?.Email ?? "-",
                InvoiceCount = bizInvoices.Count,
                ItemCount = itemsList.Count(x => x.BusinessId == b.Id),
                StaffCount = usersList.Count(u => u.BusinessId == b.Id),
                AiModelCount = AllModels.Count(m => m.BusinessId == b.Id),
                TotalSales = bizInvoices.Sum(x => x.GrandTotal)
            };
        }).ToList();

        PendingResets = await _db.PasswordResetRequests
            .Where(r => r.Status == "Pending")
            .OrderByDescending(r => r.RequestedAt)
            .ToListAsync();

        PendingUpgrades = await _db.PlanUpgradeRequests
            .Include(r => r.Business)
            .Where(r => r.Status == "Pending")
            .OrderByDescending(r => r.RequestedAt)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCreateSuperAdminAsync(string fullName, string email, string password)
    {
        var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(normalized) || string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            StatusMessage = "Enter full name, valid email, and a password of at least 6 characters.";
            return RedirectToPage();
        }

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalized))
        {
            StatusMessage = "An account with this email already exists.";
            return RedirectToPage();
        }

        int defaultBizId = await _db.Businesses.Select(b => b.Id).FirstAsync();
        var hasher = new PasswordHasher<AppUser>();
        var admin = new AppUser
        {
            BusinessId = defaultBizId,
            FullName = fullName.Trim(),
            Email = normalized,
            Role = "SuperAdmin",
            IsActive = true
        };
        admin.PasswordHash = hasher.HashPassword(admin, password);

        _db.Users.Add(admin);
        await _db.SaveChangesAsync();
        StatusMessage = $"Created new Super Admin account for {admin.FullName} ({admin.Email}).";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleSuperAdminAsync(int adminId)
    {
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int currentUid);
        if (adminId == currentUid)
        {
            StatusMessage = "You cannot disable your own currently logged-in Super Admin account.";
            return RedirectToPage();
        }

        var admin = await _db.Users.FirstOrDefaultAsync(u => u.Id == adminId && u.Role == "SuperAdmin");
        if (admin != null)
        {
            admin.IsActive = !admin.IsActive;
            await _db.SaveChangesAsync();
            StatusMessage = $"Super Admin '{admin.FullName}' is now {(admin.IsActive ? "Active" : "Disabled")}.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSaveGreetingAsync(bool clearCustomQr = false)
    {
        var existing = await _db.PlatformSettings.FirstOrDefaultAsync();
        bool isNew = existing == null;
        if (isNew)
        {
            existing = new PlatformSetting();
            _db.PlatformSettings.Add(existing);
        }

        existing!.WelcomeTitle = GreetingSettings.WelcomeTitle;
        existing.WelcomeSubtitle = GreetingSettings.WelcomeSubtitle;
        existing.LogoutMessage = GreetingSettings.LogoutMessage;
        existing.PlatformUpiId = string.IsNullOrWhiteSpace(GreetingSettings.PlatformUpiId) ? "udyog-saas@upi" : GreetingSettings.PlatformUpiId.Trim();
        existing.ProMonthlyPrice = GreetingSettings.ProMonthlyPrice > 0 ? GreetingSettings.ProMonthlyPrice : 499m;
        existing.EnterpriseMonthlyPrice = GreetingSettings.EnterpriseMonthlyPrice > 0 ? GreetingSettings.EnterpriseMonthlyPrice : 1499m;
        existing.BankAccountDetails = string.IsNullOrWhiteSpace(GreetingSettings.BankAccountDetails) ? null : GreetingSettings.BankAccountDetails.Trim();

        if (clearCustomQr)
        {
            existing.CustomQrBase64 = null;
        }
        else if (CustomQrFile != null && CustomQrFile.Length > 0 && CustomQrFile.Length <= 2 * 1024 * 1024)
        {
            using var ms = new MemoryStream();
            await CustomQrFile.CopyToAsync(ms);
            string mime = string.IsNullOrWhiteSpace(CustomQrFile.ContentType) ? "image/png" : CustomQrFile.ContentType;
            existing.CustomQrBase64 = $"data:{mime};base64,{Convert.ToBase64String(ms.ToArray())}";
        }

        await _db.SaveChangesAsync();
        StatusMessage = "Updated platform branding, payment QR, bank details, and subscription pricing!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleFeatureAsync(int businessId, string feature)
    {
        var biz = await _db.Businesses.FindAsync(businessId);
        if (biz != null)
        {
            switch (feature)
            {
                case "POS": biz.AllowPosBilling = !biz.AllowPosBilling; break;
                case "AI": biz.AllowAiForecast = !biz.AllowAiForecast; break;
                case "KHATA": biz.AllowKhata = !biz.AllowKhata; break;
                case "PURCHASE": biz.AllowPurchases = !biz.AllowPurchases; break;
            }
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated '{feature}' module access for {biz.Name}.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostApproveUpgradeAsync(int requestId)
    {
        var req = await _db.PlanUpgradeRequests
            .Include(r => r.Business)
            .FirstOrDefaultAsync(r => r.Id == requestId);

        if (req != null && req.Business != null)
        {
            req.Status = "Approved";
            req.Business.PlanName = req.RequestedPlan;
            await _db.SaveChangesAsync();
            StatusMessage = $"Approved {req.RequestedPlan} plan for '{req.Business.Name}' (UTR: {req.UtrReference}).";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRejectUpgradeAsync(int requestId)
    {
        var req = await _db.PlanUpgradeRequests.FindAsync(requestId);
        if (req != null)
        {
            req.Status = "Rejected";
            await _db.SaveChangesAsync();
            StatusMessage = $"Rejected upgrade request (UTR: {req.UtrReference}).";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdatePlanAsync(int businessId, string planName)
    {
        var biz = await _db.Businesses.FindAsync(businessId);
        if (biz != null)
        {
            biz.PlanName = planName;
            await _db.SaveChangesAsync();
            StatusMessage = $"Updated {biz.Name} to {planName} plan.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSuspendBusinessAsync(int businessId, string? suspensionReason)
    {
        var biz = await _db.Businesses.FindAsync(businessId);
        if (biz != null)
        {
            biz.IsSuspended = true;
            biz.SuspensionReason = string.IsNullOrWhiteSpace(suspensionReason)
                ? "Subscription renewal pending or administrative hold."
                : suspensionReason.Trim();
            await _db.SaveChangesAsync();
            StatusMessage = $"Suspended '{biz.Name}' with notice: \"{biz.SuspensionReason}\"";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostActivateBusinessAsync(int businessId)
    {
        var biz = await _db.Businesses.FindAsync(businessId);
        if (biz != null)
        {
            biz.IsSuspended = false;
            biz.SuspensionReason = null;
            await _db.SaveChangesAsync();
            StatusMessage = $"Activated workspace '{biz.Name}'.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteBusinessAsync(int businessId)
    {
        var biz = await _db.Businesses.FindAsync(businessId);
        if (biz == null) return RedirectToPage();

        bool hasSuperAdmin = await _db.Users.AnyAsync(u => u.BusinessId == businessId && u.Role == "SuperAdmin");
        if (hasSuperAdmin)
        {
            StatusMessage = $"Cannot delete '{biz.Name}' because it is linked to a Super Admin account.";
            return RedirectToPage();
        }

        await using var tx = await _db.Database.BeginTransactionAsync();

        var invIds = await _db.Invoices.Where(i => i.BusinessId == businessId).Select(i => i.Id).ToListAsync();
        if (invIds.Any())
        {
            _db.InvoiceItems.RemoveRange(await _db.InvoiceItems.Where(li => invIds.Contains(li.InvoiceId)).ToListAsync());
            _db.Invoices.RemoveRange(await _db.Invoices.Where(i => i.BusinessId == businessId).ToListAsync());
        }

        var purIds = await _db.PurchaseInvoices.Where(p => p.BusinessId == businessId).Select(p => p.Id).ToListAsync();
        if (purIds.Any())
        {
            _db.PurchaseItems.RemoveRange(await _db.PurchaseItems.Where(pi => purIds.Contains(pi.PurchaseInvoiceId)).ToListAsync());
            _db.PurchaseInvoices.RemoveRange(await _db.PurchaseInvoices.Where(p => p.BusinessId == businessId).ToListAsync());
        }

        _db.KhataPayments.RemoveRange(await _db.KhataPayments.Where(k => k.BusinessId == businessId).ToListAsync());
        _db.Expenses.RemoveRange(await _db.Expenses.Where(e => e.BusinessId == businessId).ToListAsync());
        _db.Items.RemoveRange(await _db.Items.Where(i => i.BusinessId == businessId).ToListAsync());
        _db.Parties.RemoveRange(await _db.Parties.Where(p => p.BusinessId == businessId).ToListAsync());
        _db.AiModels.RemoveRange(await _db.AiModels.Where(m => m.BusinessId == businessId).ToListAsync());
        _db.PlanUpgradeRequests.RemoveRange(await _db.PlanUpgradeRequests.Where(r => r.BusinessId == businessId).ToListAsync());
        _db.Users.RemoveRange(await _db.Users.Where(u => u.BusinessId == businessId).ToListAsync());
        _db.Businesses.Remove(biz);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        StatusMessage = $"Permanently deleted test company '{biz.Name}' and all associated records.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResetUserPasswordAsync(string email, string newPassword, int? requestId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
        if (user != null && !string.IsNullOrWhiteSpace(newPassword))
        {
            var hasher = new PasswordHasher<AppUser>();
            user.PasswordHash = hasher.HashPassword(user, newPassword);

            if (requestId.HasValue)
            {
                var req = await _db.PasswordResetRequests.FindAsync(requestId.Value);
                if (req != null) req.Status = "Completed";
            }
            await _db.SaveChangesAsync();
            StatusMessage = $"Password updated for {user.Email}.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteModelAsync(int modelId)
    {
        var model = await _db.AiModels.FindAsync(modelId);
        if (model != null)
        {
            _db.AiModels.Remove(model);
            await _db.SaveChangesAsync();
            StatusMessage = $"Deleted stored model '{model.DisplayName}' from database.";
        }
        return RedirectToPage();
    }
}
