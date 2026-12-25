import 'package:flutter/material.dart';
import '../services/auth_api_client.dart';
import '../theme/udyog_theme_controller.dart';

class LoginScreen extends StatefulWidget {
  final UdyogApiClient api;
  final UdyogThemeController themeCtrl;
  final VoidCallback onAuthenticated;

  const LoginScreen({
    super.key,
    required this.api,
    required this.themeCtrl,
    required this.onAuthenticated,
  });

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  bool _isRegister = false;
  bool _busy = false;
  bool _hidePwd = true;
  bool _rememberDevice = true; // 30-day trusted device login

  // Login controllers
  final _loginEmailCtrl = TextEditingController();
  final _loginPwdCtrl = TextEditingController();

  // Registration controllers
  final _ownerNameCtrl = TextEditingController();
  final _bizNameCtrl = TextEditingController();
  final _phoneCtrl = TextEditingController();
  final _gstinCtrl = TextEditingController();
  final _cityCtrl = TextEditingController();
  final _upiCtrl = TextEditingController();
  final _customIndustryCtrl = TextEditingController();
  final _regEmailCtrl = TextEditingController();
  final _regPwdCtrl = TextEditingController();
  String _stateCode = '29';
  String _industryPreset = 'Retail';

  static const List<Map<String, String>> _industries = [
    {'key': 'Retail', 'label': 'Retail & Kirana Store'},
    {'key': 'Wholesale', 'label': 'Wholesale & Distribution'},
    {'key': 'Electronics', 'label': 'Electronics & Hardware'},
    {'key': 'Pharmacy', 'label': 'Pharmacy & Medical'},
    {'key': 'AgricultureAqua', 'label': 'Agriculture & Aqua Farm'},
    {'key': 'Poultry', 'label': 'Poultry Farm'},
    {'key': 'Manufacturing', 'label': 'Manufacturing & FMCG'},
    {'key': 'Hospitality', 'label': 'Restaurant & Cafe'},
    {'key': 'Services', 'label': 'Services & Consultancy'},
    {'key': 'Custom', 'label': 'Custom Business Type...'},
  ];

