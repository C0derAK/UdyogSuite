import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:udyog_mobile/main.dart';
import 'package:udyog_mobile/theme/udyog_theme_controller.dart';

void main() {
  testWidgets('Udyog mobile app renders sign-in screen', (WidgetTester tester) async {
    final themeCtrl = UdyogThemeController();

    await tester.pumpWidget(UdyogApp(themeCtrl: themeCtrl));
    await tester.pumpAndSettle();

    expect(find.text('Udyog Mobile Sign In'), findsOneWidget);
    expect(find.byType(TextField), findsNWidgets(2));
  });
}
