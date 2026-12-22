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

[Route("api/auth")]
[ApiController]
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

    public record RegisterDto(string FullName, string Email, string Password, string BusinessName, string StateCode, string UpiId);
    public record LoginDto(string Email, string Password);

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto)
    {
        var cleanEmail = dto.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == cleanEmail))
            return BadRequest("Email already registered.");

        var biz = new Business
        {
            Name = dto.BusinessName.Trim(),
            StateCode = string.IsNullOrWhiteSpace(dto.StateCode) ? "29" : dto.StateCode.Trim(),
            UpiId = string.IsNullOrWhiteSpace(dto.UpiId) ? "merchant@upi" : dto.UpiId.Trim()
        };
        _db.Businesses.Add(biz);
        await _db.SaveChangesAsync();

        var user = new AppUser
        {
            FullName = dto.FullName.Trim(),
            Email = cleanEmail,
            Role = "Owner",
            IsActive = true,
            BusinessId = biz.Id
        };
        user.PasswordHash = _hasher.HashPassword(user, dto.Password);
        _db.Users.Add(user);

        _db.Parties.Add(new Party
        {
            BusinessId = biz.Id,
            Name = "Walk-in Cash Customer",
            StateCode = biz.StateCode,
            PartyType = "Customer"
        });
        await _db.SaveChangesAsync();

        return Ok(new { token = GenerateJwt(user), businessId = biz.Id, businessName = biz.Name });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        var cleanEmail = dto.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(u => u.Business)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == cleanEmail);

        if (user == null || _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password) == PasswordVerificationResult.Failed)
            return Unauthorized("Invalid email or password.");

        if (!user.IsActive || user.Business?.IsSuspended == true)
            return Forbid();

        return Ok(new { token = GenerateJwt(user), businessId = user.BusinessId, businessName = user.Business?.Name });
    }

    private string GenerateJwt(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("BusinessId", user.BusinessId.ToString())
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"] ?? "UdyogSuperSecretJwtSigningKey_ChangeInProduction_2026!"));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(claims: claims, expires: DateTime.UtcNow.AddDays(30), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
