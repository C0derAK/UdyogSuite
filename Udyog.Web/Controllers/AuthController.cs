using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Udyog.Data;
using Udyog.Models;

namespace Udyog.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly PasswordHasher<AppUser> _hasher = new();

    public AuthController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    public record LoginRequest(string Email, string Password);

    public record RegisterMobileRequest(
        string FullName,
        string BusinessName,
        string Phone,
        string? GSTIN,
        string StateCode,
        string? CityTownVillage,
        string? UpiId,
        string? IndustryPreset,
        string? CustomIndustryName,
        string Email,
        string Password
    );

    public record ResetPasswordTicketRequest(string Email, string? Reason);

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(u => u.Business)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user == null || _hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Invalid email or password." });

        if (!user.IsActive)
            return StatusCode(403, new { message = "Your user login has been disabled by your administrator." });

        if (user.Business?.IsSuspended == true && user.Role != "SuperAdmin")
        {
            string reason = string.IsNullOrWhiteSpace(user.Business.SuspensionReason)
                ? "Your business workspace is temporarily suspended. Please contact Udyog Support."
                : $"Workspace Suspended: {user.Business.SuspensionReason}";
            return StatusCode(403, new { message = reason });
        }

        var (token, expiresAt) = BuildJwtToken(user);

        return Ok(new
        {
            token,
            expiresAt,
            user = new { user.Id, user.FullName, user.Email, user.Role, user.BusinessId },
            business = new
            {
                user.Business?.Name,
                user.Business?.IndustryPreset,
                user.Business?.BrandColor,
                user.Business?.DefaultColorMode,
                user.Business?.StateCode,
                user.Business?.UpiId
            }
        });
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterMobileRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.FullName) ||
            string.IsNullOrWhiteSpace(req.BusinessName) ||
            string.IsNullOrWhiteSpace(req.Email) ||
            string.IsNullOrWhiteSpace(req.Password) ||
            req.Password.Length < 6)
        {
            return BadRequest(new { message = "Name, business name, email, and a password (min 6 chars) are required." });
        }

        var email = req.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email))
            return Conflict(new { message = "An account with this email already exists." });

        await using var tx = await _db.Database.BeginTransactionAsync();

        bool hasCustom = !string.IsNullOrWhiteSpace(req.CustomIndustryName);
        string resolvedPreset = hasCustom
            ? "Custom"
            : (string.IsNullOrWhiteSpace(req.IndustryPreset) ? "Retail" : req.IndustryPreset.Trim());

        var biz = new Business
        {
            Name = req.BusinessName.Trim(),
            Phone = req.Phone?.Trim() ?? string.Empty,
            GSTIN = string.IsNullOrWhiteSpace(req.GSTIN) ? "URP" : req.GSTIN.Trim().ToUpperInvariant(),
            StateCode = string.IsNullOrWhiteSpace(req.StateCode) ? "29" : req.StateCode.Trim(),
            CityTownVillage = req.CityTownVillage?.Trim() ?? string.Empty,
            Country = "India",
            CoOwners = req.FullName.Trim(),
            IndustryPreset = resolvedPreset,
            CustomIndustryName = hasCustom ? req.CustomIndustryName!.Trim() : string.Empty,
            UpiId = string.IsNullOrWhiteSpace(req.UpiId) ? "merchant@upi" : req.UpiId.Trim(),
            PlanName = "Free"
        };
        _db.Businesses.Add(biz);
        await _db.SaveChangesAsync();

        var user = new AppUser
        {
            FullName = req.FullName.Trim(),
            Email = email,
            Role = "Owner",
            IsActive = true,
            BusinessId = biz.Id,
            Business = biz
        };
        user.PasswordHash = _hasher.HashPassword(user, req.Password);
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

        var (token, expiresAt) = BuildJwtToken(user);

        return Ok(new
        {
            token,
            expiresAt,
            user = new { user.Id, user.FullName, user.Email, user.Role, user.BusinessId },
            business = new
            {
                biz.Name,
                biz.IndustryPreset,
                biz.BrandColor,
                biz.DefaultColorMode,
                biz.StateCode,
                biz.UpiId
            }
        });
    }

    [HttpPost("reset-request")]
    public async Task<IActionResult> RequestPasswordReset([FromBody] ResetPasswordTicketRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Email))
            return BadRequest(new { message = "Please enter your registered email address." });

        var email = req.Email.Trim().ToLowerInvariant();
        var userExists = await _db.Users.AnyAsync(u => u.Email.ToLower() == email);
        if (!userExists)
            return NotFound(new { message = "No account found with this email address." });

        _db.PasswordResetRequests.Add(new PasswordResetRequest
        {
            Email = email,
            Reason = string.IsNullOrWhiteSpace(req.Reason) ? "Requested from Android App" : req.Reason.Trim(),
            Status = "Pending"
        });
        await _db.SaveChangesAsync();

        return Ok(new { message = "Reset request sent! Super Admin will assign your temporary password shortly." });
    }

    private (string Token, DateTime ExpiresAt) BuildJwtToken(AppUser user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("BusinessId", user.BusinessId.ToString())
        };

        var expires = DateTime.UtcNow.AddDays(30);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
