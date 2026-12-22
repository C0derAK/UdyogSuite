using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Udyog.Data;
using Udyog.Models;

namespace Udyog.Pages.Account;

public class ResetPasswordModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<AppUser> _hasher = new();

    public ResetPasswordModel(AppDbContext db) => _db = db;

    [BindProperty] public string Email { get; set; } = string.Empty;
    [BindProperty] public string VerificationCode { get; set; } = string.Empty; // Registered UPI ID or GSTIN
    [BindProperty] public string NewPassword { get; set; } = string.Empty;
    [BindProperty] public string Reason { get; set; } = string.Empty;

    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }

    // Option 1: Instant self-service reset by verifying registered Business UPI ID or GSTIN
    public async Task<IActionResult> OnPostInstantResetAsync()
    {
        var cleanEmail = Email.Trim().ToLowerInvariant();
        var code = VerificationCode.Trim();

        var user = await _db.Users.Include(u => u.Business)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == cleanEmail);

        if (user == null || user.Business == null)
        {
            ErrorMessage = "No account found with that email address.";
            return Page();
        }

        bool matchesUpi = !string.IsNullOrWhiteSpace(user.Business.UpiId) &&
                          user.Business.UpiId.Equals(code, StringComparison.OrdinalIgnoreCase);
        bool matchesGstin = !string.IsNullOrWhiteSpace(user.Business.GSTIN) &&
                            user.Business.GSTIN != "URP" &&
                            user.Business.GSTIN.Equals(code, StringComparison.OrdinalIgnoreCase);

        if (!matchesUpi && !matchesGstin)
        {
            ErrorMessage = "Verification failed. Enter the exact Merchant UPI ID or GSTIN registered with your business, or submit an Admin Reset Ticket.";
            return Page();
        }

        user.PasswordHash = _hasher.HashPassword(user, NewPassword);
        await _db.SaveChangesAsync();

        SuccessMessage = "Password updated successfully! You can now sign in with your new password.";
        return Page();
    }

    // Option 2: Submit reset ticket to Udyog Super Admin
    public async Task<IActionResult> OnPostAdminTicketAsync()
    {
        var cleanEmail = Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == cleanEmail))
        {
            _db.PasswordResetRequests.Add(new PasswordResetRequest
            {
                Email = cleanEmail,
                Reason = string.IsNullOrWhiteSpace(Reason) ? "Forgot login password" : Reason.Trim()
            });
            await _db.SaveChangesAsync();
        }
        SuccessMessage = "Reset ticket submitted. The Udyog Super Admin will review and update your password.";
        return Page();
    }
}
