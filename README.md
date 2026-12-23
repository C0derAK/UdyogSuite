# Udyog Business Suite v2.0 — Indian GST Billing ERP, Dual-Engine AI Forecasting & Offline Mobile POS

**Udyog** is a multi-tenant, cloud-ready ERP and Point-of-Sale (POS) platform built for Indian retail stores, pharmacies, electronics dealers, and wholesale distributors. It combines compliant GST invoicing, dynamic UPI QR & WhatsApp payment reminders, supplier stock-in with Input Tax Credit (ITC), dual-engine AI sales forecasting (**ML.NET** + **Python ONNX**), role-based staff controls, and an offline-first **Flutter** Android companion app.

---

## Key Capabilities (v2.0.0)

### 1. GST Invoicing, Barcode Scanning & UPI Compliance
* **Automated GST Engine:** Calculates intra-state (**CGST + SGST**) and inter-state (**IGST**) taxes automatically across all **36 Indian States & Union Territories**.
* **USB & Mobile Camera Barcode Scanning:** Scan product EAN/SKU barcodes at the web counter via USB/Bluetooth scanners or directly with the Android phone camera (`mobile_scanner`).
* **Dynamic UPI QR & WhatsApp Sharing:** Embeds instant scan-to-pay UPI QR codes on every bill and sends one-click formatted invoices via **WhatsApp**.
* **Dual Receipt Printing & GSTR-1 Export:** Supports both **A4 Tax Invoices** and **80mm Thermal POS Receipts**, plus one-click monthly **GSTR-1 `.xlsx`** exports.

### 2. Customer Khata Ledger & Supplier Stock-In (`GSTR-2B`)
* **Customer Khata & Collections (`/Parties/Ledger`):** Track pending customer credit balances, record partial Cash/UPI/Bank settlements, edit party details inline, and send one-click **WhatsApp UPI Payment Reminders**.
* **Purchase Bills & Vendor Stock-In (`/Purchases/Create`):** Record supplier purchase invoices to replenish inventory automatically, track vendor payables, and log Input GST (ITC).

### 3. Dual-Engine AI Sales Forecasting Studio
* **Live Billing Auto-Training (C# ML.NET):** Trains regression models directly on a business's live SQL invoice history with zero external setup.
* **Dataset Training (`.csv` / `.xlsx`):** Upload historical sales spreadsheets to generate custom demand forecasts.
* **Plug-and-Play Python `.onnx` Models:** Export normalized 4-feature datasets (`DayIndex`, `DayOfWeek`, `Month`, `Prev7DayAvg`), train custom `scikit-learn` models locally, and upload `.onnx` binaries directly into SQL storage for native C# inference.
* **Multi-Format Reports:** Export 7-, 14-, or 30-day revenue projections to **CSV**, **Excel (`.xlsx`)**, or **PDF**.

### 4. 3-Tab Offline-First Flutter Android App (`udyog_mobile`)
* **Executive Dashboard Tab:** View live total revenue, GST collected, pending Khata receivables, low-stock alerts, and recent bills.
* **Barcode POS & Checkout Tab:** Customer selector, item search, phone-camera barcode scanner, quantity editor, split Khata payment checkout, and offline **SQLite** auto-sync.
* **Mobile AI Forecast Tab:** Interactive 7-day sales projection chart (`fl_chart`) and daily revenue breakdown.

### 5. Multi-Tenant, Staff RBAC & Super Admin Governance
* **Staff / Cashier Sub-Accounts (RBAC):** Business owners can create **Cashier** (POS & Khata counter access only) and **Accountant** accounts and enable/disable staff logins anytime.
* **Strict Tenant Isolation & Industry Presets:** Scopes all parties, items, invoices, and AI models per `BusinessId` with custom brand colors, light/dark themes, and industry terminology (*Retail*, *Wholesale*, *Electronics*, *Pharma*).
* **Super Admin Console:** Manage tenant subscription plans (*Free*, *Pro*, *Enterprise*), suspend/activate accounts, monitor SQL AI model storage, customize login/logout greeting modals, and fulfill password reset tickets.

---

## Technology Stack

| Layer | Technologies |
| :--- | :--- |
| **Web & REST API** | ASP.NET Core 8 Razor Pages, Web API, Cookie + JWT Dual Authentication, Role-Based Access Control (RBAC) |
| **Database & ORM** | Entity Framework Core 8 (**SQLite** for local dev, **SQL Server** & **PostgreSQL** for production) |
| **AI / Machine Learning** | `Microsoft.ML` (FastTree), `Microsoft.ML.OnnxRuntime`, Python `scikit-learn` + `skl2onnx` |
| **Mobile Client** | Flutter, Dart, Material UI, `sqflite` offline storage, `fl_chart`, `mobile_scanner` |
| **Documents & Reporting** | `QRCoder`, `ClosedXML` (Excel), `QuestPDF` |
| **CI/CD** | GitHub Actions automated Android APK build & release pipeline |

---

## Repository Structure

```text
UdyogSuite/
├── Udyog.Web/                  # ASP.NET Core 8 Web App & Mobile REST API
│   ├── Controllers/            # JWT Auth & Offline Sync/Dashboard/Forecast APIs
│   ├── Data/                   # EF Core DbContext & Multi-Tenant Seeder
│   ├── Models/                 # Domain Entities (Sales, Purchases, Khata, AI) & DTOs
│   ├── Pages/                  # Razor Pages (Dashboard, POS, Khata, Purchases, AI Studio, Settings, Admin)
│   └── Services/               # Billing, Khata, WhatsApp, Theme, ONNX/ML.NET & Export Services
├── udyog_mobile/               # Flutter Android Offline POS, Barcode Scanner & Forecast Client
├── python_ml/                  # Python scikit-learn -> ONNX training script
└── .github/workflows/          # Automated Android APK CI/CD & GitHub Release workflow
```

---

## Getting Started

### 1. Run the Web & API Backend Locally
```bash
cd Udyog.Web
dotnet restore
dotnet run
```
* Open the local URL shown in the terminal (`http://localhost:5120`).
* Register a new business workspace directly from the sign-in page (or sign in with your configured admin account).

### 2. Train a Custom Python `.onnx` Model
```bash
cd python_ml
pip install pandas scikit-learn skl2onnx onnxruntime
python train_python_to_udyog.py
```
Upload the generated `udyog_custom_rf.onnx` file under **AI Sales Forecast → Upload AI Model** in the web app.

### 3. Download or Build the Android App
* **Pre-built APK:** Download `app-release.apk` from the **Releases** or **Actions** tab of this repository.
* **Build Locally:**
  ```bash
  cd udyog_mobile
  flutter pub get
  flutter build apk --release
  ```

---

## License
Proprietary / All Rights Reserved — **Udyog Business Suite**.
