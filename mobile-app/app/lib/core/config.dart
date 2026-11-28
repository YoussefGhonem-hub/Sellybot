// Where the app talks to. A test build points elsewhere with
//   flutter run --dart-define=SB_BASE=http://localhost:5960
// (on the Android emulator, run `adb reverse tcp:5960 tcp:5960` first so its localhost reaches this computer).
class Config {
  static const base = String.fromEnvironment('SB_BASE', defaultValue: 'https://sellybot.online');
  static String get api => '$base/api/';
  static bool get isLocal => base.startsWith('http://');
}