  Future<void> _submitLogin() async {
    if (_loginEmailCtrl.text.trim().isEmpty || _loginPwdCtrl.text.isEmpty) return;
    setState(() => _busy = true);
    try {
      final res = await widget.api.login(
        _loginEmailCtrl.text,
        _loginPwdCtrl.text,
        rememberDevice: _rememberDevice,
      );
      if (res['business'] != null) {
        widget.themeCtrl.applyFromJson(Map<String, dynamic>.from(res['business']));
      }
      widget.onAuthenticated();
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(e.toString().replaceFirst('Exception: ', ''))),
        );
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _submitRegister() async {
    if (_ownerNameCtrl.text.trim().isEmpty ||
        _bizNameCtrl.text.trim().isEmpty ||
        _regEmailCtrl.text.trim().isEmpty ||
        _regPwdCtrl.text.length < 6) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Fill all required (*) fields and a min 6-char password.')),
      );
      return;
    }

    setState(() => _busy = true);
    try {
      final res = await widget.api.registerBusiness(
        fullName: _ownerNameCtrl.text,
        businessName: _bizNameCtrl.text,
        phone: _phoneCtrl.text,
        gstin: _gstinCtrl.text,
        stateCode: _stateCode,
        cityTownVillage: _cityCtrl.text,
        upiId: _upiCtrl.text,
        industryPreset: _industryPreset,
        customIndustryName: _customIndustryCtrl.text,
        email: _regEmailCtrl.text,
        password: _regPwdCtrl.text,
      );
      if (res['business'] != null) {
        widget.themeCtrl.applyFromJson(Map<String, dynamic>.from(res['business']));
      }
      widget.onAuthenticated();
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(e.toString().replaceFirst('Exception: ', ''))),
        );
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  void _openForgotPasswordDialog() {
    final emailCtrl = TextEditingController(text: _loginEmailCtrl.text);
    final reasonCtrl = TextEditingController();

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Reset Account Password'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Text(
              'Enter your registered email to send a password reset request to Udyog Admin.',
              style: TextStyle(fontSize: 13),
            ),
            const SizedBox(height: 12),
            TextField(
              controller: emailCtrl,
              keyboardType: TextInputType.emailAddress,
              decoration: const InputDecoration(labelText: 'Registered Email *', border: OutlineInputBorder()),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: reasonCtrl,
              decoration: const InputDecoration(labelText: 'Note / Phone (Optional)', border: OutlineInputBorder()),
            ),
          ],
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
          FilledButton(
            onPressed: () async {
              if (emailCtrl.text.trim().isEmpty) return;
              Navigator.pop(ctx);
              try {
                final msg = await widget.api.requestPasswordReset(
                  emailCtrl.text,
                  reason: reasonCtrl.text.trim().isEmpty ? null : reasonCtrl.text.trim(),
                );
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(msg)));
                }
              } catch (e) {
                if (mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text(e.toString().replaceFirst('Exception: ', ''))),
                  );
                }
              }
            },
            child: const Text('Submit Request'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(20),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 440),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Center(
                    child: Container(
                      width: 64,
                      height: 64,
                      padding: const EdgeInsets.all(6),
                      decoration: BoxDecoration(
                        color: Colors.white,
                        borderRadius: BorderRadius.circular(16),
                        boxShadow: const [BoxShadow(color: Colors.black12, blurRadius: 8)],
                      ),
                      child: Image.asset(
                        'assets/images/udyog-logo.png',
                        fit: BoxFit.contain,
                        errorBuilder: (context, error, stackTrace) => const Icon(Icons.storefront, size: 42, color: Color(0xFF0F62FE)),
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),
                  const Text(
                    'Udyog Business Suite',
                    textAlign: TextAlign.center,
                    style: TextStyle(fontSize: 22, fontWeight: FontWeight.bold),
                  ),
                  const Text(
                    'GST Billing, Khata & AI Sales Forecasting',
                    textAlign: TextAlign.center,
                    style: TextStyle(fontSize: 13, color: Colors.grey),
                  ),
                  const SizedBox(height: 20),

                  SegmentedButton<bool>(
                    segments: const [
                      ButtonSegment(value: false, label: Text('Sign In')),
                      ButtonSegment(value: true, label: Text('Create Business')),
                    ],
                    selected: {_isRegister},
                    onSelectionChanged: (s) => setState(() => _isRegister = s.first),
                  ),
                  const SizedBox(height: 18),

                  if (!_isRegister) ...[
                    TextField(
                      controller: _loginEmailCtrl,
                      keyboardType: TextInputType.emailAddress,
                      decoration: const InputDecoration(
                        labelText: 'Business Email',
                        prefixIcon: Icon(Icons.email_outlined),
                        border: OutlineInputBorder(),
                      ),
                    ),
                    const SizedBox(height: 12),
                    TextField(
                      controller: _loginPwdCtrl,
                      obscureText: _hidePwd,
                      decoration: InputDecoration(
                        labelText: 'Password',
                        prefixIcon: const Icon(Icons.lock_outline),
                        border: const OutlineInputBorder(),
                        suffixIcon: IconButton(
                          icon: Icon(_hidePwd ? Icons.visibility : Icons.visibility_off),
                          onPressed: () => setState(() => _hidePwd = !_hidePwd),
                        ),
                      ),
                    ),
                    const SizedBox(height: 6),
                    Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Checkbox(
                              value: _rememberDevice,
                              onChanged: (v) => setState(() => _rememberDevice = v ?? true),
                            ),
                            const Text('Keep signed in (30 days)', style: TextStyle(fontSize: 12)),
                          ],
                        ),
                        TextButton(
                          onPressed: _openForgotPasswordDialog,
                          child: const Text('Forgot Password?', style: TextStyle(fontSize: 12)),
                        ),
                      ],
                    ),
                    const SizedBox(height: 12),
                    FilledButton(
                      onPressed: _busy ? null : _submitLogin,
                      style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                      child: _busy
                          ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                          : const Text('Sign In to Workspace', style: TextStyle(fontSize: 16)),
                    ),
                  ] else ...[
                    TextField(
                      controller: _ownerNameCtrl,
                      decoration: const InputDecoration(labelText: 'Primary Owner Name *', border: OutlineInputBorder()),
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _bizNameCtrl,
                      decoration: const InputDecoration(labelText: 'Business / Farm / Shop Name *', border: OutlineInputBorder()),
                    ),
                    const SizedBox(height: 10),
                    DropdownButtonFormField<String>(
                      initialValue: _industryPreset,
                      decoration: const InputDecoration(labelText: 'Business Industry Type *', border: OutlineInputBorder()),
                      items: _industries
                          .map((opt) => DropdownMenuItem(value: opt['key'], child: Text(opt['label']!)))
                          .toList(),
                      onChanged: (v) => setState(() => _industryPreset = v ?? 'Retail'),
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _customIndustryCtrl,
                      decoration: const InputDecoration(
                        labelText: 'Custom Business Type (Optional)',
                        border: OutlineInputBorder(),
                      ),
                    ),
                    const SizedBox(height: 10),
                    Row(
                      children: [
                        Expanded(
                          child: TextField(
                            controller: _phoneCtrl,
                            keyboardType: TextInputType.phone,
                            decoration: const InputDecoration(labelText: 'Mobile No *', border: OutlineInputBorder()),
                          ),
                        ),
                        const SizedBox(width: 8),
                        SizedBox(
                          width: 95,
                          child: TextFormField(
                            initialValue: _stateCode,
                            maxLength: 2,
                            decoration: const InputDecoration(labelText: 'State Code', counterText: '', border: OutlineInputBorder()),
                            onChanged: (v) => _stateCode = v,
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 10),
                    Row(
                      children: [
                        Expanded(
                          child: TextField(
                            controller: _cityCtrl,
                            decoration: const InputDecoration(labelText: 'City / Village *', border: OutlineInputBorder()),
                          ),
                        ),
                        const SizedBox(width: 8),
                        Expanded(
                          child: TextField(
                            controller: _upiCtrl,
                            decoration: const InputDecoration(labelText: 'UPI ID (QR)', border: OutlineInputBorder()),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _gstinCtrl,
                      textCapitalization: TextCapitalization.characters,
                      maxLength: 15,
                      decoration: const InputDecoration(labelText: 'GSTIN (Optional)', counterText: '', border: OutlineInputBorder()),
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _regEmailCtrl,
                      keyboardType: TextInputType.emailAddress,
                      decoration: const InputDecoration(labelText: 'Email Address *', border: OutlineInputBorder()),
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _regPwdCtrl,
                      obscureText: _hidePwd,
                      decoration: InputDecoration(
                        labelText: 'Create Password (min 6 chars) *',
                        border: const OutlineInputBorder(),
                        suffixIcon: IconButton(
                          icon: Icon(_hidePwd ? Icons.visibility : Icons.visibility_off),
                          onPressed: () => setState(() => _hidePwd = !_hidePwd),
                        ),
                      ),
                    ),
                    const SizedBox(height: 14),
                    FilledButton(
                      onPressed: _busy ? null : _submitRegister,
                      style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                      child: _busy
                          ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                          : const Text('Launch Free Business Workspace', style: TextStyle(fontSize: 15)),
                    ),
                  ],
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
