using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Udyog.Models;

public class Business
{
    public int Id { get; set; }
    [Required] public string Name { get; set; } = "My Retail Store";
    public string GSTIN { get; set; } = "29ABCDE1234F1Z5";
    [Required] public string StateCode { get; set; } = "29";
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string CityTownVillage { get; set; } = string.Empty;
    public string Country { get; set; } = "India";
    public string CoOwners { get; set; } = string.Empty;
    public string CustomIndustryName { get; set; } = string.Empty;

    public string UpiId { get; set; } = "store@upi";
    public string InvoicePrefix { get; set; } = "INV-";
    public int NextInvoiceNumber { get; set; } = 1;
    public string PlanName { get; set; } = "Free";
    public bool IsSuspended { get; set; } = false;
    public string? SuspensionReason { get; set; }

    // Super Admin Per-Business Feature Switches (Start / Stop Features)
    public bool AllowPosBilling { get; set; } = true;
    public bool AllowAiForecast { get; set; } = true;
    public bool AllowKhata { get; set; } = true;
    public bool AllowPurchases { get; set; } = true;

    // Per-Business UI & Industry Customization
    public string IndustryPreset { get; set; } = "Retail";
    public string BrandColor { get; set; } = "#0f62fe";
    public string SidebarStyle { get; set; } = "slate";
    public string DefaultColorMode { get; set; } = "light";

    // Owner-Controlled Invoice Header, Thermal Roll & Footer Settings
    public bool ShowGstinOnBill { get; set; } = true;
    public bool ShowPhoneOnBill { get; set; } = true;
    public bool ShowAddressOnBill { get; set; } = true;
    public bool ShowOwnersOnBill { get; set; } = false;
    public bool ShowUpiQrOnBill { get; set; } = true;
    public int ThermalWidthMm { get; set; } = 80;
    public string InvoiceFooterNote { get; set; } = "Thank you for your business! Goods once sold will not be taken back.";
}

public class AppUser
{
    public int Id { get; set; }
    [Required] public string FullName { get; set; } = string.Empty;
    [Required] public string Email { get; set; } = string.Empty;
    [Required] public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Owner";                // Owner | Cashier | Accountant | SuperAdmin
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int BusinessId { get; set; }
    public Business? Business { get; set; }
}

