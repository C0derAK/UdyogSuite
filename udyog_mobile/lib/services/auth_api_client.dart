import 'dart:convert';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/http.dart' as http;

class UdyogApiClient {
  final String baseUrl;
  final FlutterSecureStorage _storage = const FlutterSecureStorage();
  String? _inMemoryToken;

  UdyogApiClient({required this.baseUrl});

  Future<String?> getToken() async {
    if (_inMemoryToken != null && _inMemoryToken!.isNotEmpty) {
      return _inMemoryToken;
    }
    final saved = await _storage.read(key: 'udyog_jwt');
    if (saved == null || saved.isEmpty) return null;

    final expStr = await _storage.read(key: 'udyog_jwt_exp');
    if (expStr != null && expStr.isNotEmpty) {
      final exp = DateTime.tryParse(expStr);
      if (exp != null && DateTime.now().toUtc().isAfter(exp)) {
        await logout();
        return null;
      }
    }
    _inMemoryToken = saved;
    return saved;
  }

  Future<bool> hasValidSavedSession() async {
    final token = await getToken();
    return token != null && token.isNotEmpty;
  }

  Future<Map<String, dynamic>> login(
    String email,
    String password, {
    bool rememberDevice = true,
  }) async {
    final res = await http.post(
      Uri.parse('$baseUrl/api/auth/login'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({'email': email.trim(), 'password': password}),
    );

    if (res.statusCode == 200) {
      final data = jsonDecode(res.body) as Map<String, dynamic>;
      await _persistSession(data, rememberDevice: rememberDevice);
      return data;
    }
    final err = jsonDecode(res.body);
    throw Exception(err['message'] ?? 'Login failed');
  }

  Future<Map<String, dynamic>> registerBusiness({
    required String fullName,
    required String businessName,
    required String phone,
    String? gstin,
    required String stateCode,
    required String cityTownVillage,
    String? upiId,
    required String industryPreset,
    String? customIndustryName,
    required String email,
    required String password,
  }) async {
    final res = await http.post(
      Uri.parse('$baseUrl/api/auth/register'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'fullName': fullName.trim(),
        'businessName': businessName.trim(),
        'phone': phone.trim(),
        'gstin': gstin?.trim(),
        'stateCode': stateCode.trim(),
        'cityTownVillage': cityTownVillage.trim(),
        'upiId': upiId?.trim(),
        'industryPreset': industryPreset,
        'customIndustryName': customIndustryName?.trim(),
        'email': email.trim(),
        'password': password,
      }),
    );

    if (res.statusCode == 200) {
      final data = jsonDecode(res.body) as Map<String, dynamic>;
      await _persistSession(data, rememberDevice: true);
      return data;
    }
    final err = jsonDecode(res.body);
    throw Exception(err['message'] ?? 'Registration failed');
  }

  Future<String> requestPasswordReset(String email, {String? reason}) async {
    final res = await http.post(
      Uri.parse('$baseUrl/api/auth/reset-request'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'email': email.trim(),
        'reason': reason ?? 'Requested from Android App',
      }),
    );
    final data = jsonDecode(res.body);
    if (res.statusCode == 200) {
      return data['message'] ?? 'Reset request submitted.';
    }
    throw Exception(data['message'] ?? 'Could not submit reset request');
  }

  Future<void> _persistSession(
    Map<String, dynamic> data, {
    required bool rememberDevice,
  }) async {
    final token = data['token']?.toString() ?? '';
    _inMemoryToken = token;
    if (rememberDevice) {
      await _storage.write(key: 'udyog_jwt', value: token);
      if (data['expiresAt'] != null) {
        await _storage.write(
          key: 'udyog_jwt_exp',
          value: data['expiresAt'].toString(),
        );
      }
    } else {
      await _storage.delete(key: 'udyog_jwt');
      await _storage.delete(key: 'udyog_jwt_exp');
    }
  }

  Future<void> logout() async {
    _inMemoryToken = null;
    await _storage.delete(key: 'udyog_jwt');
    await _storage.delete(key: 'udyog_jwt_exp');
  }

  Future<http.Response> getAuthorized(String path) async {
    final token = await getToken();
    return http.get(
      Uri.parse('$baseUrl$path'),
      headers: {
        'Authorization': 'Bearer ${token ?? ''}',
        'Content-Type': 'application/json',
      },
    );
  }

  Future<http.Response> postAuthorized(String path, Object payload) async {
    final token = await getToken();
    return http.post(
      Uri.parse('$baseUrl$path'),
      headers: {
        'Authorization': 'Bearer ${token ?? ''}',
        'Content-Type': 'application/json',
      },
      body: jsonEncode(payload),
    );
  }
}
