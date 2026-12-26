import 'package:fl_chart/fl_chart.dart';
import 'package:flutter/material.dart';
import 'package:mobile_scanner/mobile_scanner.dart';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import 'package:printing/printing.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:uuid/uuid.dart';
import '../services/sync_forecast_service.dart';
import '../theme/udyog_theme_controller.dart';

class UdyogHomeScreen extends StatefulWidget {
  final SyncForecastService service;
  final UdyogThemeController themeCtrl;
  final VoidCallback onLogout;

  const UdyogHomeScreen({
    super.key,
    required this.service,
    required this.themeCtrl,
    required this.onLogout,
  });

  @override
  State<UdyogHomeScreen> createState() => _UdyogHomeScreenState();
}

class _UdyogHomeScreenState extends State<UdyogHomeScreen> {
  int _tabIndex = 0;
  bool _loading = true;
  String _searchQuery = '';
  String _docType = 'TaxInvoice';

  Map<String, dynamic>? _dashboard;
  List<Map<String, dynamic>> _parties = [];
  int? _selectedPartyId;

  List<Map<String, dynamic>> _catalog = [];
  final List<Map<String, dynamic>> _cart = [];
  Map<String, dynamic>? _forecast;

  @override
  void initState() {
    super.initState();
    _initData();
  }

  Future<void> _initData() async {
    setState(() => _loading = true);
    await widget.themeCtrl.syncFromServer(widget.service.api);

    final dash = await widget.service.fetchDashboard();
    final parties = await widget.service.fetchParties();
    final items = await widget.service.fetchCatalog();

    Map<String, dynamic>? fc;
    try {
      fc = await widget.service.fetchAiForecast(days: 7);
    } catch (_) {}

    if (mounted) {
      setState(() {
        _dashboard = dash;
        _parties = parties;
        if (_parties.isNotEmpty && _selectedPartyId == null) {
          _selectedPartyId = _parties.first['id'] as int;
        }
        _catalog = items;
        _forecast = fc;
        _loading = false;
      });
    }
  }

  double get _cartTotal => _cart.fold(0, (sum, item) {
    final base = (item['salePrice'] as num).toDouble() * (item['qty'] as int);
    return sum + base * (1 + (item['taxRate'] as num).toDouble() / 100);
  });

  int get _totalCartUnits => _cart.fold(0, (sum, item) => sum + (item['qty'] as int));

  List<Map<String, dynamic>> get _filteredCatalog {
    if (_searchQuery.trim().isEmpty) return _catalog;
    final q = _searchQuery.toLowerCase();
    return _catalog.where((item) {
      final name = (item['name'] ?? '').toString().toLowerCase();
      final hsn = (item['hsnSac'] ?? item['hsnCode'] ?? '').toString().toLowerCase();
      final sku = (item['skuBarcode'] ?? '').toString().toLowerCase();
      return name.contains(q) || hsn.contains(q) || sku.contains(q);
    }).toList();
  }

