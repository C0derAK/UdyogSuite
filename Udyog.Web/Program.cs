using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Udyog.Data;
using Udyog.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Database Provider (Reads appsettings.Development.json locally, appsettings.json / Env Vars in Production)
var dbProvider = builder.Configuration["DatabaseProvider"] ?? "SqlServer";
var connString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (dbProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connString);
    else if (dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        options.UseSqlite(connString);
    else
        options.UseSqlServer(connString);
});

// 2. Dual Authentication (Web Cookies + Mobile JWT Bearer)
var jwtKey = builder.Configuration["Jwt:Key"] ?? "UdyogSuperSecretJwtSigningKey_ChangeInProduction_2026!";
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.LoginPath = "/Account/Login";
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
});

// 3. Register Udyog Application Services
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantService, TenantService>();
builder.Services.AddScoped<BusinessThemeService>();
builder.Services.AddScoped<BillingService>();
builder.Services.AddSingleton<SalesForecastService>();
builder.Services.AddSingleton<ReportExportService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("UdyogMobilePolicy", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

builder.Services.AddRazorPages();
builder.Services.AddControllers();

var app = builder.Build();

// 4. Create Schema & Seed Initial Demo Business + SuperAdmin
await UdyogSeeder.SeedAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseCors("UdyogMobilePolicy");
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/Dashboard"));

app.Run();
