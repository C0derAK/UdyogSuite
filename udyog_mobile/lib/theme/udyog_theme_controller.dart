import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../services/auth_api_client.dart';

class UdyogThemeController extends ChangeNotifier {
  Color _brandColor = const Color(0xFF0F62FE);
  ThemeMode _themeMode = ThemeMode.light;
  String _businessName = 'Udyog';
  String _industryPreset = 'Retail';
  String _itemLabel = 'Item / Product';
  String _partyLabel = 'Customer / Party';

  Color get brandColor => _brandColor;
  ThemeMode get themeMode => _themeMode;
  String get businessName => _businessName;
  String get industryPreset => _industryPreset;
  String get itemLabel => _itemLabel;
  String get partyLabel => _partyLabel;

  Future<void> loadCachedTheme() async {
    final prefs = await SharedPreferences.getInstance();
    final hex = prefs.getString('udyog_brand_hex') ?? '#0f62fe';
    final mode = prefs.getString('udyog_color_mode') ?? 'light';

    _brandColor = _parseHexColor(hex);
    _themeMode = mode == 'dark' ? ThemeMode.dark : ThemeMode.light;
    _businessName = prefs.getString('udyog_business_name') ?? 'Udyog';
    _industryPreset = prefs.getString('udyog_industry_preset') ?? 'Retail';
    _itemLabel = prefs.getString('udyog_item_label') ?? 'Item / Product';
    _partyLabel = prefs.getString('udyog_party_label') ?? 'Customer / Party';
    notifyListeners();
  }

  Future<void> applyFromJson(Map<String, dynamic> data) async {
    final prefs = await SharedPreferences.getInstance();
    if (data['brandColor'] != null) {
      await prefs.setString('udyog_brand_hex', data['brandColor'].toString());
    }
    if (data['defaultColorMode'] != null) {
      await prefs.setString('udyog_color_mode', data['defaultColorMode'].toString());
    }
    final bizName = data['businessName'] ?? data['name'];
    if (bizName != null) {
      await prefs.setString('udyog_business_name', bizName.toString());
    }
    if (data['industryPreset'] != null) {
      await prefs.setString('udyog_industry_preset', data['industryPreset'].toString());
    }
    if (data['itemLabel'] != null) {
      await prefs.setString('udyog_item_label', data['itemLabel'].toString());
    }
    if (data['partyLabel'] != null) {
      await prefs.setString('udyog_party_label', data['partyLabel'].toString());
    }
    await loadCachedTheme();
  }

  Future<void> syncFromServer(UdyogApiClient api) async {
    try {
      final res = await api.getAuthorized('/api/mobile/theme');
      if (res.statusCode == 200) {
        final data = Map<String, dynamic>.from(jsonDecode(res.body));
        await applyFromJson(data);
      }
    } catch (_) {}
  }

  Future<void> toggleDarkMode() async {
    _themeMode = _themeMode == ThemeMode.dark ? ThemeMode.light : ThemeMode.dark;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('udyog_color_mode', _themeMode == ThemeMode.dark ? 'dark' : 'light');
    notifyListeners();
  }

  ThemeData buildTheme(Brightness brightness) {
    final scheme = ColorScheme.fromSeed(seedColor: _brandColor, brightness: brightness);
    return ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
      appBarTheme: AppBarTheme(
        backgroundColor: brightness == Brightness.light ? _brandColor : scheme.surface,
        foregroundColor: brightness == Brightness.light ? Colors.white : scheme.onSurface,
      ),
    );
  }

  Color _parseHexColor(String hex) {
    final cleaned = hex.replaceFirst('#', '').trim();
    return cleaned.length == 6 ? Color(int.parse('FF$cleaned', radix: 16)) : const Color(0xFF0F62FE);
  }
}
