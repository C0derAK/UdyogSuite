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
        var existing = await _db.Invoices.Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.ClientUuid == draft.ClientUuid);
        if (existing != null) return existing;

        await using var tx = await _db.Database.BeginTransactionAsync();
        var biz = await _db.Businesses.FirstAsync(b => b.Id == draft.BusinessId);

        var party = await _db.Parties
            .FirstOrDefaultAsync(p => p.Id == draft.PartyId && p.BusinessId == draft.BusinessId)
            ?? await _db.Parties.FirstOrDefaultAsync(p => p.BusinessId == draft.BusinessId);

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

            // Deduct sold stock
            item.StockQty -= line.Qty;
        }

        draft.SubTotal = subTotal;
        draft.TotalCGST = cgst;
        draft.TotalSGST = sgst;
        draft.TotalIGST = igst;
        draft.GrandTotal = Math.Round(subTotal + cgst + sgst + igst, 0, MidpointRounding.AwayFromZero);
        draft.BalanceDue = Math.Max(0, draft.GrandTotal - draft.AmountPaid);

        party.CurrentBalance += draft.BalanceDue;

        _db.Invoices.Add(draft);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return draft;
    }

    public async Task<PurchaseInvoice> CreatePurchaseInvoiceAsync(PurchaseInvoice draft)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var biz = await _db.Businesses.FirstAsync(b => b.Id == draft.BusinessId);
        var supplier = await _db.Parties.FirstAsync(p => p.Id == draft.PartyId && p.BusinessId == draft.BusinessId);

        bool isIntraState = biz.StateCode == supplier.StateCode;
        decimal subTotal = 0, cgst = 0, sgst = 0, igst = 0;

        foreach (var line in draft.Items)
        {
            var item = await _db.Items.FirstAsync(i => i.Id == line.ItemId && i.BusinessId == draft.BusinessId);
            line.ItemName = item.Name;
            decimal taxable = Math.Round(line.Qty * line.PurchaseRate, 2);
            decimal taxAmt = Math.Round(taxable * (line.TaxRate / 100m), 2);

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

            // Increase stock & update latest purchase rate
            item.StockQty += line.Qty;
            item.PurchasePrice = line.PurchaseRate;
        }

        draft.SubTotal = subTotal;
        draft.TotalCGST = cgst;
        draft.TotalSGST = sgst;
        draft.TotalIGST = igst;
        draft.GrandTotal = Math.Round(subTotal + cgst + sgst + igst, 0, MidpointRounding.AwayFromZero);
        draft.BalanceDue = Math.Max(0, draft.GrandTotal - draft.AmountPaid);

        // Track supplier payable balance
        supplier.CurrentBalance += draft.BalanceDue;

        _db.PurchaseInvoices.Add(draft);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return draft;
    }

    public async Task RecordKhataPaymentAsync(int businessId, int partyId, decimal amount, string mode, string? note)
    {
        if (amount <= 0) return;
        await using var tx = await _db.Database.BeginTransactionAsync();

        var party = await _db.Parties.FirstAsync(p => p.Id == partyId && p.BusinessId == businessId);
        party.CurrentBalance = Math.Max(0, party.CurrentBalance - amount);

        // Also settle oldest unpaid sale invoices for this customer
        decimal remaining = amount;
        var unpaidBills = await _db.Invoices
            .Where(i => i.BusinessId == businessId && i.PartyId == partyId && i.BalanceDue > 0)
            .OrderBy(i => i.InvoiceDate)
            .ToListAsync();

        foreach (var bill in unpaidBills)
        {
            if (remaining <= 0) break;
            decimal applied = Math.Min(bill.BalanceDue, remaining);
            bill.AmountPaid += applied;
            bill.BalanceDue -= applied;
            remaining -= applied;
        }

        _db.KhataPayments.Add(new KhataPayment
        {
            BusinessId = businessId,
            PartyId = partyId,
            Amount = amount,
            PaymentMode = mode,
            ReferenceNote = note
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public string BuildWhatsAppReminderUrl(Business biz, Party party, decimal dueAmount, string? invoiceNo = null)
    {
        string digits = new string((party.Phone ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length == 10) digits = "91" + digits;

        string billRef = string.IsNullOrWhiteSpace(invoiceNo) ? "" : $" for Bill *{invoiceNo}*";
        string msg = $"Namaste *{party.Name}*,\n\n" +
                     $"Friendly payment reminder from *{biz.Name}*{billRef}.\n" +
                     $"Pending Balance: *₹{dueAmount:N2}*\n" +
                     $"Pay via UPI ID: *{biz.UpiId}*\n\n" +
                     $"Thank you for your business!";

        string encoded = Uri.EscapeDataString(msg);
        return string.IsNullOrEmpty(digits)
            ? $"https://wa.me/?text={encoded}"
            : $"https://wa.me/{digits}?text={encoded}";
        }
    public string GenerateUpiQrBase64(Business biz, Invoice inv)
    {
        decimal amt = inv.BalanceDue > 0 ? inv.BalanceDue : inv.GrandTotal;
        string payload = $"upi://pay?pa={Uri.EscapeDataString(biz.UpiId)}&pn={Uri.EscapeDataString(biz.Name)}&am={amt:F2}&cu=INR&tn={Uri.EscapeDataString(inv.InvoiceNumber)}";
        using var qrGen = new QRCodeGenerator();
        using var data = qrGen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(data);
        return Convert.ToBase64String(qrCode.GetGraphic(8));
    }
}
