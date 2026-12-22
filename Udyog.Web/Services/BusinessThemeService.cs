using Microsoft.EntityFrameworkCore;
using Udyog.Data;

namespace Udyog.Services;

public record BusinessUiConfig(
    string BusinessName,
    string IndustryPreset,
    string BrandColor,
    string SidebarBg,
    string DefaultMode,
    string ItemLabel,
    string BatchOrHsnLabel,
    string PartyLabel
);

public class BusinessThemeService
{
    private readonly AppDbContext _db;
    private readonly ITenantService _tenant;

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
            "Pharma"      => ("Medicine / Drug", "Batch & HSN", "Patient / Chemist"),
            "Wholesale"   => ("Bulk SKU / Case", "HSN / Lot", "Distributor / Dealer"),
            "Electronics" => ("Product / Model", "Serial & HSN", "Client / Enterprise"),
            _             => ("Item / Product", "HSN / Barcode", "Customer / Party")
        };

        return new BusinessUiConfig(
            biz?.Name ?? "Udyog Workspace",
            preset,
            biz?.BrandColor ?? "#0f62fe",
            sidebarBg,
            biz?.DefaultColorMode ?? "light",
            itemLbl,
            codeLbl,
            partyLbl
        );
    }
}