  void _showStockLimitWarning(Map<String, dynamic> item) {
    final available = ((item['stockQty'] ?? 0) as num).toDouble();
    final unit = (item['unit'] ?? 'PCS').toString();
    final name = (item['name'] ?? 'Item').toString();
    if (!mounted) return;
    ScaffoldMessenger.of(context).hideCurrentSnackBar();
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        backgroundColor: Colors.red.shade700,
        content: Text(
          available <= 0
              ? "'$name' is out of stock (0 $unit available)."
              : "Insufficient stock for '$name'. Only ${available.toStringAsFixed(available % 1 == 0 ? 0 : 2)} $unit available.",
        ),
      ),
    );
  }

  bool _canSetCartQty(Map<String, dynamic> item, int targetQty) {
    if (_docType != 'TaxInvoice') return true;
    final available = ((item['stockQty'] ?? 0) as num).toDouble();
    if (targetQty > available) {
      _showStockLimitWarning(item);
      return false;
    }
    return true;
  }

  bool _addToCart(Map<String, dynamic> item) {
    final i = _cart.indexWhere((c) => c['id'] == item['id']);
    final nextQty = i >= 0 ? (_cart[i]['qty'] as int) + 1 : 1;
    if (!_canSetCartQty(item, nextQty)) return false;

    setState(() {
      if (i >= 0) {
        _cart[i]['qty'] = nextQty;
      } else {
        _cart.add({...item, 'qty': 1});
      }
    });
    return true;
  }

  void _updateCartQty(int index, int delta) {
    final next = (_cart[index]['qty'] as int) + delta;
    if (next > 0 && delta > 0 && !_canSetCartQty(_cart[index], next)) {
      return;
    }
    setState(() {
      if (next <= 0) {
        _cart.removeAt(index);
      } else {
        _cart[index]['qty'] = next;
      }
    });
  }

  void _openCameraBarcodeScanner() {
    bool handled = false;
    showModalBottomSheet(
      context: context,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => SizedBox(
        height: 320,
        child: Column(
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 12, 8, 4),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text('Scan Product Barcode / SKU', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                  IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                ],
              ),
            ),
            Expanded(
              child: ClipRRect(
                borderRadius: const BorderRadius.vertical(bottom: Radius.circular(16)),
                child: MobileScanner(
                  onDetect: (capture) {
                    if (handled) return;
                    final raw = capture.barcodes.firstOrNull?.rawValue?.trim();
                    if (raw == null || raw.isEmpty) return;
                    handled = true;
                    Navigator.pop(ctx);

                    final code = raw.toLowerCase();
                    final match = _catalog.where((it) =>
                        (it['skuBarcode'] ?? '').toString().toLowerCase() == code ||
                        (it['hsnSac'] ?? it['hsnCode'] ?? '').toString().toLowerCase() == code ||
                        (it['name'] ?? '').toString().toLowerCase().contains(code)).firstOrNull;

                    if (match != null) {
                      final added = _addToCart(match);
                      if (added && mounted) {
                        ScaffoldMessenger.of(context).showSnackBar(
                          SnackBar(content: Text('Added "${match['name']}" to cart!')),
                        );
                      }
                    } else if (mounted) {
                      ScaffoldMessenger.of(context).showSnackBar(
                        SnackBar(content: Text('No item matched barcode: $raw')),
                      );
                    }
                  },
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Future<void> _printBillPdf({
    required String partyName,
    required String docNumber,
    required String dateStr,
    required double grandTotal,
    required double balanceDue,
    required List<Map<String, dynamic>> lines,
    bool isThermal80mm = true,
  }) async {
    final doc = pw.Document();
    final upi = (_dashboard?['upiId'] ?? '').toString();
    final pageFormat = isThermal80mm ? PdfPageFormat.roll80 : PdfPageFormat.a4;

    doc.addPage(
      pw.Page(
        pageFormat: pageFormat,
        margin: const pw.EdgeInsets.all(10),
        build: (pw.Context context) {
          return pw.Column(
            crossAxisAlignment: pw.CrossAxisAlignment.start,
            children: [
              pw.Center(
                child: pw.Text(
                  widget.themeCtrl.businessName,
                  style: pw.TextStyle(fontSize: isThermal80mm ? 13 : 18, fontWeight: pw.FontWeight.bold),
                ),
              ),
              pw.SizedBox(height: 4),
              pw.Center(child: pw.Text('GST INVOICE: $docNumber', style: const pw.TextStyle(fontSize: 10))),
              pw.Center(child: pw.Text('Date: $dateStr', style: const pw.TextStyle(fontSize: 9))),
              pw.Divider(),
              pw.Text('Billed To: $partyName', style: pw.TextStyle(fontSize: 10, fontWeight: pw.FontWeight.bold)),
              pw.SizedBox(height: 6),
              pw.TableHelper.fromTextArray(
                headerStyle: pw.TextStyle(fontSize: 8, fontWeight: pw.FontWeight.bold),
                cellStyle: const pw.TextStyle(fontSize: 8),
                headers: ['Item', 'Qty', 'Total'],
                data: lines.map((l) {
                  final name = (l['itemName'] ?? l['name'] ?? '').toString();
                  final qty = (l['qty'] ?? 1).toString();
                  final amt = ((l['lineTotal'] ?? l['salePrice'] ?? 0) as num).toStringAsFixed(2);
                  return [name, qty, 'Rs.$amt'];
                }).toList(),
              ),
              pw.Divider(),
              pw.Align(
                alignment: pw.Alignment.centerRight,
                child: pw.Column(
                  crossAxisAlignment: pw.CrossAxisAlignment.end,
                  children: [
                    pw.Text('Grand Total: Rs.${grandTotal.toStringAsFixed(2)}',
                        style: pw.TextStyle(fontSize: 11, fontWeight: pw.FontWeight.bold)),
                    pw.Text('Balance Due: Rs.${balanceDue.toStringAsFixed(2)}',
                        style: const pw.TextStyle(fontSize: 9)),
                  ],
                ),
              ),
              if (upi.isNotEmpty) ...[
                pw.SizedBox(height: 8),
                pw.Center(
                  child: pw.BarcodeWidget(
                    barcode: pw.Barcode.qrCode(),
                    data: 'upi://pay?pa=$upi&pn=${Uri.encodeComponent(widget.themeCtrl.businessName)}&am=${(balanceDue > 0 ? balanceDue : grandTotal).toStringAsFixed(2)}&cu=INR',
                    width: 75,
                    height: 75,
                  ),
                ),
                pw.SizedBox(height: 3),
                pw.Center(child: pw.Text('Scan to Pay: $upi', style: const pw.TextStyle(fontSize: 8))),
              ],
            ],
          );
        },
      ),
    );

    await Printing.layoutPdf(onLayout: (PdfPageFormat format) async => doc.save());
  }

  void _openLogExpenseSheet() {
    final titleCtrl = TextEditingController();
    final amountCtrl = TextEditingController();
    String category = 'Feed & Seed';
    String mode = 'Cash';

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) => Padding(
          padding: EdgeInsets.only(
            left: 16,
            right: 16,
            top: 16,
            bottom: MediaQuery.of(ctx).viewInsets.bottom + 16,
          ),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Text('💸 Log Business / Farm Expense', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
              const SizedBox(height: 12),
              DropdownButtonFormField<String>(
                initialValue: category,
                decoration: const InputDecoration(labelText: 'Category', border: OutlineInputBorder()),
                items: const [
                  DropdownMenuItem(value: 'Feed & Seed', child: Text('Feed, Seed & Farm Inputs')),
                  DropdownMenuItem(value: 'Fuel & Transport', child: Text('Fuel, Diesel & Transport')),
                  DropdownMenuItem(value: 'Electricity', child: Text('Electricity & Water')),
                  DropdownMenuItem(value: 'Salary', child: Text('Staff & Worker Salary')),
                  DropdownMenuItem(value: 'Rent', child: Text('Shop / Farm Rent')),
                  DropdownMenuItem(value: 'General', child: Text('General Expense')),
                ],
                onChanged: (v) => setModalState(() => category = v ?? 'General'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: titleCtrl,
                decoration: const InputDecoration(labelText: 'Description / Title', border: OutlineInputBorder()),
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: TextField(
                      controller: amountCtrl,
                      keyboardType: const TextInputType.numberWithOptions(decimal: true),
                      decoration: const InputDecoration(labelText: 'Amount (\u20B9)', border: OutlineInputBorder()),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: DropdownButtonFormField<String>(
                      initialValue: mode,
                      decoration: const InputDecoration(labelText: 'Mode', border: OutlineInputBorder()),
                      items: const [
                        DropdownMenuItem(value: 'Cash', child: Text('Cash')),
                        DropdownMenuItem(value: 'UPI', child: Text('UPI')),
                        DropdownMenuItem(value: 'Bank Transfer', child: Text('Bank')),
                      ],
                      onChanged: (v) => setModalState(() => mode = v ?? 'Cash'),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 14),
              FilledButton(
                onPressed: () async {
                  final amt = double.tryParse(amountCtrl.text) ?? 0;
                  if (titleCtrl.text.trim().isEmpty || amt <= 0) return;
                  Navigator.pop(ctx);
                  final ok = await widget.service.addExpense(
                    category: category,
                    title: titleCtrl.text.trim(),
                    amount: amt,
                    paymentMode: mode,
                  );
                  if (ok) await _initData();
                },
                child: const Text('Save Expense'),
              ),
            ],
          ),
        ),
      ),
    );
  }

  void _openWhatsAppEditor({
    required String partyName,
    required String phone,
    required String docNumber,
    required double grandTotal,
    required double balanceDue,
    required List<Map<String, dynamic>> lines,
  }) {
    String digits = phone.replaceAll(RegExp(r'\D'), '');
    if (digits.length == 10) digits = '91$digits';
    if (digits.length == 14 && digits.startsWith('9191')) {
      digits = digits.substring(2);
    }
    final phoneCtrl = TextEditingController(text: digits);

    final buffer = StringBuffer()
      ..writeln('Namaste *$partyName*,')
      ..writeln()
      ..writeln('*INVOICE / DOC: $docNumber*')
      ..writeln('From: *${widget.themeCtrl.businessName}*')
      ..writeln()
      ..writeln('*Items:*');
    for (final l in lines) {
      buffer.writeln('• ${l['itemName'] ?? l['name']} x ${l['qty']} = \u20B9${((l['lineTotal'] ?? l['salePrice']) as num).toStringAsFixed(2)}');
    }
    buffer
      ..writeln()
      ..writeln('*Grand Total: \u20B9${grandTotal.toStringAsFixed(2)}*')
      ..writeln('*Balance Due: \u20B9${balanceDue.toStringAsFixed(2)}*');
    final upi = (_dashboard?['upiId'] ?? '').toString();
    if (upi.isNotEmpty) {
      buffer.writeln('Pay via UPI: *$upi*');
    }

    final msgCtrl = TextEditingController(text: buffer.toString());

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => Padding(
        padding: EdgeInsets.only(
          left: 16,
          right: 16,
          top: 16,
          bottom: MediaQuery.of(ctx).viewInsets.bottom + 16,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Text('💬 Share or Print Bill', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
            const SizedBox(height: 10),
            TextField(
              controller: phoneCtrl,
              keyboardType: TextInputType.phone,
              decoration: const InputDecoration(labelText: 'WhatsApp Number (with 91)', border: OutlineInputBorder()),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: msgCtrl,
              maxLines: 6,
              decoration: const InputDecoration(labelText: 'Customize Bill Message', border: OutlineInputBorder()),
            ),
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: () => _printBillPdf(
                      partyName: partyName,
                      docNumber: docNumber,
                      dateStr: DateTime.now().toString().substring(0, 10),
                      grandTotal: grandTotal,
                      balanceDue: balanceDue,
                      lines: lines,
                      isThermal80mm: true,
                    ),
                    icon: const Icon(Icons.print),
                    label: const Text('Print PDF'),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: FilledButton.icon(
                    onPressed: () async {
                      String cleanPhone = phoneCtrl.text.replaceAll(RegExp(r'\D'), '');
                      if (cleanPhone.length == 10) cleanPhone = '91$cleanPhone';
                      if (cleanPhone.length == 14 && cleanPhone.startsWith('9191')) {
                        cleanPhone = cleanPhone.substring(2);
                      }
                      final uri = Uri.https(
                        'wa.me',
                        cleanPhone.isNotEmpty ? '/$cleanPhone' : '/',
                        {'text': msgCtrl.text},
                      );
                      await launchUrl(uri, mode: LaunchMode.externalApplication);
                    },
                    icon: const Icon(Icons.send),
                    label: const Text('WhatsApp'),
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
  void _openCheckoutSheet() {
    if (_cart.isEmpty) return;
    final paidCtrl = TextEditingController(text: _cartTotal.toStringAsFixed(2));

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) => Padding(
          padding: EdgeInsets.only(
            left: 16,
            right: 16,
            top: 16,
            bottom: MediaQuery.of(ctx).viewInsets.bottom + 16,
          ),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text('Review Cart & Checkout', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                  IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                ],
              ),
              DropdownButtonFormField<String>(
                initialValue: _docType,
                decoration: const InputDecoration(labelText: 'Document Type', border: OutlineInputBorder(), isDense: true),
                items: const [
                  DropdownMenuItem(value: 'TaxInvoice', child: Text('Tax Invoice (Deducts Stock)')),
                  DropdownMenuItem(value: 'Estimate', child: Text('Quotation / Estimate (No Stock)')),
                  DropdownMenuItem(value: 'CreditNote', child: Text('Credit Note / Sales Return')),
                ],
                onChanged: (v) {
                  setModalState(() => _docType = v ?? 'TaxInvoice');
                  setState(() {});
                },
              ),
              const SizedBox(height: 8),
              ConstrainedBox(
                constraints: const BoxConstraints(maxHeight: 200),
                child: ListView.builder(
                  shrinkWrap: true,
                  itemCount: _cart.length,
                  itemBuilder: (_, idx) {
                    final c = _cart[idx];
                    final available = ((c['stockQty'] ?? 0) as num).toDouble();
                    final qty = c['qty'] as int;
                    final atStockMax = _docType == 'TaxInvoice' && (qty + 1) > available;
                    final lineGross = (c['salePrice'] as num).toDouble() *
                        qty *
                        (1 + (c['taxRate'] as num).toDouble() / 100);
                    return ListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(c['name'] ?? '', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                      subtitle: Text('\u20B9${lineGross.toStringAsFixed(2)} (incl. ${c['taxRate']}% GST) • Stock: ${available.toStringAsFixed(available % 1 == 0 ? 0 : 2)} ${c['unit'] ?? 'PCS'}'),
                      trailing: Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          IconButton(
                            icon: const Icon(Icons.remove_circle_outline),
                            onPressed: () {
                              _updateCartQty(idx, -1);
                              setModalState(() {});
                              paidCtrl.text = _cartTotal.toStringAsFixed(2);
                              if (_cart.isEmpty) Navigator.pop(ctx);
                            },
                          ),
                          Text('$qty', style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                          IconButton(
                            icon: Icon(Icons.add_circle_outline, color: atStockMax ? Colors.grey : null),
                            onPressed: () {
                              _updateCartQty(idx, 1);
                              setModalState(() {});
                              paidCtrl.text = _cartTotal.toStringAsFixed(2);
                            },
                          ),
                        ],
                      ),
                    );
                  },
                ),
              ),
              if (_docType != 'Estimate') ...[
                const SizedBox(height: 8),
                TextField(
                  controller: paidCtrl,
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  decoration: const InputDecoration(
                    labelText: 'Amount Received (\u20B9) — Leave lower for Khata Due',
                    border: OutlineInputBorder(),
                  ),
                ),
              ],
              const SizedBox(height: 12),
              FilledButton.icon(
                onPressed: () async {
                  if (_docType == 'TaxInvoice') {
                    for (final c in _cart) {
                      final avail = ((c['stockQty'] ?? 0) as num).toDouble();
                      if ((c['qty'] as int) > avail) {
                        _showStockLimitWarning(c);
                        return;
                      }
                    }
                  }
                  Navigator.pop(ctx);
                  final paid = _docType == 'Estimate' ? 0.0 : (double.tryParse(paidCtrl.text) ?? _cartTotal);
                  await _saveBillOffline(amountPaid: paid);
                },
                icon: const Icon(Icons.check_circle),
                style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                label: Text('Generate & Sync (\u20B9${_cartTotal.toStringAsFixed(2)})'),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _saveBillOffline({required double amountPaid}) async {
    if (_cart.isEmpty) return;
    final snapshotItems = _cart.map((c) => {
      'itemName': c['name'],
      'qty': c['qty'],
      'lineTotal': (c['salePrice'] as num).toDouble() * (c['qty'] as int) * (1 + (c['taxRate'] as num).toDouble() / 100),
    }).toList();
    final total = _cartTotal;
    final due = _docType == 'Estimate' ? 0.0 : (total - amountPaid).clamp(0.0, total);
    final selectedParty = _parties.where((p) => p['id'] == _selectedPartyId).firstOrNull;

    await widget.service.saveInvoiceOffline({
      'clientUuid': const Uuid().v4(),
      'partyId': _selectedPartyId ?? 0,
      'documentType': _docType,
      'amountPaid': amountPaid,
      'items': _cart.map((c) => {
        'itemId': c['id'],
        'qty': c['qty'],
        'rate': c['salePrice'],
        'discountPercent': 0,
        'taxRate': c['taxRate'],
      }).toList(),
    });
    setState(() {
      _cart.clear();
      _docType = 'TaxInvoice';
    });
    await _initData();
    if (mounted) {
      _openWhatsAppEditor(
        partyName: selectedParty?['name']?.toString() ?? 'Customer',
        phone: selectedParty?['phone']?.toString() ?? '',
        docNumber: 'NEW BILL',
        grandTotal: total,
        balanceDue: due,
        lines: snapshotItems,
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        titleSpacing: 12,
        title: Row(
          children: [
            Container(
              width: 30,
              height: 30,
              padding: const EdgeInsets.all(3),
              decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(7)),
              child: Image.asset(
                'assets/images/udyog-logo.png',
                fit: BoxFit.contain,
                errorBuilder: (context, error, stackTrace) => const Icon(Icons.storefront, size: 22, color: Color(0xFF0F62FE)),
              ),
            ),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                widget.themeCtrl.businessName,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(fontSize: 17, fontWeight: FontWeight.bold),
              ),
            ),
          ],
        ),
        actions: [
          IconButton(icon: const Icon(Icons.sync), tooltip: 'Sync', onPressed: _initData),
          IconButton(icon: const Icon(Icons.brightness_6), tooltip: 'Theme', onPressed: widget.themeCtrl.toggleDarkMode),
          IconButton(icon: const Icon(Icons.logout), tooltip: 'Sign Out', onPressed: widget.onLogout),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : IndexedStack(
              index: _tabIndex,
              children: [
                _buildDashboardTab(),
                _buildPosTab(),
                _buildForecastTab(),
              ],
            ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tabIndex,
        onDestinationSelected: (i) => setState(() => _tabIndex = i),
        destinations: [
          const NavigationDestination(icon: Icon(Icons.dashboard_outlined), selectedIcon: Icon(Icons.dashboard), label: 'Dashboard'),
          NavigationDestination(icon: const Icon(Icons.point_of_sale), label: '${widget.themeCtrl.itemLabel} POS'),
          const NavigationDestination(icon: Icon(Icons.auto_graph), label: 'AI Forecast'),
        ],
      ),
    );
  }

  Widget _buildDashboardTab() {
    final rev = ((_dashboard?['totalRevenue'] ?? 0) as num).toDouble();
    final profit = ((_dashboard?['netProfit'] ?? 0) as num).toDouble();
    final khata = ((_dashboard?['pendingKhata'] ?? 0) as num).toDouble();
    final expenses = ((_dashboard?['totalExpenses'] ?? 0) as num).toDouble();
    final recent = (_dashboard?['recentInvoices'] as List?) ?? [];

    return RefreshIndicator(
      onRefresh: _initData,
      child: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Row(
            children: [
              Expanded(child: _kpiCard('Net Sales', '\u20B9${rev.toStringAsFixed(0)}', Colors.blue)),
              const SizedBox(width: 10),
              Expanded(child: _kpiCard('Net Profit (P&L)', '\u20B9${profit.toStringAsFixed(0)}', profit >= 0 ? Colors.green : Colors.red)),
            ],
          ),
          const SizedBox(height: 10),
          Row(
            children: [
              Expanded(child: _kpiCard('Pending Khata', '\u20B9${khata.toStringAsFixed(0)}', Colors.orange)),
              const SizedBox(width: 10),
              Expanded(child: _kpiCard('Total Expenses', '\u20B9${expenses.toStringAsFixed(0)}', Colors.redAccent)),
            ],
          ),
          const SizedBox(height: 16),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Text('Recent Documents', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold)),
              Row(
                children: [
                  TextButton.icon(
                    onPressed: _openLogExpenseSheet,
                    icon: const Icon(Icons.receipt_long, size: 17, color: Colors.red),
                    label: const Text('+ Expense', style: TextStyle(color: Colors.red)),
                  ),
                  TextButton.icon(
                    onPressed: () => setState(() => _tabIndex = 1),
                    icon: const Icon(Icons.add, size: 17),
                    label: const Text('New Bill'),
                  ),
                ],
              ),
            ],
          ),
          if (recent.isEmpty)
            const Card(
              child: Padding(
                padding: EdgeInsets.all(20),
                child: Center(child: Text('No invoices yet. Tap "New Bill" to create your first GST bill!')),
              ),
            )
          else
            ...recent.map((inv) {
              final due = ((inv['balanceDue'] ?? 0) as num).toDouble();
              final grand = ((inv['grandTotal'] ?? 0) as num).toDouble();
              final lines = List<Map<String, dynamic>>.from(inv['items'] ?? []);
              return Card(
                margin: const EdgeInsets.only(bottom: 8),
                child: ListTile(
                  title: Text('${inv['invoiceNumber']} \u2022 ${inv['partyName']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                  subtitle: Text('${inv['date']} \u2022 \u20B9${grand.toStringAsFixed(0)} (${due <= 0 ? 'Paid' : 'Due \u20B9${due.toStringAsFixed(0)}'})'),
                  trailing: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      IconButton(
                        icon: const Icon(Icons.print_outlined),
                        tooltip: 'Print Receipt',
                        onPressed: () => _printBillPdf(
                          partyName: inv['partyName'] ?? 'Customer',
                          docNumber: inv['invoiceNumber'] ?? '',
                          dateStr: inv['date'] ?? '',
                          grandTotal: grand,
                          balanceDue: due,
                          lines: lines,
                          isThermal80mm: true,
                        ),
                      ),
                      IconButton(
                        icon: const Icon(Icons.share, color: Colors.green),
                        tooltip: 'Share on WhatsApp',
                        onPressed: () => _openWhatsAppEditor(
                          partyName: inv['partyName'] ?? 'Customer',
                          phone: inv['partyPhone'] ?? '',
                          docNumber: inv['invoiceNumber'] ?? '',
                          grandTotal: grand,
                          balanceDue: due,
                          lines: lines,
                        ),
                      ),
                    ],
                  ),
                ),
              );
            }),
        ],
      ),
    );
  }

  Widget _kpiCard(String title, String value, Color accent) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(title, style: const TextStyle(fontSize: 12, color: Colors.grey)),
            const SizedBox(height: 6),
            Text(value, style: TextStyle(fontSize: 20, fontWeight: FontWeight.bold, color: accent)),
          ],
        ),
      ),
    );
  }

  Widget _buildPosTab() {
    final items = _filteredCatalog;
    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(12, 10, 12, 6),
          child: Column(
            children: [
              if (_parties.isNotEmpty)
                DropdownButtonFormField<int>(
                  initialValue: _selectedPartyId,
                  isExpanded: true,
                  decoration: InputDecoration(
                    labelText: 'Select ${widget.themeCtrl.partyLabel}',
                    prefixIcon: const Icon(Icons.person_outline),
                    contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                    border: const OutlineInputBorder(),
                  ),
                  items: _parties.map((p) {
                    return DropdownMenuItem<int>(
                      value: p['id'] as int,
                      child: Text('${p['name']} (State ${p['stateCode']})', overflow: TextOverflow.ellipsis),
                    );
                  }).toList(),
                  onChanged: (val) => setState(() => _selectedPartyId = val),
                ),
              const SizedBox(height: 8),
              Row(
                children: [
                  Expanded(
                    child: TextField(
                      onChanged: (v) => setState(() => _searchQuery = v),
                      decoration: InputDecoration(
                        hintText: 'Search ${widget.themeCtrl.itemLabel}, HSN or SKU...',
                        prefixIcon: const Icon(Icons.search),
                        isDense: true,
                        border: const OutlineInputBorder(),
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  FilledButton.tonalIcon(
                    onPressed: _openCameraBarcodeScanner,
                    icon: const Icon(Icons.qr_code_scanner),
                    label: const Text('Scan'),
                  ),
                ],
              ),
            ],
          ),
        ),
        Expanded(
          child: items.isEmpty
              ? const Center(child: Text('No matching items found.'))
              : ListView.separated(
                  itemCount: items.length,
                  separatorBuilder: (context, index) => const Divider(height: 1),
                  itemBuilder: (_, idx) {
                    final item = items[idx];
                    final available = ((item['stockQty'] ?? 0) as num).toDouble();
                    final unit = (item['unit'] ?? 'PCS').toString();
                    final inCartIdx = _cart.indexWhere((c) => c['id'] == item['id']);
                    final inCartQty = inCartIdx >= 0 ? (_cart[inCartIdx]['qty'] as int) : 0;
                    final outOfStock = _docType == 'TaxInvoice' && available <= 0;
                    final atStockMax = _docType == 'TaxInvoice' && (inCartQty + 1) > available;

                    return ListTile(
                      title: Text(item['name'] ?? '', style: const TextStyle(fontWeight: FontWeight.w600)),
                      subtitle: Text(
                        '\u20B9${item['salePrice']} \u2022 GST ${item['taxRate']}% \u2022 Stock: ${available.toStringAsFixed(available % 1 == 0 ? 0 : 2)} $unit',
                        style: TextStyle(color: outOfStock ? Colors.red : null),
                      ),
                      trailing: inCartQty > 0
                          ? Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                IconButton(
                                  icon: const Icon(Icons.remove_circle_outline),
                                  onPressed: () => _updateCartQty(inCartIdx, -1),
                                ),
                                Text('$inCartQty', style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                                IconButton(
                                  icon: Icon(Icons.add_circle_outline, color: atStockMax ? Colors.grey : null),
                                  onPressed: () => _updateCartQty(inCartIdx, 1),
                                ),
                              ],
                            )
                          : FilledButton(
                              onPressed: outOfStock ? null : () => _addToCart(item),
                              child: Text(outOfStock ? 'Out of Stock' : '+ Add'),
                            ),
                    );
                  },
                ),
        ),
        Container(
          padding: const EdgeInsets.all(14),
          color: Theme.of(context).colorScheme.surfaceContainerHighest,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Expanded(
                child: InkWell(
                  onTap: _cart.isEmpty ? null : _openCheckoutSheet,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Cart ($_totalCartUnits items) \u2022 \u20B9${_cartTotal.toStringAsFixed(2)}',
                        style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 16),
                      ),
                      if (_cart.isNotEmpty)
                        const Text('Tap to choose Invoice/Estimate or Khata payment', style: TextStyle(fontSize: 11, color: Colors.blue)),
                    ],
                  ),
                ),
              ),
              FilledButton.icon(
                onPressed: _cart.isEmpty ? null : _openCheckoutSheet,
                icon: const Icon(Icons.shopping_cart_checkout),
                label: const Text('Checkout'),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildForecastTab() {
    final daily = (_forecast?['daily'] as List?) ?? [];
    final spots = daily.asMap().entries
        .map((e) => FlSpot(e.key.toDouble(), (e.value['predictedAmount'] as num).toDouble()))
        .toList();

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Card(
          child: ListTile(
            title: Text('Model: ${_forecast?['modelName'] ?? 'None'}', style: const TextStyle(fontWeight: FontWeight.w600)),
            subtitle: Text('Engine: ${_forecast?['engine'] ?? '-'} (Next 7 Days)'),
            trailing: Text(
              '\u20B9${((_forecast?['predictedTotal'] ?? 0) as num).toStringAsFixed(0)}',
              style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Colors.green),
            ),
          ),
        ),
        const SizedBox(height: 16),
        SizedBox(
          height: 220,
          child: spots.isEmpty
              ? const Center(child: Text('No active forecast model yet. Train or upload one in Web AI Studio.'))
              : LineChart(
                  LineChartData(
                    lineBarsData: [
                      LineChartBarData(spots: spots, isCurved: true, color: Colors.green, barWidth: 3),
                    ],
                  ),
                ),
        ),
        const SizedBox(height: 16),
        if (daily.isNotEmpty) ...[
          const Text('7-Day Revenue Projection', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
          const SizedBox(height: 8),
          ...daily.map((d) => Card(
                margin: const EdgeInsets.only(bottom: 6),
                child: ListTile(
                  dense: true,
                  leading: const Icon(Icons.calendar_today, size: 18),
                  title: Text(d['date'] ?? ''),
                  trailing: Text(
                    '\u20B9${((d['predictedAmount'] ?? 0) as num).toStringAsFixed(2)}',
                    style: const TextStyle(fontWeight: FontWeight.bold, color: Colors.green),
                  ),
                ),
              )),
        ],
      ],
    );
  }
}
