// A small client for ASP.NET SignalR 2 (the server's /signalr, AdminLive.cs): the classic protocol, not ASP.NET Core's.
//   negotiate -> connect (WebSockets, or long polling when WebSockets can't) -> wait for the server's "initialized" -> start
//   server -> app: {"C": cursor, "M": [{"H": hub, "M": method, "A": [args]}]}, "{}" keep-alives every 10 s
//   app -> server: {"H": hub, "M": method, "A": [args], "I": n}, answered by {"I": n, "R": result} or {"I": n, "E": error}
// Any drop -> a fresh connection after a growing pause (1, 2, 5, 10, 20, 30 s); the app asks the hub for what it missed (hello).
import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math';

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';

enum LiveState { off, connecting, live, waiting }

class HubError implements Exception {
  final String message;
  final int status;
  HubError(this.message, [this.status = 0]);
  @override
  String toString() => message;
}

class HubConnection {
  final String base; // https://sellybot.online
  final String hub; // "admin"
  final Dio dio; // with the cookie manager
  final Future<String> Function() cookies; // for the WebSocket's Cookie header
  final void Function(String method, List args) onMessage;
  /// called once connected (first time and after every new connection)
  final Future<void> Function()? onConnected;
  /// 401/403 from the server: return true if the sign-in was renewed (then it connects again right away)
  final Future<bool> Function()? onAuthFailed;
  final bool allowWebSockets;

  HubConnection({required this.base, required this.hub, required this.dio, required this.cookies, required this.onMessage, this.onConnected, this.onAuthFailed, this.allowWebSockets = true});

  final state = ValueNotifier<LiveState>(LiveState.off);
  String transport = '';
  String? lastError;

  bool _wanted = false;
  int _gen = 0; // each connection attempt; a stale one stops itself
  int _tries = 0;
  Timer? _retry, _watch;
  WebSocket? _ws;
  String? _token, _messageId, _groups;
  DateTime _lastHeard = DateTime.now();
  Duration _keepAlive = const Duration(seconds: 20);
  int _invokeId = 0;
  final _pending = <String, Completer<dynamic>>{};
  Completer<void>? _initialized;

  String get _cd => Uri.encodeComponent(jsonEncode([{'name': hub}]));
  String _qs(String tr) => 'transport=$tr&clientProtocol=2.1&connectionToken=${Uri.encodeComponent(_token ?? '')}&connectionData=$_cd';

  void start() {
    if (_wanted) return;
    _wanted = true;
    _tries = 0;
    _connect();
  }

  Future<void> stop() async {
    _wanted = false;
    _gen++;
    _retry?.cancel();
    _watch?.cancel();
    final tr = transport, tok = _token;
    await _drop();
    state.value = LiveState.off;
    if (tok != null && tr.isNotEmpty) {
      try {
        await dio.post('$base/signalr/abort?${_qs(tr)}', options: Options(contentType: Headers.formUrlEncodedContentType, receiveTimeout: const Duration(seconds: 5)));
      } catch (_) {}
    }
  }

  /// a fresh connection now (the app came back to the front, the network changed)
  void kick() {
    if (!_wanted) return;
    if (state.value == LiveState.live && DateTime.now().difference(_lastHeard) < const Duration(seconds: 25)) return;
    _tries = 0;
    _retry?.cancel();
    _connect();
  }

  Future<void> _drop() async {
    final ws = _ws;
    _ws = null;
    try {
      await ws?.close();
    } catch (_) {}
    for (final c in _pending.values) {
      if (!c.isCompleted) c.completeError(HubError('الاتصال المباشر اتقطع.'));
    }
    _pending.clear();
  }

  void _later([String? why]) {
    if (!_wanted) return;
    lastError = why ?? lastError;
    state.value = LiveState.waiting;
    const steps = [1, 2, 5, 10, 20, 30];
    final s = steps[min(_tries, steps.length - 1)] + Random().nextInt(2);
    _tries++;
    _retry?.cancel();
    _retry = Timer(Duration(seconds: s), _connect);
  }

