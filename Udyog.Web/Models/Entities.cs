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
    public string UpiId { get; set; } = "store@upi";
    public string InvoicePrefix { get; set; } = "INV-";
    public int NextInvoiceNumber { get; set; } = 1;
    public string PlanName { get; set; } = "Free";
    public bool IsSuspended { get; set; } = false;

    // Per-Business UI & Industry Customization
    public string IndustryPreset { get; set; } = "Retail";     // Retail | Wholesale | Electronics | Pharma
    public string BrandColor { get; set; } = "#0f62fe";        // Hex primary accent
    public string SidebarStyle { get; set; } = "slate";        // slate | navy | emerald | royal
    public string DefaultColorMode { get; set; } = "light";    // light | dark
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
    public string? GSTIN { get; set; }
    [Required] public string StateCode { get; set; } = "29";
    public string PartyType { get; set; } = "Customer";        // Customer | Supplier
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
    public Guid ClientUuid { get; set; } = Guid.NewGuid();     // Idempotency key for offline mobile sync
    public int BusinessId { get; set; }
    public int PartyId { get; set; }
    public Party? Party { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public string PlaceOfSupplyStateCode { get; set; } = "29";

    [Column(TypeName = "decimal(18,2)")] public decimal SubTotal { get; set; }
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
    public string PaymentMode { get; set; } = "UPI";           // Cash | UPI | Bank Transfer
    public string? ReferenceNote { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}

public class AiModelMetadata
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string EngineType { get; set; } = "MLNET";          // MLNET (.zip) | ONNX (.onnx)
    public string SourceType { get; set; } = "BillingDB";      // BillingDB | UploadedCSV | UploadedModel
    public byte[] ModelBytes { get; set; } = Array.Empty<byte>(); // Persisted directly in SQL / PostgreSQL
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; }
}

public class PasswordResetRequest
{
    public int Id { get; set; }
    [Required] public string Email { get; set; } = string.Empty;
    public string Reason { get; set; } = "Forgot password";
    public string Status { get; set; } = "Pending";            // Pending | Completed
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}

public class PlatformSetting
{
    public int Id { get; set; }
    public string WelcomeTitle { get; set; } = "Welcome to Udyog Workspace";
    public string WelcomeSubtitle { get; set; } = "Your billing and AI workspace is ready.";
    public string LogoutMessage { get; set; } = "Namaste! You have signed out safely.";
}
