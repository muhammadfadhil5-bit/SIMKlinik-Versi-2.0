using System.Security.Cryptography;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ServerCloud.Api.Infrastructure.Persistence;
using ServerCloud.Api.Modules.Shared.Contracts;

namespace ServerCloud.Api.Modules.Sinkronisasi;

/// <summary>Endpoint /api/sync/* yang mempertahankan kontrak server cabang SimFaskes.</summary>
public static class CloudSyncEndpoints
{
    private static readonly string[] Topics = ["akun", "obat", "dokter", "tarif", "promo", "transfer", "outlet"];

    public static IEndpointRouteBuilder MapCloudSync(this IEndpointRouteBuilder app)
    {
        app.Map("/ws/sync", async (HttpContext context, CloudStateStore store) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("Endpoint ini hanya menerima WebSocket.");
                return;
            }

            var outletId = context.Request.Query["outletId"].ToString();
            var outletName = context.Request.Query["outletName"].ToString();
            var check = await store.ReadAsync(state =>
            {
                var outlet = FindOutlet(state, outletId, outletName);
                return (outlet, reject: ValidateOutlet(outlet, context));
            });
            if (check.outlet is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("Cabang tidak dikenal di pusat.");
                return;
            }
            if (check.reject is not null)
            {
                await check.reject.ExecuteAsync(context);
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var masterVersion = await store.ReadAsync(Version);
            var hello = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
            {
                type = "hello", masterVersion, topics = Topics
            }));
            await socket.SendAsync(hello, WebSocketMessageType.Text, true, context.RequestAborted);

