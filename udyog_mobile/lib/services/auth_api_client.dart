import 'dart:convert';
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';

class UdyogApiClient {
  final String serverOrigin;
  UdyogApiClient({required this.serverOrigin});

  Future<bool> hasToken() async {
    final prefs = await SharedPreferences.getInstance();
    return (prefs.getString('udyog_jwt') ?? '').isNotEmpty;
  }

  Future<void> logout() async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove('udyog_jwt');
  }

  Future<Map<String, String>> _authHeaders() async {
    final prefs = await SharedPreferences.getInstance();
    final token = prefs.getString('udyog_jwt') ?? '';
    return {
      'Content-Type': 'application/json',
      if (token.isNotEmpty) 'Authorization': 'Bearer $token',
    };
  }

  Future<bool> login(String email, String password) async {
    final res = await http.post(
      Uri.parse('$serverOrigin/api/auth/login'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({'email': email, 'password': password}),
    );
    if (res.statusCode == 200) {
      final data = jsonDecode(res.body);
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString('udyog_jwt', data['token']);
      await prefs.setString('udyog_business_name', data['businessName'] ?? 'Udyog');
      return true;
    }
    return false;
  }

  Future<http.Response> getAuthorized(String path) async =>
      http.get(Uri.parse('$serverOrigin$path'), headers: await _authHeaders());

  Future<http.Response> postAuthorized(String path, Object body) async =>
      http.post(Uri.parse('$serverOrigin$path'), headers: await _authHeaders(), body: jsonEncode(body));
}

