import 'package:fl_chart/fl_chart.dart';
import 'package:material_ui/material_ui.dart';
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
  List<Map<String, dynamic>> _catalog = [];
  final List<Map<String, dynamic>> _cart = [];
  Map<String, dynamic>? _forecast;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    _initData();
  }

  Future<void> _initData() async {
    setState(() => _loading = true);
    await widget.themeCtrl.syncFromServer(widget.service.api);
    final items = await widget.service.fetchCatalog();
    Map<String, dynamic>? fc;
    try {
      fc = await widget.service.fetchAiForecast(days: 7);
    } catch (_) {}
    setState(() {
      _catalog = items;
      _forecast = fc;
      _loading = false;
    });
  }

  double get _cartTotal => _cart.fold(0, (sum, item) {
    final base = (item['salePrice'] as num).toDouble() * (item['qty'] as int);
    return sum + base * (1 + (item['taxRate'] as num).toDouble() / 100);
  });

  Future<void> _saveBillOffline() async {
    if (_cart.isEmpty) return;
    await widget.service.saveInvoiceOffline({
      'clientUuid': const Uuid().v4(),
      'partyId': 1,
      'amountPaid': _cartTotal,
      'items': _cart.map((c) => {
        'itemId': c['id'],
        'qty': c['qty'],
        'rate': c['salePrice'],
        'taxRate': c['taxRate'],
      }).toList(),
    });
    setState(() => _cart.clear());
    if (mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Bill saved offline & synced when online!')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: Text('${widget.themeCtrl.businessName} (${widget.themeCtrl.industryPreset})'),
        actions: [
          IconButton(icon: const Icon(Icons.sync), onPressed: _initData),
          IconButton(icon: const Icon(Icons.brightness_6), onPressed: widget.themeCtrl.toggleDarkMode),
          IconButton(icon: const Icon(Icons.logout), onPressed: widget.onLogout),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : (_tabIndex == 0 ? _buildPosTab() : _buildForecastTab()),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tabIndex,
        onDestinationSelected: (i) => setState(() => _tabIndex = i),
        destinations: [
          NavigationDestination(icon: const Icon(Icons.point_of_sale), label: '${widget.themeCtrl.itemLabel} POS'),
          const NavigationDestination(icon: Icon(Icons.auto_graph), label: 'AI Forecast'),
        ],
      ),
    );
  }

  Widget _buildPosTab() {
    return Column(
      children: [
        Expanded(
          child: ListView.builder(
            itemCount: _catalog.length,
            itemBuilder: (_, idx) {
              final item = _catalog[idx];
              return ListTile(
                title: Text(item['name'] ?? ''),
                subtitle: Text('â‚¹${item['salePrice']} â€¢ GST ${item['taxRate']}% â€¢ Stock: ${item['stockQty']}'),
                trailing: FilledButton(
                  onPressed: () => setState(() {
                    final i = _cart.indexWhere((c) => c['id'] == item['id']);
                    if (i >= 0) {
                      _cart[i]['qty']++;
                    } else {
                      _cart.add({...item, 'qty': 1});
                    }
                  }),
                  child: const Text('+ Add'),
                ),
              );
            },
          ),
        ),
        Container(
          padding: const EdgeInsets.all(16),
          color: Theme.of(context).colorScheme.surfaceContainerHighest,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Text('Cart (${_cart.length}) â€¢ â‚¹${_cartTotal.toStringAsFixed(2)}',
                  style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
              FilledButton.icon(onPressed: _saveBillOffline, icon: const Icon(Icons.check), label: const Text('Save Bill')),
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

    return Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        children: [
          Card(
            child: ListTile(
              title: Text('Model: ${_forecast?['modelName'] ?? 'None'}'),
              subtitle: Text('Engine: ${_forecast?['engine'] ?? '-'}'),
              trailing: Text('â‚¹${((_forecast?['predictedTotal'] ?? 0) as num).toStringAsFixed(0)}',
                  style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold, color: Colors.green)),
            ),
          ),
          const SizedBox(height: 16),
          Expanded(
            child: spots.isEmpty
                ? const Center(child: Text('No active forecast model yet.'))
                : LineChart(LineChartData(
                    lineBarsData: [LineChartBarData(spots: spots, isCurved: true, color: Colors.green, barWidth: 3)],
                  )),
          ),
        ],
      ),
    );
  }
}