            // Koneksi dibiarkan terbuka agar cabang dapat mendeteksi putusnya pusat.
            // Pesan status dari cabang tidak perlu dibalas; status normal tetap dikirim
            // melalui POST /api/sync/status supaya dashboard pusat tercatat konsisten.
            var buffer = new byte[4096];
            try
            {
                while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
                {
                    var message = await socket.ReceiveAsync(buffer, context.RequestAborted);
                    if (message.MessageType == WebSocketMessageType.Close)
                    {
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Cabang menutup koneksi.", CancellationToken.None);
                        break;
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (WebSocketException) { }
        });

        app.MapPost("/api/sync/status", async (SyncStatusRequest request, HttpContext context, CloudStateStore store) =>
        {
            return await store.WriteAsync(state =>
            {
                var outlet = FindOutlet(state, request.OutletId, request.OutletName);
                var rejected = ValidateOutlet(outlet, context);
                if (rejected is not null) return rejected;
                if (outlet is null) return Results.Ok(new { success = true, masterVersion = Version(state), outlet = (object?)null });

                outlet["isOnline"] = request.IsOnline;
                outlet["connectionLabel"] = request.IsOnline ? "Online" : "Offline";
                outlet["connectionStatus"] = request.IsOnline ? "ok" : "bad";
                outlet["pendingSyncCount"] = request.PendingCount;
                outlet["lastSync"] = request.IsOnline ? "Baru saja" : "Terputus (Offline)";
                outlet["satuSehatLabel"] = request.PendingCount > 0 ? $"{request.PendingCount} antre" : "Terkirim";
                outlet["satuSehatStatus"] = request.PendingCount > 0 ? "warn" : "ok";
                outlet["bpjsStatus"] = request.IsOnline ? "ok" : "warn";
                outlet["bpjsLabel"] = BpjsLabel(outlet, request.IsOnline);
                UpdateUsersSync(state, outlet, request.IsOnline);
                return Results.Ok(new { success = true, masterVersion = Version(state), outlet = SafeOutlet(outlet) });
            });
        });

        app.MapPost("/api/sync/push", async (SyncPushRequest request, HttpContext context, CloudStateStore store) =>
        {
            return await store.WriteAsync(state =>
            {
                var outlet = FindOutlet(state, request.OutletId, request.OutletName);
                var rejected = ValidateOutlet(outlet, context);
                if (rejected is not null) return rejected;
                var items = request.Items ?? [];
                if (outlet is null) return Results.Ok(new { acceptedIds = items.Select(x => x.Id), masterVersion = Version(state), outlet = (object?)null });

                outlet["isOnline"] = true; outlet["connectionLabel"] = "Online"; outlet["connectionStatus"] = "ok";
                outlet["lastSync"] = "Baru saja"; outlet["pendingSyncCount"] = 0; outlet["satuSehatLabel"] = "Terkirim";
                outlet["satuSehatStatus"] = "ok"; outlet["bpjsStatus"] = "ok"; outlet["bpjsLabel"] = BpjsLabel(outlet, true);
                var processed = Array(state, "processedSyncIds");
                var known = processed.Select(x => x?.GetValue<string>()).Where(x => x is not null).ToHashSet(StringComparer.Ordinal);
                var logs = Array(state, "syncLogs");
                foreach (var item in items)
                {
                    if (!string.IsNullOrWhiteSpace(item.Id) && !known.Add(item.Id)) continue;
                    if (!string.IsNullOrWhiteSpace(item.Id)) processed.Add(item.Id);
                    if (ProcessSpecialDelivery(state, outlet, item))
                    {
                        AppendSyncLog(logs, item, outlet, "Tersinkron");
                        continue;
                    }
                    if (item.EntityType is "Pendaftaran" or "Kunjungan" or "Penjualan" or "Rawat Jalan" or "Rawat Inap")
                        outlet["todayVisits"] = (outlet["todayVisits"]?.GetValue<int>() ?? 0) + 1;
                    if (item.AmountMillions != 0)
                    {
                        var revenue = outlet["todayRevenueMillions"]?.GetValue<decimal>() ?? 0m;
                        outlet["todayRevenueMillions"] = Math.Max(0, revenue + item.AmountMillions);
                    }
                    AppendSyncLog(logs, item, outlet, "Tersinkron");
                }
                while (processed.Count > 5000) processed.RemoveAt(0);
                while (logs.Count > 250) logs.RemoveAt(logs.Count - 1);
                UpdateUsersSync(state, outlet, true);
                return Results.Ok(new { acceptedIds = items.Select(x => x.Id), masterVersion = Version(state), outlet = SafeOutlet(outlet) });
            });
        });

        app.MapGet("/api/sync/pull", async (HttpContext context, CloudStateStore store) =>
        {
            var outletId = context.Request.Query["outletId"].ToString();
            var outletName = context.Request.Query["outletName"].ToString();
            var since = int.TryParse(context.Request.Query["sejakVersi"], out var parsed) ? parsed : 0;
            return await store.ReadAsync(state =>
            {
                var outlet = FindOutlet(state, outletId, outletName);
                var rejected = ValidateOutlet(outlet, context);
                if (rejected is not null) return rejected;
                if (outlet is null) return Results.NotFound(new { message = "Cabang tidak dikenal di pusat. Periksa Outlet:ErpId / ErpNama." });
                var master = Version(state);
                var full = since <= 0 || since > master;
                var outletLabel = outlet["name"]?.GetValue<string>() ?? "";
                var outletKey = outlet["outletId"]?.GetValue<string>() ?? "";
                var users = Array(state, "users").Where(node => BelongsTo(node?.AsObject(), outletLabel)).Select(SafeUser).ToArray();
                var doctors = DoctorMasters(state)
                    .Where(node => BelongsTo(node, outletLabel))
                    .ToArray();
                var schedules = Array(state, "schedules")
                    .Where(node => BelongsTo(node?.AsObject(), outletLabel)
                        && (node?["role"]?.GetValue<string>() ?? "").Contains("Dokter", StringComparison.OrdinalIgnoreCase))
                    .Select(node => node!.DeepClone())
                    .ToArray();
                var transfers = Array(state, "stockTransfers").Where(node => string.Equals(node?["outletId"]?.GetValue<string>(), outletKey, StringComparison.OrdinalIgnoreCase)).ToArray();
                var requests = Array(state, "stockRequests").Where(node => string.Equals(node?["outletId"]?.GetValue<string>(), outletKey, StringComparison.OrdinalIgnoreCase)).ToArray();
                var type = outlet["type"]?.GetValue<string>() ?? "";
                var scope = outlet["serviceScope"]?.GetValue<string>() ?? (type.Contains("Apotek") ? "APOTEK" : type.Contains("Rawat Jalan") && !type.Contains("Rawat Inap") ? "RJ_ONLY" : "RI_RJ");
                return Results.Ok(new
                {
                    masterVersion = master, full, sections = Topics, outletType = type, serviceScope = scope,
                    outlet = SafeOutlet(outlet), outletUsers = users, inventory = Array(state, "inventoryItems"),
                    doctors, schedules,
                    approvedTransfers = Array(state, "approvedTransfers").Where(node => string.Equals(node?["outletId"]?.GetValue<string>(), outletKey, StringComparison.OrdinalIgnoreCase)).ToArray(),
                    stockRequests = requests, templateModules = Array(state, "outletTemplates").FirstOrDefault(x => string.Equals(x?["outletType"]?.GetValue<string>(), type, StringComparison.OrdinalIgnoreCase))?["modules"] ?? new JsonArray(),
                    tariffs = Array(state, "systemTariffs"), promos = Array(state, "promosPackages"), transfers
                });
            });
        });
        return app;
    }

