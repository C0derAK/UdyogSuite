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

        string docType = string.IsNullOrWhiteSpace(draft.DocumentType) ? "TaxInvoice" : draft.DocumentType;
        draft.DocumentType = docType;

        // Enforce Free Plan limit (50 Tax Invoices per month)
        if (docType == "TaxInvoice" && string.Equals(biz.PlanName, "Free", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTime.UtcNow;
            int monthlyBills = await _db.Invoices.CountAsync(i =>
                i.BusinessId == draft.BusinessId &&
                i.DocumentType == "TaxInvoice" &&
                i.InvoiceDate.Month == now.Month &&
                i.InvoiceDate.Year == now.Year);

            if (monthlyBills >= 50)
                throw new InvalidOperationException("Free plan limit reached (50 GST invoices/month). Upgrade to Pro in Business Settings for unlimited billing.");
        }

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

        if (docType == "Estimate")
        {
            int estCount = await _db.Invoices.CountAsync(i => i.BusinessId == draft.BusinessId && i.DocumentType == "Estimate");
            draft.InvoiceNumber = $"EST-{(estCount + 1):D4}";
        }
        else if (docType == "CreditNote")
        {
            int cnCount = await _db.Invoices.CountAsync(i => i.BusinessId == draft.BusinessId && i.DocumentType == "CreditNote");
            draft.InvoiceNumber = $"CN-{(cnCount + 1):D4}";
        }
        else
        {
            draft.InvoiceNumber = $"{biz.InvoicePrefix}{biz.NextInvoiceNumber++:D4}";
        }

        draft.PlaceOfSupplyStateCode = party.StateCode;
        bool isIntraState = biz.StateCode == party.StateCode;

        decimal subTotal = 0, cgst = 0, sgst = 0, igst = 0;

        foreach (var line in draft.Items)
        {
            var item = await _db.Items.FirstAsync(i => i.Id == line.ItemId && i.BusinessId == draft.BusinessId);
            line.ItemName = item.Name;

            if (docType == "TaxInvoice" && item.StockQty < line.Qty)
                throw new InvalidOperationException($"Insufficient stock for '{item.Name}'. Available: {item.StockQty} {item.Unit}, Requested: {line.Qty} {item.Unit}.");

            decimal grossBeforeDiscount = line.Qty * line.Rate;
            decimal discountAmt = Math.Round(grossBeforeDiscount * (Math.Clamp(line.DiscountPercent, 0, 100) / 100m), 2);
            decimal gross = Math.Max(0, grossBeforeDiscount - discountAmt);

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

            // TaxInvoice deducts stock; CreditNote restores stock; Estimate leaves stock untouched
            if (docType == "TaxInvoice")
                item.StockQty -= line.Qty;
            else if (docType == "CreditNote")
                item.StockQty += line.Qty;
        }

        draft.SubTotal = subTotal;
        draft.TotalCGST = cgst;
        draft.TotalSGST = sgst;
        draft.TotalIGST = igst;
        draft.GrandTotal = Math.Round(subTotal + cgst + sgst + igst + Math.Max(0, draft.ShippingCharges), 0, MidpointRounding.AwayFromZero);

        if (docType == "Estimate")
        {
            draft.AmountPaid = 0;
            draft.BalanceDue = 0;
        }
        else if (docType == "CreditNote")
        {
            draft.BalanceDue = Math.Max(0, draft.GrandTotal - draft.AmountPaid);
            party.CurrentBalance = Math.Max(0, party.CurrentBalance - draft.GrandTotal);
        }
        else
        {
            draft.BalanceDue = Math.Max(0, draft.GrandTotal - draft.AmountPaid);
            party.CurrentBalance += draft.BalanceDue;
        }

        _db.Invoices.Add(draft);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return draft;
    }

    public async Task<Invoice?> ConvertEstimateToInvoiceAsync(int estimateId, int businessId)
    {
        var est = await _db.Invoices
            .Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == estimateId && i.BusinessId == businessId && i.DocumentType == "Estimate");

        if (est == null) return null;

        var invoiceDraft = new Invoice
        {
            BusinessId = businessId,
            PartyId = est.PartyId,
            DocumentType = "TaxInvoice",
            ShippingCharges = est.ShippingCharges,
            VehicleNumber = est.VehicleNumber,
            TransporterName = est.TransporterName,
            EWayBillNumber = est.EWayBillNumber,
            AmountPaid = 0,
            Items = est.Items.Select(l => new InvoiceItem
            {
                ItemId = l.ItemId,
                Qty = l.Qty,
                Rate = l.Rate,
                DiscountPercent = l.DiscountPercent,
                TaxRate = l.TaxRate
            }).ToList()
        };

        return await CreateSaleInvoiceAsync(invoiceDraft);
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
            .Where(i => i.BusinessId == businessId && i.PartyId == partyId && i.BalanceDue > 0 && i.DocumentType == "TaxInvoice")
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
        if (digits.Length == 14 && digits.StartsWith("9191")) digits = digits.Substring(2);

        string billRef = string.IsNullOrWhiteSpace(invoiceNo) ? "" : $" for Bill *{invoiceNo}*";
        string msg = $"Namaste *{party.Name}*,\n\n" +
                     $"Friendly payment reminder from *{biz.Name}*{billRef}.\n" +
                     $"Pending Balance: *₹{dueAmount:N2}*\n" +
                     $"Pay via UPI ID: *{biz.UpiId}*\n\n" +
                     $"Thank you for your business!";

        string encoded = Uri.EscapeDataString(msg);
        string baseUrl = "https://wa.me" + "/";
        return string.IsNullOrEmpty(digits)
            ? $"{baseUrl}?text={encoded}"
            : $"{baseUrl}{digits}?text={encoded}";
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