public class Party
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? GSTIN { get; set; }
    [Required] public string StateCode { get; set; } = "29";
    public string? Address { get; set; }
    public string? CityTownVillage { get; set; }
    public string? BankDetailsOrUpi { get; set; }
    public string PartyType { get; set; } = "Customer";        // Customer | Supplier
    [Column(TypeName = "decimal(18,2)")] public decimal OpeningBalance { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal CreditLimit { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal CurrentBalance { get; set; }
}

public class Item
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string? SkuBarcode { get; set; }
    public string HsnSac { get; set; } = "8471";
    public string Unit { get; set; } = "PCS";
    public string? BatchNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal SalePrice { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal PurchasePrice { get; set; }
    [Column(TypeName = "decimal(5,2)")] public decimal TaxRate { get; set; } = 18m;
    public bool IsTaxInclusive { get; set; } = false;
    [Column(TypeName = "decimal(18,2)")] public decimal StockQty { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal LowStockAlert { get; set; } = 5m;
}

public class Invoice
{
    public int Id { get; set; }
    public Guid ClientUuid { get; set; } = Guid.NewGuid();
    public int BusinessId { get; set; }
    public int PartyId { get; set; }
    public Party? Party { get; set; }
    public string DocumentType { get; set; } = "TaxInvoice";   // TaxInvoice | Estimate | CreditNote
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public string PlaceOfSupplyStateCode { get; set; } = "29";

    // Optional B2B Transport & E-Way Bill Details
    public string? VehicleNumber { get; set; }
    public string? TransporterName { get; set; }
    public string? EWayBillNumber { get; set; }

    [Column(TypeName = "decimal(18,2)")] public decimal SubTotal { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal ShippingCharges { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalCGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalSGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalIGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal GrandTotal { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AmountPaid { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal BalanceDue { get; set; }

    public List<InvoiceItem> Items { get; set; } = new();
}

public class InvoiceItem
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")] public decimal Qty { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal Rate { get; set; }
    [Column(TypeName = "decimal(5,2)")] public decimal DiscountPercent { get; set; }
    [Column(TypeName = "decimal(5,2)")] public decimal TaxRate { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TaxableValue { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal CGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal SGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal IGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal LineTotal { get; set; }
}

public class PurchaseInvoice
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public Business? Business { get; set; }

    public int PartyId { get; set; }
    public Party? Party { get; set; }

    public string SupplierBillNumber { get; set; } = string.Empty;
    public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;

    [Column(TypeName = "decimal(18,2)")] public decimal SubTotal { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalCGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalSGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalIGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal GrandTotal { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AmountPaid { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal BalanceDue { get; set; }

    public List<PurchaseItem> Items { get; set; } = new();
}

public class PurchaseItem
{
    public int Id { get; set; }
    public int PurchaseInvoiceId { get; set; }
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")] public decimal Qty { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal PurchaseRate { get; set; }
    [Column(TypeName = "decimal(5,2)")] public decimal TaxRate { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal CGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal SGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal IGST { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal LineTotal { get; set; }
}

public class KhataPayment
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public int PartyId { get; set; }
    public Party? Party { get; set; }

    [Column(TypeName = "decimal(18,2)")] public decimal Amount { get; set; }
    public string PaymentMode { get; set; } = "UPI";
    public string? ReferenceNote { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}

public class BusinessExpense
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    [Required] public string Category { get; set; } = "General";
    [Required] public string Title { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")] public decimal Amount { get; set; }
    public string PaymentMode { get; set; } = "Cash";
    public string? Notes { get; set; }
    public DateTime ExpenseDate { get; set; } = DateTime.UtcNow;
}

public class AiModelMetadata
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string EngineType { get; set; } = "MLNET";
    public string SourceType { get; set; } = "BillingDB";
    public byte[] ModelBytes { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; }
}

public class PasswordResetRequest
{
    public int Id { get; set; }
    [Required] public string Email { get; set; } = string.Empty;
    public string Reason { get; set; } = "Forgot password";
    public string Status { get; set; } = "Pending";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}

public class PlatformSetting
{
    public int Id { get; set; }
    public string WelcomeTitle { get; set; } = "Welcome to Udyog Workspace";
    public string WelcomeSubtitle { get; set; } = "Your billing and AI workspace is ready.";
    public string LogoutMessage { get; set; } = "Namaste! You have signed out safely.";
    public string PlatformUpiId { get; set; } = "udyog-saas@upi";
    public string PayeeBusinessName { get; set; } = "Udyog Business Suite";
    public decimal ProMonthlyPrice { get; set; } = 499m;
    public decimal EnterpriseMonthlyPrice { get; set; } = 1499m;
    public string? BankAccountDetails { get; set; }
    public string? CustomQrBase64 { get; set; }

    // Payment Gateway Toggles & Keys (Managed by Super Admin)
    public bool EnableUpiQr { get; set; } = true;
    public bool EnableBankTransfer { get; set; } = true;
    public bool EnableRazorpay { get; set; } = false;
    public string? RazorpayKeyId { get; set; }
    public string? RazorpayKeySecret { get; set; }
    public string CheckoutInstructions { get; set; } = "Scan the UPI QR code using GPay, PhonePe, Paytm, or BHIM and enter your 12-digit UTR number.";
}

public class PlanUpgradeRequest
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public Business? Business { get; set; }
    [Required] public string RequestedPlan { get; set; } = "Pro";
    public decimal AmountPaid { get; set; }
    [Required] public string UtrReference { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}

public class PaymentMethodOption
{
    public int Id { get; set; }
    public int DisplayOrder { get; set; } = 1;
    [Required] public string OptionName { get; set; } = string.Empty;
    public string MethodType { get; set; } = "UPI";           // UPI | Bank | Razorpay | Custom
    public string Scope { get; set; } = "All";                // All | Upgrades | Invoices
    public string AccountDetails { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")] public decimal PriceOverride { get; set; } = 0m;
    public bool IsEnabled { get; set; } = true;
}
