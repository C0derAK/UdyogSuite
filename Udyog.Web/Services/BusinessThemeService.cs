using Microsoft.EntityFrameworkCore;
using Udyog.Data;

namespace Udyog.Services;

public record IndustryOption(string Key, string Label);

public record BusinessUiConfig(
    string BusinessName,
    string IndustryPreset,
    string BrandColor,
    string SidebarBg,
    string DefaultMode,
    string ItemLabel,
    string BatchOrHsnLabel,
    string PartyLabel,
    bool AllowPosBilling,
    bool AllowAiForecast,
    bool AllowKhata,
    bool AllowPurchases
);

public class BusinessThemeService
{
    private readonly AppDbContext _db;
    private readonly ITenantService _tenant;

    public static readonly List<IndustryOption> IndustryOptions = new()
    {
        new("Retail", "Retail & Kirana Store"),
        new("Wholesale", "Wholesale & Distribution"),
        new("Electronics", "Electronics & Hardware"),
        new("Pharmacy", "Pharmacy & Medical"),
        new("AgricultureAqua", "Agriculture & Aqua Farm"),
        new("Poultry", "Poultry Farm"),
        new("Manufacturing", "Manufacturing & FMCG"),
        new("Hospitality", "Restaurant & Cafe"),
        new("Services", "Services & Consultancy"),
        new("Custom", "Custom Business Mode...")
    };

    public BusinessThemeService(AppDbContext db, ITenantService tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<BusinessUiConfig> GetCurrentUiAsync()
    {
        int bizId = _tenant.GetCurrentBusinessId();
        var biz = bizId > 0
            ? await _db.Businesses.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bizId)
            : null;

        string preset = biz?.IndustryPreset ?? "Retail";
        string sidebarBg = (biz?.SidebarStyle ?? "slate") switch
        {
            "navy"    => "#0b192c",
            "emerald" => "#063b2d",
            "royal"   => "#1e1b4b",
            _         => "#111827"
        };

        var (itemLbl, codeLbl, partyLbl) = preset switch
        {
            "Pharma" or "Pharmacy" => ("Medicine / Drug", "Batch & HSN", "Patient / Chemist"),
            "Wholesale"            => ("Bulk SKU / Case", "HSN / Lot", "Distributor / Dealer"),
            "Electronics"          => ("Product / Model", "Serial & HSN", "Client / Enterprise"),
            "AgricultureAqua"      => ("Seed / Feed / Harvest", "Batch & HSN", "Farmer / Buyer / Dealer"),
            "Poultry"              => ("Birds / Eggs / Feed", "Lot & HSN", "Trader / Farm Buyer"),
            "Manufacturing"        => ("Finished Goods / Raw Material", "Batch & HSN", "Distributor / Client"),
            "Hospitality"          => ("Dish / Menu Item", "SAC / Code", "Guest / Table"),
            "Services"             => ("Service / Package", "SAC Code", "Client"),
            _                      => ("Item / Product", "HSN / Barcode", "Customer / Party")
        };

        string badgeLabel = preset == "Custom" && !string.IsNullOrWhiteSpace(biz?.CustomIndustryName)
            ? biz.CustomIndustryName
            : preset switch
            {
                "AgricultureAqua" => "Agro & Aqua",
                _ => preset
            };

        return new BusinessUiConfig(
            biz?.Name ?? "Udyog Workspace",
            badgeLabel,
            biz?.BrandColor ?? "#0f62fe",
            sidebarBg,
            biz?.DefaultColorMode ?? "light",
            itemLbl,
            codeLbl,
            partyLbl,
            biz?.AllowPosBilling ?? true,
            biz?.AllowAiForecast ?? true,
            biz?.AllowKhata ?? true,
            biz?.AllowPurchases ?? true
        );
    }
}