  Future<void> _connect() async {
    if (!_wanted) return;
    final gen = ++_gen;
    _watch?.cancel();
    await _drop();
    state.value = LiveState.connecting;
    _messageId = null;
    _groups = null;
    try {
      final neg = await dio.get('$base/signalr/negotiate?clientProtocol=2.1&connectionData=$_cd', options: Options(validateStatus: (_) => true, receiveTimeout: const Duration(seconds: 20)));
      if (gen != _gen) return;
      if (neg.statusCode == 401 || neg.statusCode == 403) {
        if (onAuthFailed != null && await onAuthFailed!()) {
          if (gen == _gen) _connect();
          return;
        }
        _wanted = false;
        state.value = LiveState.off;
        lastError = 'سجّل دخول تاني.';
        return;
      }
      if (neg.statusCode != 200) throw HubError('negotiate ${neg.statusCode}', neg.statusCode ?? 0);
      final n = neg.data is String ? jsonDecode(neg.data as String) as Map : neg.data as Map;
      _token = n['ConnectionToken'] as String?;
      final ka = (n['KeepAliveTimeout'] as num?)?.toDouble();
      _keepAlive = Duration(milliseconds: ((ka ?? 20) * 1000).round());
      final tryWs = allowWebSockets && n['TryWebSockets'] == true;
      var ok = false;
      if (tryWs) ok = await _openWebSocket(gen);
      if (!ok && gen == _gen) ok = await _openLongPolling(gen);
      if (gen != _gen) return;
      if (!ok) throw HubError(lastError ?? 'connect');
      // started
      final st = await dio.get('$base/signalr/start?${_qs(transport)}', options: Options(validateStatus: (_) => true, receiveTimeout: const Duration(seconds: 20)));
      final sd = st.data is String ? jsonDecode(st.data as String) : st.data;
      if (st.statusCode != 200 || (sd is Map && sd['Response'] != 'started')) throw HubError('start ${st.statusCode}');
      if (gen != _gen) return;
      _tries = 0;
      lastError = null;
      _lastHeard = DateTime.now();
      state.value = LiveState.live;
      _watch = Timer.periodic(const Duration(seconds: 5), (_) {
        // no keep-alive for longer than the server's timeout: the connection is gone even if the socket doesn't say so
        if (gen == _gen && transport == 'webSockets' && DateTime.now().difference(_lastHeard) > _keepAlive + const Duration(seconds: 5)) {
          _later('keep-alive');
          _drop();
        }
      });
      if (onConnected != null) {
        try {
          await onConnected!();
        } catch (e) {
          debugPrint('hub onConnected: $e');
        }
      }
    } catch (e) {
      if (gen != _gen) return;
      _later(e.toString());
    }
  }

  Future<bool> _openWebSocket(int gen) async {
    try {
      _initialized = Completer<void>();
      final url = '${base.replaceFirst(RegExp('^http'), 'ws')}/signalr/connect?${_qs('webSockets')}';
      final ws = await WebSocket.connect(url, headers: {'Cookie': await cookies(), 'X-Requested-With': 'fetch'}).timeout(const Duration(seconds: 10));
      if (gen != _gen) {
        await ws.close();
        return false;
      }
      _ws = ws;
      transport = 'webSockets';
      ws.pingInterval = const Duration(seconds: 25);
      ws.listen((data) {
        if (gen != _gen) return;
        _lastHeard = DateTime.now();
        if (data is String && data.isNotEmpty) _handle(data);
      }, onDone: () {
        if (gen == _gen && _wanted) _later('closed ${ws.closeCode ?? ''}');
      }, onError: (e) {
        if (gen == _gen && _wanted) _later('ws $e');
      }, cancelOnError: true);
      await _initialized!.future.timeout(const Duration(seconds: 8));
      return true;
    } catch (e) {
      lastError = 'ws: $e';
      await _drop();
      return false;
    }
  }

