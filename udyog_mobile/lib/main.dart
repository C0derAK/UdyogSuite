import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'screens/udyog_home_screen.dart';
import 'services/auth_api_client.dart';
import 'services/sync_forecast_service.dart';
import 'theme/udyog_theme_controller.dart';

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final themeCtrl = UdyogThemeController();
  await themeCtrl.loadCachedTheme();
  runApp(UdyogApp(themeCtrl: themeCtrl));
}

class UdyogApp extends StatefulWidget {
  final UdyogThemeController themeCtrl;
  const UdyogApp({super.key, required this.themeCtrl});

  @override
  State<UdyogApp> createState() => _UdyogAppState();
}

class _UdyogAppState extends State<UdyogApp> {
  // Replace with your live MonsterASP.NET or Render HTTPS domain before building the APK
  String _serverUrl = 'https://udyog-erp.runasp.net';

  late UdyogApiClient _api;
  bool _loggedIn = false;
  bool _signingIn = false;
  String? _errorMsg;

  final _serverCtrl = TextEditingController();
  final _emailCtrl = TextEditingController();
  final _pwdCtrl = TextEditingController();

  @override
  void initState() {
    super.initState();
    _api = UdyogApiClient(serverOrigin: _serverUrl);
    _serverCtrl.text = _serverUrl;
    _restoreSession();
  }

  Future<void> _restoreSession() async {
    final prefs = await SharedPreferences.getInstance();
    final savedUrl = prefs.getString('udyog_server_url');
    if (savedUrl != null && savedUrl.isNotEmpty) {
      _serverUrl = savedUrl;
      _serverCtrl.text = savedUrl;
      _api = UdyogApiClient(serverOrigin: _serverUrl);
    }
    final hasTok = await _api.hasToken();
    if (mounted) setState(() => _loggedIn = hasTok);
  }

  Future<void> _handleSignIn() async {
    setState(() {
      _signingIn = true;
      _errorMsg = null;
    });

    final cleanUrl = _serverCtrl.text.trim().replaceAll(RegExp(r'/$'), '');
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('udyog_server_url', cleanUrl);

    _serverUrl = cleanUrl;
    _api = UdyogApiClient(serverOrigin: _serverUrl);

    try {
      final ok = await _api.login(_emailCtrl.text.trim(), _pwdCtrl.text);
      if (mounted) {
        setState(() {
          _signingIn = false;
          _loggedIn = ok;
          if (!ok) _errorMsg = 'Invalid email or password.';
        });
      }
    } catch (_) {
      if (mounted) {
        setState(() {
          _signingIn = false;
          _errorMsg = 'Unable to connect to $_serverUrl. Check your internet or server URL.';
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: widget.themeCtrl,
      builder: (_, _) => MaterialApp(
        title: 'Udyog Mobile',
        debugShowCheckedModeBanner: false,
        themeMode: widget.themeCtrl.themeMode,
        theme: widget.themeCtrl.buildTheme(Brightness.light),
        darkTheme: widget.themeCtrl.buildTheme(Brightness.dark),
        home: _loggedIn
            ? UdyogHomeScreen(
                service: SyncForecastService(api: _api),
                themeCtrl: widget.themeCtrl,
                onLogout: () async {
                  await _api.logout();
                  setState(() => _loggedIn = false);
                },
              )
            : Scaffold(
                appBar: AppBar(title: const Text('Udyog Mobile Sign In')),
                body: Center(
                  child: SingleChildScrollView(
                    padding: const EdgeInsets.all(24),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Icon(Icons.storefront_rounded, size: 56, color: Color(0xFF0F62FE)),
                        const SizedBox(height: 12),
                        const Text(
                          'Udyog Business POS & AI',
                          textAlign: TextAlign.center,
                          style: TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
                        ),
                        const SizedBox(height: 24),
                        if (_errorMsg != null)
                          Container(
                            padding: const EdgeInsets.all(10),
                            margin: const EdgeInsets.only(bottom: 14),
                            decoration: BoxDecoration(
                              color: Colors.red.withValues(alpha: 0.12),
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: Text(_errorMsg!, style: const TextStyle(color: Colors.red, fontSize: 13)),
                          ),
                        TextField(
                          controller: _serverCtrl,
                          keyboardType: TextInputType.url,
                          decoration: const InputDecoration(
                            labelText: 'Server URL',
                            hintText: 'https://monsterasp.net',
                            border: OutlineInputBorder(),
                          ),
                        ),
                        const SizedBox(height: 12),
                        TextField(
                          controller: _emailCtrl,
                          keyboardType: TextInputType.emailAddress,
                          decoration: const InputDecoration(
                            labelText: 'Business Email',
                            border: OutlineInputBorder(),
                          ),
                        ),
                        const SizedBox(height: 12),
                        TextField(
                          controller: _pwdCtrl,
                          obscureText: true,
                          decoration: const InputDecoration(
                            labelText: 'Password',
                            border: OutlineInputBorder(),
                          ),
                        ),
                        const SizedBox(height: 20),
                        FilledButton(
                          onPressed: _signingIn ? null : _handleSignIn,
                          style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                          child: _signingIn
                              ? const SizedBox(
                                  height: 18,
                                  width: 18,
                                  child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white),
                                )
                              : const Text('Sign In to Udyog'),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
      ),
    );
  }
}

