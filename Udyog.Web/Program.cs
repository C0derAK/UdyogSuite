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

// 5. Non-Destructive Schema Upgrade for Existing Production SQL Server / SQLite Databases
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsSqlServer())
    {
        await db.Database.ExecuteSqlRawAsync(@"
            IF COL_LENGTH('Items', 'SkuBarcode') IS NULL
                ALTER TABLE [Items] ADD [SkuBarcode] nvarchar(max) NULL;

            IF OBJECT_ID('PurchaseInvoices', 'U') IS NULL
            CREATE TABLE [PurchaseInvoices] (
                [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
                [BusinessId] int NOT NULL,
                [PartyId] int NOT NULL,
                [SupplierBillNumber] nvarchar(max) NOT NULL,
                [PurchaseDate] datetime2 NOT NULL,
                [SubTotal] decimal(18,2) NOT NULL,
                [TotalCGST] decimal(18,2) NOT NULL,
                [TotalSGST] decimal(18,2) NOT NULL,
                [TotalIGST] decimal(18,2) NOT NULL,
                [GrandTotal] decimal(18,2) NOT NULL,
                [AmountPaid] decimal(18,2) NOT NULL,
                [BalanceDue] decimal(18,2) NOT NULL
            );

            IF OBJECT_ID('PurchaseItems', 'U') IS NULL
            CREATE TABLE [PurchaseItems] (
                [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
                [PurchaseInvoiceId] int NOT NULL,
                [ItemId] int NOT NULL,
                [ItemName] nvarchar(max) NOT NULL,
                [Qty] decimal(18,2) NOT NULL,
                [PurchaseRate] decimal(18,2) NOT NULL,
                [TaxRate] decimal(5,2) NOT NULL,
                [CGST] decimal(18,2) NOT NULL,
                [SGST] decimal(18,2) NOT NULL,
                [IGST] decimal(18,2) NOT NULL,
                [LineTotal] decimal(18,2) NOT NULL,
                CONSTRAINT [FK_PurchaseItems_PurchaseInvoices] FOREIGN KEY ([PurchaseInvoiceId])
                    REFERENCES [PurchaseInvoices]([Id]) ON DELETE CASCADE
            );

            IF OBJECT_ID('KhataPayments', 'U') IS NULL
            CREATE TABLE [KhataPayments] (
                [Id] int NOT NULL IDENTITY(1,1) PRIMARY KEY,
                [BusinessId] int NOT NULL,
                [PartyId] int NOT NULL,
                [Amount] decimal(18,2) NOT NULL,
                [PaymentMode] nvarchar(max) NOT NULL,
                [ReferenceNote] nvarchar(max) NULL,
                [PaidAt] datetime2 NOT NULL
            );
        ");
    }
    else if (db.Database.IsSqlite())
    {
        await db.Database.ExecuteSqlRawAsync(@"
            CREATE TABLE IF NOT EXISTS PurchaseInvoices (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BusinessId INTEGER NOT NULL,
                PartyId INTEGER NOT NULL,
                SupplierBillNumber TEXT NOT NULL,
                PurchaseDate TEXT NOT NULL,
                SubTotal TEXT NOT NULL,
                TotalCGST TEXT NOT NULL,
                TotalSGST TEXT NOT NULL,
                TotalIGST TEXT NOT NULL,
                GrandTotal TEXT NOT NULL,
                AmountPaid TEXT NOT NULL,
                BalanceDue TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS PurchaseItems (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PurchaseInvoiceId INTEGER NOT NULL REFERENCES PurchaseInvoices(Id) ON DELETE CASCADE,
                ItemId INTEGER NOT NULL,
                ItemName TEXT NOT NULL,
                Qty TEXT NOT NULL,
                PurchaseRate TEXT NOT NULL,
                TaxRate TEXT NOT NULL,
                CGST TEXT NOT NULL,
                SGST TEXT NOT NULL,
                IGST TEXT NOT NULL,
                LineTotal TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS KhataPayments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BusinessId INTEGER NOT NULL,
                PartyId INTEGER NOT NULL,
                Amount TEXT NOT NULL,
                PaymentMode TEXT NOT NULL,
                ReferenceNote TEXT NULL,
                PaidAt TEXT NOT NULL
            );
        ");
    }
}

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





// old one

// using Microsoft.AspNetCore.Authentication.Cookies;
// using Microsoft.AspNetCore.Authentication.JwtBearer;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.IdentityModel.Tokens;
// using System.Text;
// using Udyog.Data;
// using Udyog.Services;

// var builder = WebApplication.CreateBuilder(args);

// // 1. Database Provider (Reads appsettings.Development.json locally, appsettings.json / Env Vars in Production)
// var dbProvider = builder.Configuration["DatabaseProvider"] ?? "SqlServer";
// var connString = builder.Configuration.GetConnectionString("DefaultConnection")
//     ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// builder.Services.AddDbContext<AppDbContext>(options =>
// {
//     if (dbProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
//         options.UseNpgsql(connString);
//     else if (dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
//         options.UseSqlite(connString);
//     else
//         options.UseSqlServer(connString);
// });

// // 2. Dual Authentication (Web Cookies + Mobile JWT Bearer)
// var jwtKey = builder.Configuration["Jwt:Key"] ?? "UdyogSuperSecretJwtSigningKey_ChangeInProduction_2026!";
// builder.Services.AddAuthentication(options =>
// {
//     options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
// })
// .AddCookie(options =>
// {
//     options.LoginPath = "/Account/Login";
// })
// .AddJwtBearer(options =>
// {
//     options.TokenValidationParameters = new TokenValidationParameters
//     {
//         ValidateIssuer = false,
//         ValidateAudience = false,
//         ValidateIssuerSigningKey = true,
//         IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
//     };
// });

// // 3. Register Udyog Application Services
// builder.Services.AddHttpContextAccessor();
// builder.Services.AddScoped<ITenantService, TenantService>();
// builder.Services.AddScoped<BusinessThemeService>();
// builder.Services.AddScoped<BillingService>();
// builder.Services.AddSingleton<SalesForecastService>();
// builder.Services.AddSingleton<ReportExportService>();

// builder.Services.AddCors(options =>
// {
//     options.AddPolicy("UdyogMobilePolicy", policy =>
//         policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
// });

// builder.Services.AddRazorPages();
// builder.Services.AddControllers();

// var app = builder.Build();

// // 4. Create Schema & Seed Initial Demo Business + SuperAdmin
// await UdyogSeeder.SeedAsync(app.Services);

// if (!app.Environment.IsDevelopment())
// {
//     app.UseExceptionHandler("/Error");
//     app.UseHsts();
//     app.UseHttpsRedirection();
// }

// app.UseStaticFiles();
// app.UseRouting();
// app.UseCors("UdyogMobilePolicy");
// app.UseAuthentication();
// app.UseAuthorization();

// app.MapRazorPages();
// app.MapControllers();
// app.MapGet("/", () => Results.Redirect("/Dashboard"));

// app.Run();