    private static JsonArray Array(JsonObject state, string name) => state[name] as JsonArray ?? (state[name] = new JsonArray()).AsArray();
    private static IEnumerable<JsonObject> DoctorMasters(JsonObject state)
    {
        var users = Array(state, "users").Select(x => x?.AsObject())
            .Where(x => (x?["role"]?.GetValue<string>() ?? "").Contains("Dokter", StringComparison.OrdinalIgnoreCase))
            .Select(x => SafeUser(x));
        var employees = Array(state, "employees").Select(x => x?.AsObject())
            .Where(x => $"{x?["role"]?.GetValue<string>()} {x?["position"]?.GetValue<string>()}".Contains("Dokter", StringComparison.OrdinalIgnoreCase))
            .Select(x => new JsonObject
            {
                ["id"] = x?["id"]?.GetValue<string>(), ["name"] = x?["name"]?.GetValue<string>(),
                ["nik"] = x?["nik"]?.GetValue<string>(), ["strNo"] = x?["strNo"]?.GetValue<string>(),
                ["sipNo"] = x?["sipNo"]?.GetValue<string>(), ["specialization"] = x?["position"]?.GetValue<string>(),
                ["outlet"] = x?["outlet"]?.GetValue<string>(),
                ["active"] = !string.Equals(x?["status"]?.GetValue<string>(), "Nonaktif", StringComparison.OrdinalIgnoreCase)
            });
        return users.Concat(employees)
            .GroupBy(x => (x["name"]?.GetValue<string>() ?? "").Split(',')[0].Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First());
    }
    /// <summary>
    /// Kiriman non-transaksi dari cabang. Semua operasi bersifat idempoten: retry jaringan
    /// dengan ID/ref yang sama tidak boleh menggandakan fee, retur, atau pembayaran.
    /// </summary>
    private static bool ProcessSpecialDelivery(JsonObject state, JsonObject outlet, SyncItem item)
    {
        var data = item.Payload;
        var outletId = outlet["outletId"]?.GetValue<string>() ?? "";
        var outletName = outlet["name"]?.GetValue<string>() ?? "";
        switch (item.EntityType)
        {
            case "Audit Log":
                if (data is not null)
                {
                    var audit = data.DeepClone().AsObject(); audit["id"] = item.Id; audit["outletId"] = outletId; audit["outletName"] = outletName;
                    var audits = Array(state, "branchAuditLogs"); audits.Insert(0, audit); while (audits.Count > 10000) audits.RemoveAt(audits.Count - 1);
                }
                return true;
            case "Laporan SIPNAP":
                if (!string.IsNullOrWhiteSpace(Text(data, "bulan")))
                {
                    var reports = Array(state, "sipnapReports");
                    var old = reports.Select(x => x?.AsObject()).FirstOrDefault(x => Text(x, "outletId") == outletId && Text(x, "bulan") == Text(data, "bulan"));
                    var report = data!.DeepClone().AsObject(); report["id"] = item.Id; report["outletId"] = outletId; report["outletName"] = outletName; report["receivedAt"] = Now();
                    if (old is null) reports.Insert(0, report); else reports[reports.IndexOf(old)] = report;
                }
                return true;
            case "Permintaan Stok":
                if (!string.IsNullOrWhiteSpace(Text(data, "reqId")) && !Array(state, "stockRequests").Any(x => Text(x?.AsObject(), "reqId") == Text(data, "reqId")))
                {
                    var request = data!.DeepClone().AsObject(); request["outletId"] = outletId; request["outletName"] = outletName;
                    request["date"] ??= Now(); request["status"] ??= "Menunggu Approval Pusat"; Array(state, "stockRequests").Insert(0, request);
                }
                return true;
            case "Retur ke Pusat":
                ProcessReturn(state, outlet, data); return true;
            case "Jasa Medis":
                ProcessMedicalFee(state, outlet, data, false); return true;
            case "Jasa Medis Batal":
                ProcessMedicalFee(state, outlet, data, true); return true;
            case "Rincian Pembayaran":
                ProcessPaymentLines(state, outlet, data, false); return true;
            case "Rincian Pembayaran Batal":
                ProcessPaymentLines(state, outlet, data, true); return true;
            case "Penilaian Pasien":
                ProcessSurvey(state, outlet, data); return true;
            case "Pemakaian Promo":
                var promo = Array(state, "promosPackages").Select(x => x?.AsObject()).FirstOrDefault(x => Text(x, "id") == Text(data, "promoId"));
                if (promo is not null) promo["quotaUsed"] = Decimal(promo, "quotaUsed", 0) + 1;
                return true;
            default: return false;
        }
    }
    private static void ProcessReturn(JsonObject state, JsonObject outlet, JsonObject? data)
    {
        var returnId = Text(data, "returId"); if (string.IsNullOrWhiteSpace(returnId)) return;
        var returns = Array(state, "returCabang"); if (returns.Any(x => Text(x?.AsObject(), "id") == returnId)) return;
        var rows = data?["items"] as JsonArray ?? new JsonArray(); var accepted = new JsonArray();
        foreach (var node in rows)
        {
            var row = node?.AsObject(); var code = Text(row, "itemCode"); var qty = Number(row, "qty", 0);
            if (string.IsNullOrWhiteSpace(code) || qty <= 0) continue;
            accepted.Add(row!.DeepClone());
            var batches = Array(state, "inventoryBatches");
            var batch = batches.Select(x => x?.AsObject()).FirstOrDefault(x => Text(x, "code") == code && Text(x, "location") == "Retur Cabang" && Text(x, "batchNo") == Text(row, "batchNo"));
            if (batch is null)
            {
                batch = new JsonObject { ["id"] = $"BATCH-{Guid.NewGuid():N}"[..12], ["code"] = code, ["name"] = Text(row, "itemName") ?? code, ["location"] = "Retur Cabang", ["batchNo"] = Text(row, "batchNo") ?? "-", ["expiredDate"] = Text(row, "expiredDate"), ["qty"] = 0, ["status"] = "Tersedia" };
                batches.Insert(0, batch);
            }
            batch["qty"] = Number(batch, "qty", 0) + qty;
        }
        returns.Insert(0, new JsonObject { ["id"] = returnId, ["outletId"] = outlet["outletId"]?.GetValue<string>(), ["outletName"] = outlet["name"]?.GetValue<string>(), ["receivedAt"] = Now(), ["alasan"] = Limit(Text(data, "alasan"), 300), ["oleh"] = Limit(Text(data, "oleh"), 150), ["items"] = accepted, ["status"] = "Diterima (karantina)" });
    }
    private static void ProcessPaymentLines(JsonObject state, JsonObject outlet, JsonObject? data, bool cancelled)
    {
        var reference = Text(data, "ref"); if (string.IsNullOrWhiteSpace(reference)) return;
        var lines = Array(state, "paymentLines"); var outletId = outlet["outletId"]?.GetValue<string>();
        var matching = lines.Select(x => x?.AsObject()).Where(x => Text(x, "ref") == reference && Text(x, "outletId") == outletId).ToArray();
        if (cancelled)
        {
            foreach (var line in matching.Where(x => Text(x, "status") == "Aktif")) { line!["status"] = "Batal"; line["cancelledAt"] = Now(); line["cancelReason"] = Text(data, "alasan"); }
            return;
        }
        if (matching.Any(x => Text(x, "status") == "Aktif")) return;
        foreach (var node in data?["baris"] as JsonArray ?? new JsonArray())
        {
            var row = node?.AsObject() ?? new JsonObject();
            lines.Insert(0, new JsonObject { ["id"] = $"PL-{Guid.NewGuid():N}"[..12].ToUpperInvariant(), ["ref"] = reference, ["outletId"] = outletId, ["outlet"] = outlet["name"]?.GetValue<string>(), ["nomor"] = Text(data, "nomor") ?? "-", ["context"] = Text(data, "konteks") ?? "-", ["paidAt"] = Text(data, "waktu") ?? Now(), ["method"] = Text(row, "metode"), ["amountRp"] = Decimal(row, "nominal", 0), ["receivedRp"] = Decimal(row, "diterima", 0), ["changeRp"] = Decimal(row, "kembalian", 0), ["reference"] = Text(row, "noReferensi"), ["status"] = "Aktif" });
        }
        while (lines.Count > 50000) lines.RemoveAt(lines.Count - 1);
    }
    private static void ProcessMedicalFee(JsonObject state, JsonObject outlet, JsonObject? data, bool cancelled)
    {
        var reference = Text(data, "ref"); if (string.IsNullOrWhiteSpace(reference)) return;
        var outletId = outlet["outletId"]?.GetValue<string>() ?? ""; var entries = Array(state, "medicalFeeEntries");
        var existing = entries.Select(x => x?.AsObject()).Where(x => Text(x, "outletId") == outletId && Text(x, "ref") == reference).ToArray();
        if (!cancelled)
        {
            if (existing.Length > 0) return;
            var period = ValidPeriod(Text(data, "period")) ? Text(data, "period")! : CurrentPeriod();
            foreach (var node in data?["staff"] as JsonArray ?? new JsonArray())
            {
                var staff = node?.AsObject(); var name = Text(staff, "name"); var amount = (decimal)Math.Round(Decimal(staff, "amountRp", 0));
                if (string.IsNullOrWhiteSpace(name) || amount <= 0) continue;
                var entry = new JsonObject { ["id"] = $"JM-{Guid.NewGuid():N}"[..12], ["ref"] = reference, ["outletId"] = outletId, ["outlet"] = outlet["name"]?.GetValue<string>(), ["period"] = period, ["performedAt"] = Text(data, "performedAt"), ["procedure"] = Text(data, "procedure") ?? "-", ["code"] = Text(data, "code"), ["context"] = Text(data, "context") ?? "-", ["episode"] = Text(data, "episode") ?? "-", ["rule"] = Text(data, "rule"), ["staffName"] = name, ["staffEmail"] = Text(staff, "email"), ["role"] = Text(staff, "role") ?? "-", ["amountRp"] = amount, ["status"] = "Aktif", ["receivedAt"] = Now(), ["payrollPeriod"] = null, ["cancelledAt"] = null, ["cancelReason"] = null, ["correctionPeriod"] = null };
                entry["payrollPeriod"] = AddMedicalFeeToPayroll(state, entry, amount, period); entries.Insert(0, entry);
            }
            return;
        }
        foreach (var entry in existing.Where(x => Text(x, "status") == "Aktif"))
        {
            entry!["status"] = "Batal"; entry["cancelledAt"] = Now(); entry["cancelReason"] = Text(data, "reason");
            entry["correctionPeriod"] = AddMedicalFeeToPayroll(state, entry, -Decimal(entry, "amountRp", 0), Text(entry, "payrollPeriod") ?? Text(entry, "period") ?? CurrentPeriod());
        }
    }
    private static string AddMedicalFeeToPayroll(JsonObject state, JsonObject entry, decimal amount, string period)
    {
        var payrolls = Array(state, "payrolls"); var desired = period;
        for (var tries = 0; tries < 24; tries++)
        {
            var row = payrolls.Select(x => x?.AsObject()).FirstOrDefault(x => Text(x, "period") == desired && Text(x, "outlet") == Text(entry, "outlet") && NameKey(Text(x, "staffName")) == NameKey(Text(entry, "staffName")));
            if (row is null)
            {
                row = new JsonObject { ["id"] = $"PAY-{desired.Replace("-", "")}-{payrolls.Count(x => Text(x?.AsObject(), "period") == desired) + 1:D2}-{Guid.NewGuid():N}"[..Math.Min(24, $"PAY-{desired.Replace("-", "")}-{payrolls.Count(x => Text(x?.AsObject(), "period") == desired) + 1:D2}-{Guid.NewGuid():N}".Length)], ["period"] = desired, ["staffName"] = Text(entry, "staffName"), ["staffEmail"] = Text(entry, "staffEmail"), ["role"] = Text(entry, "role"), ["outlet"] = Text(entry, "outlet"), ["baseSalary"] = 0, ["medicalFee"] = 0, ["allowance"] = 0, ["taxPph21"] = 0, ["netPay"] = 0, ["status"] = "Menunggu Finalisasi" };
                payrolls.Add(row);
            }
            if (Text(row, "status") != "Dibayar / Diposting")
            {
                row["medicalFee"] = Decimal(row, "medicalFee", 0) + amount;
                row["netPay"] = Decimal(row, "baseSalary", 0) + Decimal(row, "medicalFee", 0) + Decimal(row, "allowance", 0) - Decimal(row, "taxPph21", 0);
                return desired;
            }
            desired = desired.CompareTo(CurrentPeriod()) < 0 ? CurrentPeriod() : NextPeriod(desired);
        }
        return period;
    }
    private static void ProcessSurvey(JsonObject state, JsonObject outlet, JsonObject? data)
    {
        var reference = Text(data, "ref"); if (string.IsNullOrWhiteSpace(reference)) return;
        var surveys = Array(state, "satisfactionSurveys"); var outletId = outlet["outletId"]?.GetValue<string>();
        if (surveys.Any(x => Text(x?.AsObject(), "ref") == reference && Text(x?.AsObject(), "outletId") == outletId)) return;
        var rating = Math.Clamp(Number(data, "rating", 0), 1, 5);
        surveys.Insert(0, new JsonObject { ["id"] = $"SRV-{Guid.NewGuid():N}"[..12].ToUpperInvariant(), ["ref"] = reference, ["outletId"] = outletId, ["date"] = Text(data, "date") ?? DateTime.Now.ToString("yyyy-MM-dd"), ["outlet"] = outlet["name"]?.GetValue<string>(), ["poliDoctor"] = Text(data, "layanan") ?? "-", ["patientName"] = Text(data, "patientName") ?? "-", ["rating"] = rating, ["nps"] = null, ["aspek"] = Text(data, "aspek"), ["comment"] = Text(data, "comment") ?? "", ["channel"] = Text(data, "kanal") ?? "LINK", ["followUpStatus"] = rating <= 3 ? "Belum Ditindaklanjuti" : "Tidak Perlu" });
    }
    private static void AppendSyncLog(JsonArray logs, SyncItem item, JsonObject outlet, string status) => logs.Insert(0, new JsonObject { ["id"] = item.Id ?? $"SYN-{Guid.NewGuid():N}"[..12], ["timestamp"] = DateTime.Now.ToString("HH:mm:ss"), ["direction"] = "LOKAL -> CLOUD", ["outlet"] = outlet["name"]?.GetValue<string>(), ["entityType"] = item.EntityType ?? "Transaksi", ["summary"] = item.Summary ?? "Sinkronisasi data cabang", ["status"] = status });
    private static string? Text(JsonObject? value, string property) => value?[property]?.GetValue<string>();
    private static int Number(JsonObject? value, string property, int fallback) => value?[property] is JsonValue v && v.TryGetValue<int>(out var parsed) ? parsed : fallback;
    private static decimal Decimal(JsonObject? value, string property, decimal fallback) => value?[property] is JsonValue v && v.TryGetValue<decimal>(out var parsed) ? parsed : fallback;
    private static string Limit(string? text, int max) => (text ?? "")[..Math.Min(max, (text ?? "").Length)];
    private static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm");
    private static bool ValidPeriod(string? value) => value?.Length == 7 && value[4] == '-' && int.TryParse(value[..4], out _) && int.TryParse(value[5..], out _);
    private static string CurrentPeriod() => DateTime.Now.ToString("yyyy-MM");
    private static string NextPeriod(string value) { var date = DateTime.ParseExact(value + "-01", "yyyy-MM-dd", null); return date.AddMonths(1).ToString("yyyy-MM"); }
    private static string NameKey(string? value) => new string((value ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    private static int Version(JsonObject state) => state["masterVersion"]?.GetValue<int>() ?? 1;
    private static JsonObject? FindOutlet(JsonObject state, string? id, string? name) => Array(state, "outlets").Select(x => x?.AsObject()).FirstOrDefault(o =>
        string.Equals(o?["outletId"]?.GetValue<string>(), id, StringComparison.OrdinalIgnoreCase) || string.Equals(o?["name"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase));
    private static IResult? ValidateOutlet(JsonObject? outlet, HttpContext context)
    {
        if (outlet is null) return null;
        if (outlet["status"]?.GetValue<string>() == "Arsip") return Results.Json(new { message = "Cabang ini sudah diarsipkan di pusat." }, statusCode: 403);
        var saved = outlet["syncTokenHash"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(saved)) return null;
        var supplied = context.Request.Headers["X-Outlet-Token"].ToString();
        var calculated = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(supplied))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(saved), Encoding.UTF8.GetBytes(calculated)) ? null
            : Results.Json(new { message = "Token sinkron cabang tidak valid. Minta token baru ke Super Admin pusat." }, statusCode: 401);
    }
    private static string BpjsLabel(JsonObject outlet, bool online) => outlet["type"]?.GetValue<string>() switch { "Apotek" => online ? "PRB aktif" : "PRB tertunda", "Klinik Pratama" => online ? "P-Care aktif" : "P-Care tertunda", _ => online ? "VClaim aktif" : "VClaim tertunda" };
    private static void UpdateUsersSync(JsonObject state, JsonObject outlet, bool online) { if (!online) return; var name = outlet["name"]?.GetValue<string>(); foreach (var user in Array(state, "users").Select(x => x?.AsObject()).Where(x => string.Equals(x?["outlet"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase))) user!["syncStatus"] = "Tersinkron"; }
    private static bool BelongsTo(JsonObject? user, string outlet) => string.Equals(user?["outlet"]?.GetValue<string>(), outlet, StringComparison.OrdinalIgnoreCase) || user?["outlet"]?.GetValue<string>() == "Semua" || user?["allowedOutlets"] is JsonArray allowed && allowed.Any(x => string.Equals(x?.GetValue<string>(), outlet, StringComparison.OrdinalIgnoreCase));
    private static JsonObject SafeOutlet(JsonObject outlet) { var safe = outlet.DeepClone().AsObject(); safe.Remove("syncTokenHash"); safe.Remove("satuSehatClientSecret"); safe.Remove("bpjsSecretKey"); safe.Remove("bpjsUserKey"); return safe; }
    private static JsonObject SafeUser(JsonNode? node) { var safe = node?.DeepClone().AsObject() ?? new JsonObject(); safe.Remove("passwordHash"); safe.Remove("password"); safe.Remove("twoFaSecret"); return safe; }
}