  Future<bool> _openLongPolling(int gen) async {
    try {
      transport = 'longPolling';
      _initialized = Completer<void>();
      final r = await dio.post('$base/signalr/connect?${_qs('longPolling')}', options: Options(contentType: Headers.formUrlEncodedContentType, validateStatus: (_) => true, receiveTimeout: const Duration(seconds: 30)));
      if (r.statusCode != 200) throw HubError('lp connect ${r.statusCode}', r.statusCode ?? 0);
      _handleAny(r.data);
      await _initialized!.future.timeout(const Duration(seconds: 8));
      unawaited(_poll(gen));
      return true;
    } catch (e) {
      lastError = 'lp: $e';
      return false;
    }
  }

  Future<void> _poll(int gen) async {
    var fails = 0;
    while (_wanted && gen == _gen) {
      try {
        final body = 'messageId=${Uri.encodeComponent(_messageId ?? '')}${_groups != null ? '&groupsToken=${Uri.encodeComponent(_groups!)}' : ''}';
        final r = await dio.post('$base/signalr/poll?${_qs('longPolling')}', data: body,
            options: Options(contentType: Headers.formUrlEncodedContentType, validateStatus: (_) => true, receiveTimeout: const Duration(seconds: 120)));
        if (gen != _gen) return;
        if (r.statusCode != 200) {
          if (++fails >= 2) {
            _later('poll ${r.statusCode}');
            return;
          }
          await Future.delayed(const Duration(seconds: 1));
          continue;
        }
        fails = 0;
        _lastHeard = DateTime.now();
        _handleAny(r.data);
      } catch (e) {
        if (gen != _gen) return;
        if (++fails >= 2) {
          _later('poll $e');
          return;
        }
        await Future.delayed(const Duration(seconds: 2));
      }
    }
  }

  void _handleAny(dynamic data) {
    if (data is String) {
      if (data.isNotEmpty) _handle(data);
    } else if (data is Map) {
      _handleMap(data);
    }
  }

  void _handle(String text) {
    try {
      final m = jsonDecode(text);
      if (m is Map) _handleMap(m);
    } catch (_) {}
  }

  void _handleMap(Map m) {
    if (m.isEmpty) return; // keep-alive
    if (m['S'] == 1 && _initialized != null && !_initialized!.isCompleted) _initialized!.complete();
    if (m['C'] is String) _messageId = m['C'] as String;
    if (m['G'] is String) _groups = m['G'] as String;
    if (m['I'] != null && (m.containsKey('R') || m.containsKey('E') || !m.containsKey('M'))) {
      final c = _pending.remove(m['I'].toString());
      if (c != null && !c.isCompleted) {
        if (m['E'] != null) {
          c.completeError(HubError(m['E'].toString()));
        } else {
          c.complete(m['R']);
        }
      }
    }
    final list = m['M'];
    if (list is List) {
      for (final x in list) {
        if (x is Map && x['M'] is String) {
          try {
            onMessage(x['M'] as String, x['A'] is List ? x['A'] as List : const []);
          } catch (e) {
            debugPrint('hub message: $e');
          }
        }
      }
    }
    if (m['T'] == 1 || m['D'] == 1) {
      // the server asks for a new connection
      _later('server asked');
      _drop();
    }
  }

  /// calls a hub method; the answer (R) or a HubError
  Future<dynamic> invoke(String method, [List args = const []]) async {
    if (state.value != LiveState.live) throw HubError('مش متصل');
    final id = (_invokeId++).toString();
    final c = Completer<dynamic>();
    _pending[id] = c;
    final msg = jsonEncode({'H': hub, 'M': method, 'A': args, 'I': id});
    if (transport == 'webSockets') {
      final ws = _ws;
      if (ws == null) throw HubError('مش متصل');
      ws.add(msg);
    } else {
      final r = await dio.post('$base/signalr/send?${_qs('longPolling')}', data: 'data=${Uri.encodeComponent(msg)}',
          options: Options(contentType: Headers.formUrlEncodedContentType, validateStatus: (_) => true));
      if (r.statusCode != 200) {
        _pending.remove(id);
        throw HubError('send ${r.statusCode}');
      }
      _handleAny(r.data);
    }
    return c.future.timeout(const Duration(seconds: 20), onTimeout: () {
      _pending.remove(id);
      throw HubError('مفيش رد');
    });
  }
}
