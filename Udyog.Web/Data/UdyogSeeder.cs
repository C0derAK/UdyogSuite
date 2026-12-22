using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Udyog.Models;

namespace Udyog.Data;

public static class UdyogSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Creates database & tables automatically if they do not exist yet
        await db.Database.EnsureCreatedAsync();

        // 1. Seed default demo Business, Parties, Items & 30 days of historical invoices
        if (!await db.Businesses.AnyAsync())
        {
            var biz = new Business
            {
                Name = "Udyog Enterprises",
                GSTIN = "29AABCU9603R1ZM",
                StateCode = "29",
                Address = "Marathahalli, Bengaluru, Karnataka",
                UpiId = "udyog.store@upi",
                InvoicePrefix = "INV-",
                NextInvoiceNumber = 1001,
                IndustryPreset = "Retail",
                BrandColor = "#0f62fe",
                SidebarStyle = "slate",
                DefaultColorMode = "light"
            };
            db.Businesses.Add(biz);
            await db.SaveChangesAsync();

            var p1 = new Party
            {
                BusinessId = biz.Id,
                Name = "Kiran Traders (Intra-State)",
                Phone = "9876543210",
                StateCode = "29",
                PartyType = "Customer"
            };
            var p2 = new Party
            {
                BusinessId = biz.Id,
                Name = "Metro Mart Chennai (Inter-State)",
                Phone = "9123456780",
                GSTIN = "33AABCM1234F1Z2",
                StateCode = "33",
                PartyType = "Customer"
            };
            db.Parties.AddRange(p1, p2);

            var i1 = new Item
            {
                BusinessId = biz.Id,
                Name = "Thermal Printer Roll 80mm",
                HsnSac = "4811",
                Unit = "BOX",
                SalePrice = 120m,
                PurchasePrice = 80m,
                TaxRate = 18m,
                StockQty = 200m,
                LowStockAlert = 15m
            };
            var i2 = new Item
            {
                BusinessId = biz.Id,
                Name = "Wireless Barcode Scanner",
                HsnSac = "8471",
                Unit = "PCS",
                SalePrice = 1850m,
                PurchasePrice = 1300m,
                TaxRate = 18m,
                StockQty = 45m,
                LowStockAlert = 5m
            };
            var i3 = new Item
            {
                BusinessId = biz.Id,
                Name = "A4 GST Billing Paper Ream",
                HsnSac = "4802",
                Unit = "PKT",
                SalePrice = 260m,
                PurchasePrice = 195m,
                TaxRate = 12m,
                StockQty = 120m,
                LowStockAlert = 10m
            };
            db.Items.AddRange(i1, i2, i3);
            await db.SaveChangesAsync();

            // Seed 30 days of historical sales so AI Forecasting works immediately on first run
            var rng = new Random(42);
            for (int d = 30; d >= 1; d--)
            {
                var date = DateTime.UtcNow.Date.AddDays(-d);
                decimal weekendBoost = (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday) ? 1800m : 0m;
                decimal dailyBase = 2500m + ((30 - d) * 40m) + weekendBoost + rng.Next(200, 1200);
                decimal gst = Math.Round(dailyBase * 0.18m, 2);

                db.Invoices.Add(new Invoice
                {
                    BusinessId = biz.Id,
                    PartyId = p1.Id,
                    InvoiceNumber = $"INV-{1000 - d}",
                    InvoiceDate = date,
                    PlaceOfSupplyStateCode = "29",
                    SubTotal = dailyBase,
                    TotalCGST = Math.Round(gst / 2m, 2),
                    TotalSGST = gst - Math.Round(gst / 2m, 2),
                    TotalIGST = 0m,
                    GrandTotal = Math.Round(dailyBase + gst, 0, MidpointRounding.AwayFromZero),
                    AmountPaid = Math.Round(dailyBase + gst, 0, MidpointRounding.AwayFromZero),
                    BalanceDue = 0m
                });
            }
            await db.SaveChangesAsync();
        }

        // 2. Seed default Super Admin account
        if (!await db.Users.AnyAsync(u => u.Role == "SuperAdmin"))
        {
            var firstBiz = await db.Businesses.FirstAsync();
            var hasher = new PasswordHasher<AppUser>();
            var admin = new AppUser
            {
                FullName = "Udyog Super Admin",
                Email = "admin@udyog.app",
                Role = "SuperAdmin",
                BusinessId = firstBiz.Id,
                IsActive = true
            };
            admin.PasswordHash = hasher.HashPassword(admin, "Admin@12345");
            db.Users.Add(admin);
            await db.SaveChangesAsync();
        }
    }
}
