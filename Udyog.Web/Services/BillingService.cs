using Microsoft.EntityFrameworkCore;
using QRCoder;
using Udyog.Data;
using Udyog.Models;

namespace Udyog.Services;

public class BillingService
{
    private readonly AppDbContext _db;
    public BillingService(AppDbContext db) => _db = db;

    public async Task<Invoice> CreateSaleInvoiceAsync(Invoice draft)
    {
        // Idempotency guard so offline mobile sync retries never create duplicate bills
        var existing = await _db.Invoices.Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.ClientUuid == draft.ClientUuid);
        if (existing != null) return existing;

        await using var tx = await _db.Database.BeginTransactionAsync();
        var biz = await _db.Businesses.FirstAsync(b => b.Id == draft.BusinessId);

        // Multi-tenant Party fallback: ensure Party belongs to this Business
        var party = await _db.Parties
            .FirstOrDefaultAsync(p => p.Id == draft.PartyId && p.BusinessId == draft.BusinessId);

        if (party == null)
        {
            party = await _db.Parties
                .FirstOrDefaultAsync(p => p.BusinessId == draft.BusinessId);

            if (party == null)
            {
                party = new Party
                {
                    BusinessId = draft.BusinessId,
                    Name = "Walk-in Cash Customer",
                    StateCode = biz.StateCode,
                    PartyType = "Customer"
                };
                _db.Parties.Add(party);
                await _db.SaveChangesAsync();
            }
            draft.PartyId = party.Id;
        }

        draft.InvoiceNumber = $"{biz.InvoicePrefix}{biz.NextInvoiceNumber++:D4}";
        draft.PlaceOfSupplyStateCode = party.StateCode;
        bool isIntraState = biz.StateCode == party.StateCode;

        decimal subTotal = 0, cgst = 0, sgst = 0, igst = 0;

        foreach (var line in draft.Items)
        {
            var item = await _db.Items.FirstAsync(i => i.Id == line.ItemId && i.BusinessId == draft.BusinessId);
            line.ItemName = item.Name;
            decimal gross = line.Qty * line.Rate;
            decimal taxable = item.IsTaxInclusive
                ? Math.Round(gross / (1 + (line.TaxRate / 100m)), 2)
                : Math.Round(gross, 2);

            decimal taxAmt = Math.Round(taxable * (line.TaxRate / 100m), 2);
            line.TaxableValue = taxable;

            if (isIntraState)
            {
                line.CGST = Math.Round(taxAmt / 2m, 2);
                line.SGST = taxAmt - line.CGST;
                line.IGST = 0m;
            }
            else
            {
                line.CGST = 0m;
                line.SGST = 0m;
                line.IGST = taxAmt;
            }

            line.LineTotal = taxable + taxAmt;
            subTotal += taxable;
            cgst += line.CGST;
            sgst += line.SGST;
            igst += line.IGST;

            // Deduct sold stock atomically
            item.StockQty -= line.Qty;
        }

        draft.SubTotal = subTotal;
        draft.TotalCGST = cgst;
        draft.TotalSGST = sgst;
        draft.TotalIGST = igst;
        draft.GrandTotal = Math.Round(subTotal + cgst + sgst + igst, 0, MidpointRounding.AwayFromZero);
        draft.BalanceDue = Math.Max(0, draft.GrandTotal - draft.AmountPaid);

        // Update customer Khata balance
        party.CurrentBalance += draft.BalanceDue;

        _db.Invoices.Add(draft);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return draft;
    }

    public string GenerateUpiQrBase64(Business biz, Invoice inv)
    {
        decimal amt = inv.BalanceDue > 0 ? inv.BalanceDue : inv.GrandTotal;
        string payload = $"upi://pay?pa={Uri.EscapeDataString(biz.UpiId)}&pn={Uri.EscapeDataString(biz.Name)}&am={amt:F2}&cu=INR&tn={Uri.EscapeDataString(inv.InvoiceNumber)}";
        using var qrGen = new QRCodeGenerator();
        using var qrData = qrGen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(data: qrData);
        return Convert.ToBase64String(qrCode.GetGraphic(8));
    }
}
