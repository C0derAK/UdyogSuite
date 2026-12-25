import 'package:flutter/material.dart';
import 'screens/login_screen.dart';
import 'screens/udyog_home_screen.dart';
import 'services/auth_api_client.dart';
import 'services/sync_forecast_service.dart';
import 'theme/udyog_theme_controller.dart';

// Production backend URL (hidden from end users)
const String kUdyogServerUrl = 'https://udyog-erp.runasp.net';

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
  final UdyogApiClient _api = UdyogApiClient(baseUrl: kUdyogServerUrl);
  bool _checkingSession = true;
  bool _loggedIn = false;

  @override
  void initState() {
    super.initState();
    _restoreSession();
  }

  Future<void> _restoreSession() async {
    final hasTok = await _api.hasValidSavedSession();
    if (mounted) {
      setState(() {
        _loggedIn = hasTok;
        _checkingSession = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: widget.themeCtrl,
      builder: (_, _) => MaterialApp(
        title: 'Udyog',
        debugShowCheckedModeBanner: false,
        themeMode: widget.themeCtrl.themeMode,
        theme: widget.themeCtrl.buildTheme(Brightness.light),
        darkTheme: widget.themeCtrl.buildTheme(Brightness.dark),
        home: _checkingSession
            ? const Scaffold(body: Center(child: CircularProgressIndicator()))
            : _loggedIn
                ? UdyogHomeScreen(
                    service: SyncForecastService(api: _api),
                    themeCtrl: widget.themeCtrl,
                    onLogout: () async {
                      await _api.logout();
                      if (mounted) setState(() => _loggedIn = false);
                    },
                  )
                : LoginScreen(
                    api: _api,
                    themeCtrl: widget.themeCtrl,
                    onAuthenticated: () => setState(() => _loggedIn = true),
                  ),
      ),
    );
  }
}



// import 'package:material_ui/material_ui.dart';
// import 'screens/udyog_home_screen.dart';
// import 'services/auth_api_client.dart';
// import 'services/sync_forecast_service.dart';
// import 'theme/udyog_theme_controller.dart';

// // Production backend URL (hidden from end users)
// const String kUdyogServerUrl = 'https://udyog-erp.runasp.net';

// void main() async {
//   WidgetsFlutterBinding.ensureInitialized();
//   final themeCtrl = UdyogThemeController();
//   await themeCtrl.loadCachedTheme();
//   runApp(UdyogApp(themeCtrl: themeCtrl));
// }

// class UdyogApp extends StatefulWidget {
//   final UdyogThemeController themeCtrl;
//   const UdyogApp({super.key, required this.themeCtrl});

//   @override
//   State<UdyogApp> createState() => _UdyogAppState();
// }

// class _UdyogAppState extends State<UdyogApp> {
//   final UdyogApiClient _api = UdyogApiClient(serverOrigin: kUdyogServerUrl);
//   bool _loggedIn = false;
//   bool _signingIn = false;
//   bool _obscurePwd = true;
//   String? _errorMsg;

//   final _emailCtrl = TextEditingController();
//   final _pwdCtrl = TextEditingController();

//   @override
//   void initState() {
//     super.initState();
//     _restoreSession();
//   }

//   Future<void> _restoreSession() async {
//     final hasTok = await _api.hasToken();
//     if (mounted) setState(() => _loggedIn = hasTok);
//   }

//   Future<void> _handleSignIn() async {
//     FocusScope.of(context).unfocus();
//     setState(() {
//       _signingIn = true;
//       _errorMsg = null;
//     });

//     try {
//       final ok = await _api.login(_emailCtrl.text.trim(), _pwdCtrl.text);
//       if (mounted) {
//         setState(() {
//           _signingIn = false;
//           _loggedIn = ok;
//           if (!ok) _errorMsg = 'Invalid email or password.';
//         });
//       }
//     } catch (_) {
//       if (mounted) {
//         setState(() {
//           _signingIn = false;
//           _errorMsg = 'Unable to connect to Udyog Cloud. Check your internet connection.';
//         });
//       }
//     }
//   }

//   @override
//   Widget build(BuildContext context) {
//     return ListenableBuilder(
//       listenable: widget.themeCtrl,
//       builder: (_, _) => MaterialApp(
//         title: 'Udyog',
//         debugShowCheckedModeBanner: false,
//         themeMode: widget.themeCtrl.themeMode,
//         theme: widget.themeCtrl.buildTheme(Brightness.light),
//         darkTheme: widget.themeCtrl.buildTheme(Brightness.dark),
//         home: _loggedIn
//             ? UdyogHomeScreen(
//                 service: SyncForecastService(api: _api),
//                 themeCtrl: widget.themeCtrl,
//                 onLogout: () async {
//                   await _api.logout();
//                   if (mounted) setState(() => _loggedIn = false);
//                 },
//               )
//             : Scaffold(
//                 body: SafeArea(
//                   child: Center(
//                     child: SingleChildScrollView(
//                       padding: const EdgeInsets.all(24),
//                       child: ConstrainedBox(
//                         constraints: const BoxConstraints(maxWidth: 400),
//                         child: Column(
//                           mainAxisAlignment: MainAxisAlignment.center,
//                           crossAxisAlignment: CrossAxisAlignment.stretch,
//                           children: [
//                             Center(
//                               child: Container(
//                                 width: 84,
//                                 height: 84,
//                                 padding: const EdgeInsets.all(10),
//                                 decoration: BoxDecoration(
//                                   color: Colors.white,
//                                   borderRadius: BorderRadius.circular(20),
//                                   boxShadow: [
//                                     BoxShadow(
//                                       color: Colors.black.withValues(alpha: 0.14),
//                                       blurRadius: 12,
//                                       offset: const Offset(0, 4),
//                                     ),
//                                   ],
//                                 ),
//                                 child: Image.asset(
//                                   'assets/images/udyog-logo.png',
//                                   fit: BoxFit.contain,
//                                   errorBuilder: (_, _, _) => const Icon(
//                                     Icons.storefront_rounded,
//                                     size: 44,
//                                     color: Color(0xFF0F62FE),
//                                   ),
//                                 ),
//                               ),
//                             ),
//                             const SizedBox(height: 16),
//                             const Text(
//                               'Udyog Business Suite',
//                               textAlign: TextAlign.center,
//                               style: TextStyle(fontSize: 24, fontWeight: FontWeight.bold),
//                             ),
//                             const SizedBox(height: 4),
//                             const Text(
//                               'GST Billing POS & AI Sales Forecasting',
//                               textAlign: TextAlign.center,
//                               style: TextStyle(fontSize: 13, color: Colors.grey),
//                             ),
//                             const SizedBox(height: 28),
//                             if (_errorMsg != null)
//                               Container(
//                                 padding: const EdgeInsets.all(12),
//                                 margin: const EdgeInsets.only(bottom: 16),
//                                 decoration: BoxDecoration(
//                                   color: Colors.red.withValues(alpha: 0.12),
//                                   borderRadius: BorderRadius.circular(10),
//                                 ),
//                                 child: Text(_errorMsg!, style: const TextStyle(color: Colors.red, fontSize: 13)),
//                               ),
//                             TextField(
//                               controller: _emailCtrl,
//                               keyboardType: TextInputType.emailAddress,
//                               decoration: const InputDecoration(
//                                 labelText: 'Business Email',
//                                 prefixIcon: Icon(Icons.email_outlined),
//                                 border: OutlineInputBorder(),
//                               ),
//                             ),
//                             const SizedBox(height: 14),
//                             TextField(
//                               controller: _pwdCtrl,
//                               obscureText: _obscurePwd,
//                               decoration: InputDecoration(
//                                 labelText: 'Password',
//                                 prefixIcon: const Icon(Icons.lock_outline),
//                                 border: const OutlineInputBorder(),
//                                 suffixIcon: IconButton(
//                                   icon: Icon(_obscurePwd ? Icons.visibility_off : Icons.visibility),
//                                   onPressed: () => setState(() => _obscurePwd = !_obscurePwd),
//                                 ),
//                               ),
//                             ),
//                             const SizedBox(height: 22),
//                             FilledButton(
//                               onPressed: _signingIn ? null : _handleSignIn,
//                               style: FilledButton.styleFrom(
//                                 padding: const EdgeInsets.symmetric(vertical: 15),
//                                 shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
//                               ),
//                               child: _signingIn
//                                   ? const SizedBox(
//                                       height: 20,
//                                       width: 20,
//                                       child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white),
//                                     )
//                                   : const Text('Sign In to Workspace', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
//                             ),
//                           ],
//                         ),
//                       ),
//                     ),
//                   ),
//                 ),
//               ),
//       ),
//     );
//   }
// }
