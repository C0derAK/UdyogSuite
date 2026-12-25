using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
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

    public List<BusinessRow> Businesses { get; set; } = new();
    public List<ModelRow> AllModels { get; set; } = new();
    public List<PasswordResetRequest> PendingResets { get; set; } = new();
    public List<PlanUpgradeRequest> PendingUpgrades { get; set; } = new();

    [BindProperty] public PlatformSetting GreetingSettings { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public class BusinessRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public string OwnerEmail { get; set; } = string.Empty;
        public string PlanName { get; set; } = "Free";
        public bool IsSuspended { get; set; }
        public int InvoiceCount { get; set; }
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
        TotalBusinesses = await _db.Businesses.CountAsync();
        TotalUsers = await _db.Users.CountAsync();
        TotalInvoices = await _db.Invoices.CountAsync();

        var totalDouble = await _db.Invoices.SumAsync(i => (double?)i.GrandTotal) ?? 0.0;
        PlatformGmv = (decimal)totalDouble;

        long totalBytes = await _db.AiModels.SumAsync(m => (long?)m.ModelBytes.Length) ?? 0L;
        ModelsStorageMb = Math.Round(totalBytes / (1024.0 * 1024.0), 2);

        GreetingSettings = await _db.PlatformSettings.FirstOrDefaultAsync() ?? new PlatformSetting();

        var bizList = await _db.Businesses.OrderByDescending(x => x.Id).ToListAsync();
        var usersList = await _db.Users.ToListAsync();
        var invoiceStats = await _db.Invoices
            .GroupBy(i => i.BusinessId)
            .Select(g => new
            {
                BusinessId = g.Key,
                Count = g.Count(),
                Sum = g.Sum(x => (double)x.GrandTotal)
            })
            .ToListAsync();

        Businesses = bizList.Select(b =>
        {
            var stat = invoiceStats.FirstOrDefault(s => s.BusinessId == b.Id);
            return new BusinessRow
            {
                Id = b.Id,
                Name = b.Name,
                GSTIN = b.GSTIN,
                PlanName = b.PlanName,
                IsSuspended = b.IsSuspended,
                OwnerEmail = usersList.FirstOrDefault(u => u.BusinessId == b.Id)?.Email ?? "-",
                InvoiceCount = stat?.Count ?? 0,
                TotalSales = (decimal)(stat?.Sum ?? 0.0)
            };
        }).ToList();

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

    public async Task<IActionResult> OnPostSaveGreetingAsync()
    {
        var existing = await _db.PlatformSettings.FirstOrDefaultAsync();
        if (existing == null)
        {
            _db.PlatformSettings.Add(GreetingSettings);
        }
        else
        {
            existing.WelcomeTitle = GreetingSettings.WelcomeTitle;
            existing.WelcomeSubtitle = GreetingSettings.WelcomeSubtitle;
            existing.LogoutMessage = GreetingSettings.LogoutMessage;
            existing.PlatformUpiId = string.IsNullOrWhiteSpace(GreetingSettings.PlatformUpiId) ? "udyog-saas@upi" : GreetingSettings.PlatformUpiId.Trim();
            existing.ProMonthlyPrice = GreetingSettings.ProMonthlyPrice > 0 ? GreetingSettings.ProMonthlyPrice : 499m;
            existing.EnterpriseMonthlyPrice = GreetingSettings.EnterpriseMonthlyPrice > 0 ? GreetingSettings.EnterpriseMonthlyPrice : 1499m;
        }
        await _db.SaveChangesAsync();
        StatusMessage = "Updated platform branding, UPI ID, and subscription pricing!";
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

    public async Task<IActionResult> OnPostToggleSuspendAsync(int businessId)
    {
        var biz = await _db.Businesses.FindAsync(businessId);
        if (biz != null)
        {
            biz.IsSuspended = !biz.IsSuspended;
            await _db.SaveChangesAsync();
            StatusMessage = $"{biz.Name} is now {(biz.IsSuspended ? "Suspended" : "Active")}.";
        }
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
