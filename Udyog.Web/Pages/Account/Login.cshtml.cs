using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Udyog.Data;
using Udyog.Models;

namespace Udyog.Pages.Account;

public class LoginModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<AppUser> _hasher = new();

    public LoginModel(AppDbContext db) => _db = db;

    // Login Inputs
    [BindProperty] public string LoginEmail { get; set; } = string.Empty;
    [BindProperty] public string LoginPassword { get; set; } = string.Empty;
    [BindProperty] public bool RememberMe { get; set; } = true;

    // Registration Inputs
    [BindProperty] public string FullName { get; set; } = string.Empty;
    [BindProperty] public List<string> CoOwnersList { get; set; } = new();
    [BindProperty] public string BusinessName { get; set; } = string.Empty;
    [BindProperty] public string IndustryPreset { get; set; } = "Retail";
    [BindProperty] public string? CustomIndustryName { get; set; }
    [BindProperty] public string Phone { get; set; } = string.Empty;
    [BindProperty] public string? GSTIN { get; set; }
    [BindProperty] public string Country { get; set; } = "India";
    [BindProperty] public string StateCode { get; set; } = "29";
    [BindProperty] public string CityTownVillage { get; set; } = string.Empty;
    [BindProperty] public string Address { get; set; } = string.Empty;
    [BindProperty] public string UpiId { get; set; } = string.Empty;
    [BindProperty] public string RegisterEmail { get; set; } = string.Empty;
    [BindProperty] public string RegisterPassword { get; set; } = string.Empty;

    public string ActiveTab { get; set; } = "login";
    public string? ErrorMessage { get; set; }

    // Greeting Popup Triggers passed across redirect via TempData
    [TempData] public string? PopupType { get; set; }
    [TempData] public string? PopupUserName { get; set; }
    [TempData] public string? PopupBusinessName { get; set; }

    public IActionResult OnGet(string? tab = "login")
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("SuperAdmin"))
                return RedirectToPage("/Admin/Dashboard");
            if (User.IsInRole("Cashier"))
                return RedirectToPage("/Invoices/Create");
            return RedirectToPage("/Dashboard");
        }
        ActiveTab = tab == "register" ? "register" : "login";
        return Page();
    }

    public async Task<IActionResult> OnPostLoginAsync(string? returnUrl = null)
    {
        ActiveTab = "login";
        var email = LoginEmail.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(u => u.Business)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user == null || _hasher.VerifyHashedPassword(user, user.PasswordHash, LoginPassword) == PasswordVerificationResult.Failed)
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }

        if (!user.IsActive)
        {
            ErrorMessage = "Your user login has been disabled by your administrator.";
            return Page();
        }

        if (user.Business?.IsSuspended == true && user.Role != "SuperAdmin")
        {
            ErrorMessage = string.IsNullOrWhiteSpace(user.Business.SuspensionReason)
                ? "Your business workspace is currently suspended. Contact Udyog Support."
                : $"Workspace Suspended: {user.Business.SuspensionReason}";
            return Page();
        }

        await SignInUserAsync(user, RememberMe);

        PopupType = "welcome";
        PopupUserName = user.FullName;
        PopupBusinessName = user.Business?.Name ?? "Udyog Workspace";

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        if (user.Role == "SuperAdmin")
            return RedirectToPage("/Admin/Dashboard");
        if (user.Role == "Cashier")
            return RedirectToPage("/Invoices/Create");

        return RedirectToPage("/Dashboard");
    }

    public async Task<IActionResult> OnPostRegisterAsync()
    {
        ActiveTab = "register";
        var email = RegisterEmail.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email))
        {
            ErrorMessage = "An account with this email already exists.";
            return Page();
        }

        await using var tx = await _db.Database.BeginTransactionAsync();

        var allOwners = new List<string> { FullName.Trim() };
        allOwners.AddRange(CoOwnersList.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim()));

        bool hasManualCustom = !string.IsNullOrWhiteSpace(CustomIndustryName);
        string resolvedPreset = hasManualCustom
            ? "Custom"
            : (string.IsNullOrWhiteSpace(IndustryPreset) ? "Retail" : IndustryPreset.Trim());

        var biz = new Models.Business
        {
            Name = BusinessName.Trim(),
            IndustryPreset = resolvedPreset,
            CustomIndustryName = hasManualCustom ? CustomIndustryName!.Trim() : string.Empty,
            Phone = Phone?.Trim() ?? string.Empty,
            GSTIN = string.IsNullOrWhiteSpace(GSTIN) ? "URP" : GSTIN.Trim().ToUpperInvariant(),
            Country = string.IsNullOrWhiteSpace(Country) ? "India" : Country.Trim(),
            StateCode = string.IsNullOrWhiteSpace(StateCode) ? "29" : StateCode.Trim(),
            CityTownVillage = CityTownVillage?.Trim() ?? string.Empty,
            Address = Address?.Trim() ?? string.Empty,
            CoOwners = string.Join(", ", allOwners.Distinct(StringComparer.OrdinalIgnoreCase)),
            UpiId = string.IsNullOrWhiteSpace(UpiId) ? "merchant@upi" : UpiId.Trim(),
            PlanName = "Free"
        };
        _db.Businesses.Add(biz);
        await _db.SaveChangesAsync();

        var user = new AppUser
        {
            FullName = FullName.Trim(),
            Email = email,
            Role = "Owner",
            IsActive = true,
            BusinessId = biz.Id
        };
        user.PasswordHash = _hasher.HashPassword(user, RegisterPassword);
        _db.Users.Add(user);

        _db.Parties.Add(new Party
        {
            BusinessId = biz.Id,
            Name = "Walk-in Cash Customer",
            StateCode = biz.StateCode,
            PartyType = "Customer"
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await SignInUserAsync(user, true);

        PopupType = "welcome";
        PopupUserName = user.FullName;
        PopupBusinessName = biz.Name;

        return RedirectToPage("/Business/Settings");
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        var userName = User.Identity?.Name ?? "User";
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        PopupType = "goodbye";
        PopupUserName = userName;
        return RedirectToPage("/Account/Login");
    }

    private async Task SignInUserAsync(AppUser user, bool rememberMe)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("BusinessId", user.BusinessId.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = rememberMe, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30) });
    }
}
