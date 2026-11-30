// A Sellybot web page inside the app, with the app's own cookies (Facebook linking from the admin page, «ادخل كصاحب المتجر»
// on the dashboard until the merchant part of the app exists). Other sites open in the phone's browser.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:webview_flutter/webview_flutter.dart';
import 'package:webview_flutter_android/webview_flutter_android.dart';
import 'package:webview_flutter_wkwebview/webview_flutter_wkwebview.dart';

import '../core/config.dart';
import 'kit.dart';

/// opens [url] (a full address or a path on Sellybot like "dashboard.html") inside the app
void openWeb(BuildContext context, String url, String title) {
  context.push(Uri(path: '/web', queryParameters: {'url': url, 'title': title}).toString());
}

class WebScreen extends StatefulWidget {
  final String url, title;
  const WebScreen({super.key, required this.url, required this.title});
  @override
  State<WebScreen> createState() => _WebScreenState();
}

class _WebScreenState extends State<WebScreen> {
  WebViewController? c;
  int progress = 0;
  String? error;

  String get full => widget.url.startsWith('http') ? widget.url : '${Config.base}/${widget.url.replaceFirst(RegExp('^/'), '')}';

  @override
  void initState() {
    super.initState();
    _start();
  }

  Future<void> _start() async {
    try {
      // the app's cookies go to the web view first, so the page opens signed in
      final cm = WebViewCookieManager();
      final uri = Uri.parse(Config.base);
      for (final ck in await Api.I.jar.loadForRequest(Uri.parse('${Config.base}/'))) {
        await cm.setCookie(WebViewCookie(name: ck.name, value: ck.value, domain: uri.host, path: ck.path ?? '/'));
      }
      // videos (the reels, lib/ui/reels.dart) play in the page and may start by themselves, muted
      final params = WebViewPlatform.instance is WebKitWebViewPlatform
          ? WebKitWebViewControllerCreationParams(allowsInlineMediaPlayback: true, mediaTypesRequiringUserAction: const <PlaybackMediaTypes>{})
          : const PlatformWebViewControllerCreationParams();
      final ctl = WebViewController.fromPlatformCreationParams(params);
      final android = ctl.platform;
      if (android is AndroidWebViewController) await android.setMediaPlaybackRequiresUserGesture(false);
      ctl
        ..setJavaScriptMode(JavaScriptMode.unrestricted)
        ..setNavigationDelegate(NavigationDelegate(
          onProgress: (p) => mounted ? setState(() => progress = p) : null,
          onWebResourceError: (e) {
            if (e.isForMainFrame == true && mounted) setState(() => error = 'الصفحة مافتحتش. اتأكد من الإنترنت وجرّب تاني.');
          },
        ));
      await ctl.loadRequest(Uri.parse(full));
      if (mounted) setState(() => c = ctl);
    } catch (e) {
      if (mounted) setState(() => error = 'الصفحة مافتحتش.');
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: Text(widget.title),
        actions: [
          IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: () => c?.reload()),
          IconButton(tooltip: 'افتح في المتصفح', icon: const Icon(Icons.open_in_new_rounded), onPressed: () => openUrl(context, full)),
        ],
        bottom: progress > 0 && progress < 100 ? PreferredSize(preferredSize: const Size.fromHeight(2), child: LinearProgressIndicator(value: progress / 100, minHeight: 2)) : null,
      ),
      body: error != null
          ? ErrorState(message: error!, onRetry: () {
              setState(() => error = null);
              c == null ? _start() : c!.reload();
            })
          : c == null
              ? const Center(child: CircularProgressIndicator())
              : WebViewWidget(controller: c!),
    );
  }
}
