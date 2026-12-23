import 'package:fl_chart/fl_chart.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mobile_scanner/mobile_scanner.dart';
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
      final hsn = (item['hsnCode'] ?? '').toString().toLowerCase();
      final sku = (item['skuBarcode'] ?? '').toString().toLowerCase();
      return name.contains(q) || hsn.contains(q) || sku.contains(q);
    }).toList();
  }

  void _addToCart(Map<String, dynamic> item) {
    setState(() {
      final i = _cart.indexWhere((c) => c['id'] == item['id']);
      if (i >= 0) {
        _cart[i]['qty']++;
      } else {
        _cart.add({...item, 'qty': 1});
      }
    });
  }

  void _updateCartQty(int index, int delta) {
    setState(() {
      final next = (_cart[index]['qty'] as int) + delta;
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
                        (it['hsnCode'] ?? '').toString().toLowerCase() == code ||
                        (it['name'] ?? '').toString().toLowerCase().contains(code)).firstOrNull;

                    if (match != null) {
                      _addToCart(match);
                      if (mounted) {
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
                  const Text('Review GST Cart & Checkout', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                  IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                ],
              ),
              const Divider(),
              ConstrainedBox(
                constraints: const BoxConstraints(maxHeight: 240),
                child: ListView.builder(
                  shrinkWrap: true,
                  itemCount: _cart.length,
                  itemBuilder: (_, idx) {
                    final c = _cart[idx];
                    final lineGross = (c['salePrice'] as num).toDouble() *
                        (c['qty'] as int) *
                        (1 + (c['taxRate'] as num).toDouble() / 100);
                    return ListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(c['name'] ?? '', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                      subtitle: Text('\u20B9${lineGross.toStringAsFixed(2)} (incl. ${c['taxRate']}% GST)'),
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
                          Text('${c['qty']}', style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                          IconButton(
                            icon: const Icon(Icons.add_circle_outline),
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
              const SizedBox(height: 12),
              TextField(
                controller: paidCtrl,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                decoration: const InputDecoration(
                  labelText: 'Amount Received (\u20B9) — Leave lower for Khata Due',
                  border: OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 14),
              FilledButton.icon(
                onPressed: () async {
                  Navigator.pop(ctx);
                  final paid = double.tryParse(paidCtrl.text) ?? _cartTotal;
                  await _saveBillOffline(amountPaid: paid);
                },
                icon: const Icon(Icons.check_circle),
                style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                label: Text('Generate & Sync Bill (\u20B9${_cartTotal.toStringAsFixed(2)})'),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _saveBillOffline({required double amountPaid}) async {
    if (_cart.isEmpty) return;
    await widget.service.saveInvoiceOffline({
      'clientUuid': const Uuid().v4(),
      'partyId': _selectedPartyId ?? 0,
      'amountPaid': amountPaid,
      'items': _cart.map((c) => {
        'itemId': c['id'],
        'qty': c['qty'],
        'rate': c['salePrice'],
        'taxRate': c['taxRate'],
      }).toList(),
    });
    setState(() => _cart.clear());
    await _initData();
    if (mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('GST Bill saved & synced with Udyog Cloud!')),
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
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(7),
              ),
              child: Image.asset(
                'assets/images/udyog-logo.png',
                fit: BoxFit.contain,
                errorBuilder: (_, _, _) => const Icon(Icons.storefront, size: 22, color: Color(0xFF0F62FE)),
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

  // =========================================================================
  // TAB 1: EXECUTIVE SALES & GST DASHBOARD
  // =========================================================================
  Widget _buildDashboardTab() {
    final rev = ((_dashboard?['totalRevenue'] ?? 0) as num).toDouble();
    final gst = ((_dashboard?['totalGst'] ?? 0) as num).toDouble();
    final khata = ((_dashboard?['pendingKhata'] ?? 0) as num).toDouble();
    final lowCount = (_dashboard?['lowStockCount'] ?? 0) as int;
    final recent = (_dashboard?['recentInvoices'] as List?) ?? [];

    return RefreshIndicator(
      onRefresh: _initData,
      child: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Row(
            children: [
              Expanded(child: _kpiCard('Total Revenue', '\u20B9${rev.toStringAsFixed(0)}', Colors.blue)),
              const SizedBox(width: 10),
              Expanded(child: _kpiCard('GST Collected', '\u20B9${gst.toStringAsFixed(0)}', Colors.green)),
            ],
          ),
          const SizedBox(height: 10),
          Row(
            children: [
              Expanded(child: _kpiCard('Pending Khata', '\u20B9${khata.toStringAsFixed(0)}', Colors.orange)),
              const SizedBox(width: 10),
              Expanded(child: _kpiCard('Low Stock Alerts', '$lowCount items', Colors.red)),
            ],
          ),
          const SizedBox(height: 20),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Text('Recent GST Invoices', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold)),
              TextButton.icon(
                onPressed: () => setState(() => _tabIndex = 1),
                icon: const Icon(Icons.add, size: 18),
                label: const Text('New Bill'),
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
              return Card(
                margin: const EdgeInsets.only(bottom: 8),
                child: ListTile(
                  title: Text('${inv['invoiceNumber']} \u2022 ${inv['partyName']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                  subtitle: Text('Date: ${inv['date']}'),
                  trailing: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.end,
                    children: [
                      Text('\u20B9${((inv['grandTotal'] ?? 0) as num).toStringAsFixed(2)}', style: const TextStyle(fontWeight: FontWeight.bold)),
                      Text(
                        due <= 0 ? 'Paid' : 'Due \u20B9${due.toStringAsFixed(0)}',
                        style: TextStyle(fontSize: 11, color: due <= 0 ? Colors.green : Colors.orange, fontWeight: FontWeight.w600),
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

  // =========================================================================
  // TAB 2: POS BILLING WITH CUSTOMER SELECTOR, CAMERA BARCODE SCAN & CART
  // =========================================================================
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
                  separatorBuilder: (_, _) => const Divider(height: 1),
                  itemBuilder: (_, idx) {
                    final item = items[idx];
                    final inCartIdx = _cart.indexWhere((c) => c['id'] == item['id']);
                    final inCartQty = inCartIdx >= 0 ? (_cart[inCartIdx]['qty'] as int) : 0;

                    return ListTile(
                      title: Text(item['name'] ?? '', style: const TextStyle(fontWeight: FontWeight.w600)),
                      subtitle: Text(
                        '\u20B9${item['salePrice']} \u2022 GST ${item['taxRate']}% \u2022 Stock: ${item['stockQty']}',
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
                                  icon: const Icon(Icons.add_circle_outline),
                                  onPressed: () => _updateCartQty(inCartIdx, 1),
                                ),
                              ],
                            )
                          : FilledButton(
                              onPressed: () => _addToCart(item),
                              child: const Text('+ Add'),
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
                        const Text('Tap to edit quantities or split Khata payment', style: TextStyle(fontSize: 11, color: Colors.blue)),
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

  // =========================================================================
  // TAB 3: AI SALES FORECAST CHART & DAILY BREAKDOWN
  // =========================================================================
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
