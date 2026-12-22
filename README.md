# Udyog Business Suite
### Indian GST Billing ERP | AI-Powered Sales Forecasting | Offline-First Mobile POS

<p align="center">
  <strong>A Smart, AI-Driven Business Management Platform for Indian Retailers, Pharmacies, Electronics Dealers, and Wholesale Distributors.</strong>
</p>

---

## Overview

**Udyog Business Suite** is a multi-tenant, cloud-ready Enterprise Resource Planning (ERP) and Point-of-Sale (POS) platform designed to simplify business operations for Indian businesses.

The platform combines automated GST billing, dynamic UPI QR payments, inventory and party management, dual-engine AI sales forecasting, and an offline-first Flutter mobile application.

Its hybrid machine learning architecture integrates **C# ML.NET** and **Python-based ONNX models**, enabling businesses to generate sales predictions using live invoice history or custom historical datasets.

Udyog aims to provide businesses with a unified solution for billing, reporting, business intelligence, and mobile operations.

## Key Features

### 1. GST Billing & POS Management
- Automated GST calculations supporting all 36 Indian States and Union Territories.
- Automatic CGST + SGST for intra-state transactions.
- Automatic IGST for inter-state transactions.
- Dynamic UPI QR code generation for invoice payments.
- Professional A4 GST tax invoice generation.
- 80mm thermal POS receipt printing.
- GSTR-1-ready Excel export.
- Customer, supplier, product, and invoice management.

### 2. AI-Powered Sales Forecasting Studio

Udyog provides two independent machine learning engines.

**Engine 1: ML.NET Live Billing Intelligence**
- Uses historical sales transactions stored in the business database.
- Trains regression models directly from invoice history.
- Implements Microsoft's ML.NET FastTree algorithm.
- Generates 7-day, 14-day, and 30-day sales projections.
- Eliminates the need for external model-training infrastructure.

**Engine 2: Python ONNX Model Integration**
- Supports historical sales dataset uploads in CSV and XLSX formats.
- Enables custom machine learning model training using Python and scikit-learn.
- Converts trained models into ONNX format using skl2onnx.
- Stores uploaded ONNX model binaries in SQL database storage.
- Executes model inference natively within the C# application using ONNX Runtime.

**Forecasting Features**
- DayIndex
- DayOfWeek
- Month
- Prev7DayAvg
- Forecast visualization and reporting.
- CSV, Excel, and PDF report exports.

### 3. Offline-First Flutter Mobile POS

The companion Android application enables business owners and counter operators to continue billing even without an internet connection.

- Local invoice storage using SQLite.
- Automatic synchronization with the cloud REST API.
- Offline-first billing workflow.
- Live sales forecast visualization.
- Dynamic business branding and theme synchronization.
- Industry-specific terminology and configurations.
- Responsive Material UI.

### 4. Multi-Tenant Business Management

- Secure business-level data isolation using BusinessId.
- Individual business accounts and configurations.
- Tenant-specific products, parties, invoices, and AI models.
- Industry presets for Retail, Pharmacy, Wholesale, and Electronics.
- Custom branding and accent colors.
- Light and dark theme preferences.

### 5. Super Admin Dashboard

Centralized administrative management for the entire platform.

- Manage registered businesses and tenants.
- Assign Free, Pro, and Enterprise subscription plans.
- Activate or suspend business accounts.
- Monitor AI model storage.
- Manage password reset requests.
- Customize login and logout greeting messages.
- Manage platform-level configurations.

### 6. Reporting & Business Intelligence

- Sales performance reports.
- Historical invoice analysis.
- AI-powered sales projections.
- GSTR-1-ready spreadsheet exports.
- PDF sales forecast reports.
- CSV and Excel data exports.

---

## Technology Stack

