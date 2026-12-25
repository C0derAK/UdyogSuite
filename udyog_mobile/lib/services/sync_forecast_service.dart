import 'dart:convert';
import 'package:path/path.dart';
import 'package:sqflite/sqflite.dart';
import 'auth_api_client.dart';

class SyncForecastService {
  final UdyogApiClient api;
  Database? _db;

  SyncForecastService({required this.api});

  Future<Database> get database async {
    if (_db != null) return _db!;
    final dbPath = join(await getDatabasesPath(), 'udyog_offline.db');
    _db = await openDatabase(
      dbPath,
      version: 1,
      onCreate: (db, _) async {
        await db.execute('''
          CREATE TABLE offline_invoices (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            client_uuid TEXT UNIQUE,
            payload_json TEXT,
            is_synced INTEGER DEFAULT 0
          )
        ''');
        await db.execute('CREATE TABLE cached_items (id INTEGER PRIMARY KEY, json_data TEXT)');
      },
    );
    return _db!;
  }

  Future<Map<String, dynamic>?> fetchDashboard() async {
    try {
      final res = await api.getAuthorized('/api/mobile/dashboard');
      if (res.statusCode == 200) {
        return Map<String, dynamic>.from(jsonDecode(res.body));
      }
    } catch (_) {}
    return null;
  }

