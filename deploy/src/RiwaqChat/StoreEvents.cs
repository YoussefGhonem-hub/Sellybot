// What's new for a store owner, as notifications on the merchant's phone app (mobile-app/app, lib/merchant):
//   - StoreEvents.Fire(...) is called where the thing happens (a new order, a customer who needs the owner, a reply from support, ...)
//     and keeps a row in dbo.StoreEvents
//   - the app reads them through api/app.ashx?action=events&since=<cursor> (the Android check every 15 minutes), through the SignalR
//     hub "store" while it is open (StoreLive.cs), and an iPhone gets them through Apple's push service (Apns.cs)
// SKELETON (main session, 2026-11-28): the kinds, Fire, Since and Result are fixed; the bodies are being written.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public static class StoreEvents
    {
        // the kinds an owner picks from in the app (الإعدادات > الإشعارات); every event has one
        //   order    🛒 أوردرات جديدة            handoff  🙋 زبون محتاجك           chat   💬 رسايل الزباين
        //   pay      💳 مدفوعات وتحويلات         ship     🚚 شحن ومرتجعات          support 🎧 رد الإدارة والدعم
        //   wa       📵 الواتساب اتفصل            plan     💎 الباقة والإيجار         store  🛍️ «متجري» وحاجات تانية
        public static readonly string[] Kinds = { "order", "handoff", "chat", "pay", "ship", "support", "wa", "plan", "store" };

        public static void Ensure(SqlConnection c) { }

        public class Result
        {
            public string Cursor = ""; public List<Dictionary<string, object>> Events = new List<Dictionary<string, object>>(); public Dictionary<string, object> Badges;
            public Dictionary<string, object> Json() { return new Dictionary<string, object> { { "cursor", Cursor }, { "events", Events }, { "badges", Badges } }; }
        }

        // one event for a store: kind (one of Kinds), title and body as the notification shows them, route = the app's screen
        // (e.g. "/m/orders/12"); key = the same thing never notified twice (null = a new key)
        public static void Fire(SqlConnection c, int storeId, string kind, string title, string body, string route, string key = null) { }

        // what came since the cursor (nothing for a missing or old cursor: the app starts from now), oldest first, with the badges
        public static Result Since(SqlConnection c, StoreInfo s, string since) { return new Result { Badges = StoreApp.Badges(c, s) }; }
    }
}
