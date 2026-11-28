import Flutter
import UIKit
import UserNotifications

// Sellybot's iPhone app.
// "sellybot/push" (lib/core/push.dart):
//   Dart -> here: "register" asks Apple for this phone's push token; "launchRoute" = the push that opened the app (if any)
//   here -> Dart: "token" (hex) once Apple gives it; "tap" with the route of a push tapped while the app runs
// A push that arrives while the app is open isn't shown: the live connection (SignalR) shows the same thing already.
@main
@objc class AppDelegate: FlutterAppDelegate, FlutterImplicitEngineDelegate {
  var pushChannel: FlutterMethodChannel?
  var launchRoute: String?

  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    UNUserNotificationCenter.current().delegate = self
    if let push = launchOptions?[.remoteNotification] as? [AnyHashable: Any], let route = push["route"] as? String {
      launchRoute = route
    }
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  func didInitializeImplicitFlutterEngine(_ engineBridge: FlutterImplicitEngineBridge) {
    GeneratedPluginRegistrant.register(with: engineBridge.pluginRegistry)
    guard let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "SellybotPush") else { return }
    let channel = FlutterMethodChannel(name: "sellybot/push", binaryMessenger: registrar.messenger())
    channel.setMethodCallHandler { [weak self] call, result in
      switch call.method {
      case "register":
        DispatchQueue.main.async { UIApplication.shared.registerForRemoteNotifications() }
        result(nil)
      case "launchRoute":
        result(self?.launchRoute)
        self?.launchRoute = nil
      default:
        result(FlutterMethodNotImplemented)
      }
    }
    pushChannel = channel
  }

  override func application(_ application: UIApplication, didRegisterForRemoteNotificationsWithDeviceToken deviceToken: Data) {
    let hex = deviceToken.map { String(format: "%02x", $0) }.joined()
    pushChannel?.invokeMethod("token", arguments: hex)
    super.application(application, didRegisterForRemoteNotificationsWithDeviceToken: deviceToken)
  }

  override func userNotificationCenter(
    _ center: UNUserNotificationCenter,
    didReceive response: UNNotificationResponse,
    withCompletionHandler completionHandler: @escaping () -> Void
  ) {
    let request = response.notification.request
    if request.trigger is UNPushNotificationTrigger, let route = request.content.userInfo["route"] as? String {
      if let channel = pushChannel {
        channel.invokeMethod("tap", arguments: route)
      } else {
        launchRoute = route
      }
      completionHandler()
      return
    }
    super.userNotificationCenter(center, didReceive: response, withCompletionHandler: completionHandler)
  }

  override func userNotificationCenter(
    _ center: UNUserNotificationCenter,
    willPresent notification: UNNotification,
    withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void
  ) {
    if notification.request.trigger is UNPushNotificationTrigger {
      completionHandler([])
      return
    }
    super.userNotificationCenter(center, willPresent: notification, withCompletionHandler: completionHandler)
  }
}