| Category | Technologies |
|---|---|
| Backend | C#, ASP.NET Core 8 |
| Web Framework | Razor Pages, ASP.NET Core Web API |
| Authentication | Cookie Authentication, JWT |
| ORM | Entity Framework Core 8 |
| Databases | SQLite, SQL Server, PostgreSQL |
| Machine Learning | ML.NET, FastTree |
| AI Model Runtime | ONNX Runtime |
| Python ML | Python, scikit-learn, skl2onnx |
| Mobile Development | Flutter, Dart |
| Mobile Database | SQLite, sqflite |
| Mobile UI | Material UI, fl_chart |
| QR Payments | QRCoder, UPI |
| Excel Reporting | ClosedXML |
| PDF Generation | QuestPDF |
| Version Control | Git, GitHub |
| CI/CD | GitHub Actions |

---

## System Architecture

```text
                 UDYOG BUSINESS SUITE
                          |
          +---------------+---------------+
          |                               |
      Web Application               Flutter Mobile
      ASP.NET Core 8                Android / iOS
          |                               |
          |                         Local SQLite
          |                               |
          +---------------+---------------+
                          |
                     REST API
                          |
                 Authentication Layer
                    Cookie / JWT
                          |
                 Business Services
                          |
          +---------------+---------------+
          |               |               |
       Billing         Inventory       Reporting
          |               |               |
          +---------------+---------------+
                          |
                  AI Forecasting Studio
                          |
               +----------+----------+
               |                     |
             ML.NET                Python
            FastTree             scikit-learn
               |                     |
          Live SQL Data          ONNX Export
               |                     |
               |                ONNX Runtime
               |                     |
               +----------+----------+
                          |
                    Database Layer
                          |
                SQLite / SQL Server /
                    PostgreSQL
```

---

## Repository Structure

```text
UdyogSuite/
│
├── Udyog.Web/
│   ├── Controllers/
│   │   ├── Authentication/
│   │   ├── Sync/
│   │   └── Forecast/
│   │
│   ├── Data/
│   │   ├── ApplicationDbContext.cs
│   │   └── Seeders/
│   │
│   ├── Models/
│   │   ├── Entities/
│   │   ├── DTOs/
│   │   └── Forecast/
│   │
│   ├── Pages/
│   │   ├── Dashboard/
│   │   ├── Billing/
│   │   ├── Inventory/
│   │   ├── Parties/
│   │   ├── AIStudio/
│   │   ├── Reports/
│   │   ├── Settings/
│   │   └── Admin/
│   │
│   ├── Services/
│   │   ├── Billing/
│   │   ├── GST/
│   │   ├── Forecasting/
│   │   ├── Export/
│   │   └── Theme/
│   │
│   ├── wwwroot/
│   ├── appsettings.json
│   └── Program.cs
│
├── udyog_mobile/
│   ├── lib/
│   │   ├── models/
│   │   ├── screens/
│   │   ├── services/
│   │   ├── database/
│   │   ├── providers/
│   │   └── widgets/
│   ├── assets/
│   ├── android/
│   └── pubspec.yaml
│
├── python_ml/
│   ├── train_model.py
│   ├── preprocessing.py
│   ├── requirements.txt
│   └── README.md
│
└── .github/
    └── workflows/
        └── android-build.yml
```

---

## Installation & Setup

### Prerequisites

Install the following development tools:

- .NET 8 SDK
- Visual Studio 2022 or Visual Studio Code
- SQL Server / SQLite / PostgreSQL
- Python 3.10+
- Flutter SDK
- Android Studio
- Git

### 1. Clone the Repository

```bash
git clone https://github.com/your-username/UdyogSuite.git
cd UdyogSuite
```

### 2. Configure the Backend

Navigate to the web application:

```bash
cd Udyog.Web
```

Restore dependencies:

```bash
dotnet restore
```

Configure your database connection in `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=udyog.db"
  }
}
```

Configure authentication secrets and other environment-specific settings using secure configuration or environment variables.

Apply database migrations if migrations are configured:

```bash
dotnet ef database update
```

Run the application:

```bash
dotnet run
```

### 3. Configure Python ML Environment

Navigate to the Python ML directory:

```bash
cd python_ml
```

Create a virtual environment:

```bash
python -m venv venv
```

Activate it on Windows:

```bash
venv\Scripts\activate
```

Install dependencies:

```bash
pip install -r requirements.txt
```

### 4. Configure Flutter Mobile Application

Navigate to the mobile application:

```bash
cd udyog_mobile
```

Install Flutter dependencies:

```bash
flutter pub get
```

Check the Flutter environment:

```bash
flutter doctor
```

Run the application:

```bash
flutter run
```

For an Android release APK:

```bash
flutter build apk --release
```

---

## AI Forecasting Workflow

### ML.NET Workflow

1. Collect historical invoice and sales information.
2. Retrieve business-specific sales records.
3. Prepare and transform training data.
4. Train a FastTree regression model.
5. Generate future sales predictions.
6. Display forecast results in the AI Studio.
7. Export forecast reports.

### Python ONNX Workflow

1. Upload a historical sales dataset.
2. Clean and preprocess the dataset.
3. Extract the four forecasting features:
   - DayIndex
   - DayOfWeek
   - Month
   - Prev7DayAvg
4. Train a custom scikit-learn regression model.
5. Convert the trained model into ONNX format.
6. Upload the ONNX model into Udyog.
7. Store the model binary in the database.
8. Load the model using ONNX Runtime.
9. Generate sales predictions through the C# application.

---

## Offline Synchronization Workflow

```text
       Flutter POS Application
                 |
          Create Invoice
                 |
          Check Internet
                 |
          +------+------+
          |             |
        Online         Offline
          |             |
       REST API      Local SQLite
          |             |
       Database     Pending Sync
          |             |
          |        Connectivity
          |          Restored
          |             |
          +------<------+
                 |
           Sync API
                 |
         Cloud Database
                 |
         Sync Confirmation
```

The mobile application is designed to preserve locally created invoices and synchronize pending transactions when connectivity returns. Production synchronization should include duplicate prevention, transaction identifiers, retry handling, and conflict resolution.

---

## Security & Data Protection

- Tenant-level data isolation.
- Cookie and JWT-based authentication.
- Secure API authorization.
- Protected administrative operations.
- Business-specific AI model access.
- Environment-based secret configuration.
- Offline synchronization safeguards.

**Important:** Production deployment should enforce tenant authorization on every data access path, validate GST and invoice data, and use secure payment verification rather than treating QR generation as payment confirmation.

---

## Future Enhancements

- Integration with GST portal APIs and e-invoicing workflows.
- Automated inventory demand prediction.
- Barcode and QR-based product scanning.
- Advanced supplier and purchase management.
- Role-based employee access control.
- Multi-branch business management.
- Real-time sales analytics.
- Automated low-stock notifications.
- Payment gateway integration.
- Cloud backup and disaster recovery.
- Advanced AI-driven business recommendations.

---

## Target Industries

| Industry | Business Applications |
|---|---|
| Retail | POS billing, inventory, sales tracking |
| Pharmacy | Medicine billing, stock management |
| Electronics | Product billing, warranty records |
| Wholesale | Bulk invoicing, party management |
| Distribution | Sales reporting, demand forecasting |

---

## Contributing

Contributions, feature suggestions, and bug reports are welcome.

1. Fork the repository.
2. Create a feature branch.
3. Implement your changes.
4. Test your implementation.
5. Submit a Pull Request.

---

## License

This project is currently under development. Licensing and distribution terms will be defined by the repository owner.

---

## Project Information

**Project Name:** Udyog Business Suite

**Project Type:** Multi-Tenant ERP & POS Platform

**Primary Backend:** ASP.NET Core 8 / C#

**AI Technologies:** ML.NET, Python, ONNX Runtime

**Mobile Platform:** Flutter

**Database:** SQLite, SQL Server, PostgreSQL

**Target Market:** Indian Retail and Wholesale Businesses

---

<p align="center">
  <strong>Udyog Business Suite</strong><br>
  Empowering Indian Businesses with Smart Billing, AI & Digital Operations.
</p>