  Future<bool> addExpense({
    required String category,
    required String title,
    required double amount,
    String paymentMode = 'Cash',
  }) async {
    try {
      final res = await api.postAuthorized('/api/mobile/expenses', {
        'category': category,
        'title': title,
        'amount': amount,
        'paymentMode': paymentMode,
      });
      return res.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  Future<List<Map<String, dynamic>>> fetchParties() async {
    try {
      final res = await api.getAuthorized('/api/mobile/parties');
      if (res.statusCode == 200) {
        final decoded = jsonDecode(res.body);
        if (decoded is List) {
          return List<Map<String, dynamic>>.from(decoded);
        }
        return List<Map<String, dynamic>>.from(decoded['parties'] ?? []);
      }
    } catch (_) {}
    return [];
  }

  Future<List<Map<String, dynamic>>> fetchCatalog() async {
    final db = await database;
    try {
      final res = await api.getAuthorized('/api/mobile/catalog');
      if (res.statusCode == 200) {
        final data = jsonDecode(res.body);
        final items = data is List
            ? List<Map<String, dynamic>>.from(data)
            : List<Map<String, dynamic>>.from(data['items'] ?? []);
        await db.delete('cached_items');
        for (final item in items) {
          await db.insert('cached_items', {'id': item['id'], 'json_data': jsonEncode(item)});
        }
        return items;
      }
    } catch (_) {}

    final rows = await db.query('cached_items');
    return rows.map((r) => Map<String, dynamic>.from(jsonDecode(r['json_data'] as String))).toList();
  }

  Future<void> saveInvoiceOffline(Map<String, dynamic> invoiceJson) async {
    final db = await database;
    await db.insert('offline_invoices', {
      'client_uuid': invoiceJson['clientUuid'],
      'payload_json': jsonEncode(invoiceJson),
      'is_synced': 0,
    });
    await syncPendingInvoices();
  }

  Future<int> syncPendingInvoices() async {
    final db = await database;
    final pending = await db.query('offline_invoices', where: 'is_synced = 0');
    if (pending.isEmpty) return 0;

    try {
      final batch = pending.map((r) => jsonDecode(r['payload_json'] as String)).toList();
      final res = await api.postAuthorized('/api/mobile/sync-invoices', batch);
      if (res.statusCode == 200) {
        final data = jsonDecode(res.body);
        final uuids = (data['syncedUuids'] as List?) ??
            ((data['invoices'] as List?)?.map((x) => x['clientUuid']).toList() ?? []);
        for (final uuid in uuids) {
          if (uuid != null) {
            await db.update('offline_invoices', {'is_synced': 1}, where: 'client_uuid = ?', whereArgs: [uuid.toString()]);
          }
        }
        return (data['syncedCount'] as int?) ?? uuids.length;
      }
    } catch (_) {}
    return 0;
  }

  Future<Map<String, dynamic>> fetchAiForecast({int days = 7}) async {
    final res = await api.getAuthorized('/api/mobile/forecast?days=$days');
    if (res.statusCode == 200) return jsonDecode(res.body);
    throw Exception('Unable to load forecast');
  }
}


// import 'dart:convert';
// import 'package:path/path.dart';
// import 'package:sqflite/sqflite.dart';
// import 'auth_api_client.dart';

// class SyncForecastService {
//   final UdyogApiClient api;
//   Database? _db;

//   SyncForecastService({required this.api});

//   Future<Database> get database async {
//     if (_db != null) return _db!;
//     final dbPath = join(await getDatabasesPath(), 'udyog_offline.db');
//     _db = await openDatabase(
//       dbPath,
//       version: 1,
//       onCreate: (db, _) async {
//         await db.execute('''
//           CREATE TABLE offline_invoices (
//             id INTEGER PRIMARY KEY AUTOINCREMENT,
//             client_uuid TEXT UNIQUE,
//             payload_json TEXT,
//             is_synced INTEGER DEFAULT 0
//           )
//         ''');
//         await db.execute('CREATE TABLE cached_items (id INTEGER PRIMARY KEY, json_data TEXT)');
//       },
//     );
//     return _db!;
//   }

//   Future<Map<String, dynamic>?> fetchDashboard() async {
//     try {
//       final res = await api.getAuthorized('/api/mobile/dashboard');
//       if (res.statusCode == 200) {
//         return Map<String, dynamic>.from(jsonDecode(res.body));
//       }
//     } catch (_) {}
//     return null;
//   }

//   Future<List<Map<String, dynamic>>> fetchParties() async {
//     try {
//       final res = await api.getAuthorized('/api/mobile/parties');
//       if (res.statusCode == 200) {
//         final decoded = jsonDecode(res.body);
//         if (decoded is List) {
//           return List<Map<String, dynamic>>.from(decoded);
//         }
//         return List<Map<String, dynamic>>.from(decoded['parties'] ?? []);
//       }
//     } catch (_) {}
//     return [];
//   }

//   Future<List<Map<String, dynamic>>> fetchCatalog() async {
//     final db = await database;
//     try {
//       final res = await api.getAuthorized('/api/mobile/catalog');
//       if (res.statusCode == 200) {
//         final data = jsonDecode(res.body);
//         final items = data is List
//             ? List<Map<String, dynamic>>.from(data)
//             : List<Map<String, dynamic>>.from(data['items'] ?? []);
//         await db.delete('cached_items');
//         for (final item in items) {
//           await db.insert('cached_items', {'id': item['id'], 'json_data': jsonEncode(item)});
//         }
//         return items;
//       }
//     } catch (_) {}

//     final rows = await db.query('cached_items');
//     return rows.map((r) => Map<String, dynamic>.from(jsonDecode(r['json_data'] as String))).toList();
//   }

//   Future<void> saveInvoiceOffline(Map<String, dynamic> invoiceJson) async {
//     final db = await database;
//     await db.insert('offline_invoices', {
//       'client_uuid': invoiceJson['clientUuid'],
//       'payload_json': jsonEncode(invoiceJson),
//       'is_synced': 0,
//     });
//     await syncPendingInvoices();
//   }

//   Future<int> syncPendingInvoices() async {
//     final db = await database;
//     final pending = await db.query('offline_invoices', where: 'is_synced = 0');
//     if (pending.isEmpty) return 0;

//     try {
//       final batch = pending.map((r) => jsonDecode(r['payload_json'] as String)).toList();
//       final res = await api.postAuthorized('/api/mobile/sync-invoices', batch);
//       if (res.statusCode == 200) {
//         final data = jsonDecode(res.body);
//         final uuids = (data['syncedUuids'] as List?) ??
//             ((data['invoices'] as List?)?.map((x) => x['clientUuid']).toList() ?? []);
//         for (final uuid in uuids) {
//           if (uuid != null) {
//             await db.update('offline_invoices', {'is_synced': 1}, where: 'client_uuid = ?', whereArgs: [uuid]);
//           }
//         }
//         return (data['syncedCount'] as int?) ?? uuids.length;
//       }
//     } catch (_) {}
//     return 0;
//   }

//   Future<Map<String, dynamic>> fetchAiForecast({int days = 7}) async {
//     final res = await api.getAuthorized('/api/mobile/forecast?days=$days');
//     if (res.statusCode == 200) return jsonDecode(res.body);
//     throw Exception('Unable to load forecast');
//   }
// }
