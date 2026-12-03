using System.Text.Json.Nodes;
using ServerCloud.Api.Infrastructure.Persistence;

namespace ServerCloud.Api.Modules.Dashboard;

/// <summary>Portal Cloud, ringkasan manajemen, performa outlet, dan notifikasi.</summary>
public static class CloudDashboardEndpoints
{
    public static IEndpointRouteBuilder MapCloudDashboard(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/cloud-info", async (CloudStateStore store) => Results.Ok(await store.ReadAsync(state =>
        {
            var outlets = Items(state, "outlets").Where(x => x?["status"]?.GetValue<string>() != "Arsip").ToArray();
            var online = outlets.Count(x => x?["isOnline"]?.GetValue<bool>() == true);
            return new { brand = "Klinik Group", subtitle = "Server pusat (VPS)", mode = "cloud", connectionText = $"{online}/{outlets.Length} outlet online", connectionStatus = online == outlets.Length ? "ok" : "warn" };
        })));

        app.MapGet("/api/menu", async (CloudStateStore store) => Results.Ok(await store.ReadAsync(state => state["menuGroups"] ?? new JsonArray())));

        app.MapGet("/api/dashboard", async (CloudStateStore store) => Results.Ok(await store.ReadAsync(state =>
        {
            var outlets = Items(state, "outlets").Where(x => x?["status"]?.GetValue<string>() != "Arsip").ToArray();
            var online = outlets.Count(x => x?["isOnline"]?.GetValue<bool>() == true);
            var visits = outlets.Sum(x => x?["todayVisits"]?.GetValue<int>() ?? 0);
            var revenue = outlets.Sum(x => x?["todayRevenueMillions"]?.GetValue<decimal>() ?? 0m);
            var pending = outlets.Sum(x => x?["pendingSyncCount"]?.GetValue<int>() ?? 0);
            return new
            {
                stats = new[] { new { label = "Outlet online", value = $"{online} dari {outlets.Length}" }, new { label = "Kunjungan hari ini", value = visits.ToString() }, new { label = "Pendapatan hari ini", value = $"Rp {revenue:0.0} jt".Replace('.', ',') }, new { label = "Data menunggu sinkron", value = pending.ToString() } },
                outlets, recentSyncLogs = Items(state, "syncLogs").Take(40).ToArray(), inventoryItems = Items(state, "inventoryItems").ToArray(),
                stockRequests = Items(state, "stockRequests").ToArray(), journalEntries = Items(state, "journalEntries").ToArray(),
                doctorFees = Items(state, "doctorFees").ToArray(), bpjsClaims = Items(state, "bpjsClaims").ToArray(), unreadNotifications = Items(state, "notifications").Count(x => x?["isRead"]?.GetValue<bool>() != true)
            };
        })));

        app.MapGet("/api/dashboard/summary", async (CloudStateStore store) => Results.Ok(await store.ReadAsync(state =>
        {
            var outlets = Items(state, "outlets").Where(x => x?["status"]?.GetValue<string>() != "Arsip").ToArray();
            return new { outlets, syncLogs = Items(state, "syncLogs").Take(15).ToArray(), actionItems = new[] { new { label = "Permintaan Stok Cabang", count = Items(state, "stockRequests").Count(x => x?["status"]?.GetValue<string>() != "Dikirim ke Cabang"), route = "/inventory/mutasi-antar-outlet", severity = "warn" }, new { label = "Approval Purchase Order", count = Items(state, "purchaseOrders").Count(x => x?["status"]?.GetValue<string>() == "Menunggu Approval"), route = "/purchasing/purchase-order", severity = "warn" } }, unreadNotifications = Items(state, "notifications").Count(x => x?["isRead"]?.GetValue<bool>() != true) };
        })));

        app.MapGet("/api/dashboard/performance", async (HttpContext context, CloudStateStore store) => Results.Ok(await store.ReadAsync(state =>
        {
            var range = context.Request.Query["range"].ToString(); var factor = range == "30d" ? 28.5m : range == "7d" ? 6.8m : 1m;
            var rows = Items(state, "outlets").Where(x => x?["status"]?.GetValue<string>() != "Arsip").Select(x =>
            {
                var visits = (int)Math.Round((x?["todayVisits"]?.GetValue<int>() ?? 0) * factor); var revenue = Math.Round((x?["todayRevenueMillions"]?.GetValue<decimal>() ?? 0) * factor, 2);
                return new { outletId = x?["outletId"]?.GetValue<string>(), name = x?["name"]?.GetValue<string>(), type = x?["type"]?.GetValue<string>(), visits, revenueMillions = revenue, avgTicketRp = visits == 0 ? 0 : Math.Round(revenue * 1_000_000m / visits), operationalRate = x?["type"]?.GetValue<string>() == "Apotek" ? "96% Resep Terpenuhi" : "92% Operasional" , isOnline = x?["isOnline"]?.GetValue<bool>() ?? false };
            }).ToArray();
            return new { range = string.IsNullOrEmpty(range) ? "today" : range, rows };
        })));

        app.MapGet("/api/notifications", async (CloudStateStore store) => Results.Ok(await store.ReadAsync(state => Items(state, "notifications").ToArray())));
        app.MapPut("/api/notifications/{id}/read", async (string id, CloudStateStore store) => Results.Ok(await store.WriteAsync(state => { var item = Items(state, "notifications").Select(x => x?.AsObject()).FirstOrDefault(x => x?["id"]?.GetValue<string>() == id); if (item is not null) item["isRead"] = true; return item ?? new JsonObject(); })));
        app.MapPost("/api/notifications/read-all", async (CloudStateStore store) => Results.Ok(await store.WriteAsync(state => { foreach (var item in Items(state, "notifications").Select(x => x?.AsObject()).Where(x => x is not null)) item!["isRead"] = true; return new { success = true }; })));
        return app;
    }

    private static JsonArray Items(JsonObject state, string name) => state[name] as JsonArray ?? new JsonArray();
}
