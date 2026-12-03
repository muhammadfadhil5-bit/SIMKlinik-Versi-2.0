using System.Globalization;
using System.Text.Json.Nodes;
using ServerCloud.Api.Infrastructure.Persistence;
using ServerCloud.Api.Infrastructure.Security;

namespace ServerCloud.Api.Modules.Purchasing;

/// <summary>
/// Purchasing Cloud ERP: supplier, PR, PO, penerimaan dan retur. Bentuk respons
/// sengaja kompatibel dengan frontend Angular yang sebelumnya memakai sync-hub.mjs.
/// </summary>
public static class CloudPurchasingEndpoints
{
    public static IEndpointRouteBuilder MapCloudPurchasing(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/purchasing/suppliers", (HttpContext c, CloudStateStore store) => Read(c, store, "PU", "suppliers"));
        app.MapPost("/api/purchasing/suppliers", (JsonObject b, HttpContext c, CloudStateStore s) => CreateSupplier(b, c, s));

        app.MapGet("/api/purchasing/prs", (HttpContext c, CloudStateStore store) => Read(c, store, "PU", "purchaseRequests"));
        app.MapGet("/api/inventory/prs", (HttpContext c, CloudStateStore store) => Read(c, store, "IN", "purchaseRequests"));
        app.MapPost("/api/purchasing/prs", (JsonObject b, HttpContext c, CloudStateStore s) => CreatePr(b, c, s));
        app.MapPost("/api/purchasing/prs/{id}/convert-po", (string id, JsonObject b, HttpContext c, CloudStateStore s) => ConvertPr(id, b, c, s));
        app.MapPost("/api/purchasing/prs/{id}/reject", (string id, JsonObject b, HttpContext c, CloudStateStore s) => RejectPr(id, b, c, s));

        app.MapGet("/api/purchasing/pos", (HttpContext c, CloudStateStore store) => Read(c, store, "PU", "purchaseOrders"));
        app.MapGet("/api/purchasing/pos/{poNumber}/dokumen", (string poNumber, HttpContext c, CloudStateStore s) => PoDocument(poNumber, c, s));
        app.MapGet("/api/purchasing/ppn", (HttpContext c, CloudStateStore s) => Ppn(c, s));
        app.MapGet("/api/purchasing/po-referensi", (HttpContext c, CloudStateStore s) => PoReferences(c, s));
        app.MapPost("/api/purchasing/pos", (JsonObject b, HttpContext c, CloudStateStore s) => CreatePo(b, c, s));
        app.MapPut("/api/purchasing/pos/{poNumber}", (string poNumber, JsonObject b, HttpContext c, CloudStateStore s) => UpdatePo(poNumber, b, c, s));
        app.MapGet("/api/finance/po-approval", (HttpContext c, CloudStateStore s) => FinanceApprovals(c, s));
        app.MapPost("/api/purchasing/pos/{poNumber}/approve", (string poNumber, JsonObject b, HttpContext c, CloudStateStore s) => ApprovePo(poNumber, b, c, s));
        app.MapPost("/api/purchasing/pos/{poNumber}/send", (string poNumber, HttpContext c, CloudStateStore s) => SendPo(poNumber, c, s));

        app.MapGet("/api/purchasing/receipts", (HttpContext c, CloudStateStore store) => Read(c, store, "PU", "goodsReceipts"));
        app.MapGet("/api/inventory/receipts", (HttpContext c, CloudStateStore store) => Read(c, store, "IN", "goodsReceipts"));
        app.MapGet("/api/inventory/po-siap-terima", (HttpContext c, CloudStateStore s) => ReadyForReceipt(c, s));
        app.MapPost("/api/purchasing/receipts", (JsonObject b, HttpContext c, CloudStateStore s) => Receive(b, c, s));
        app.MapGet("/api/purchasing/returns", (HttpContext c, CloudStateStore store) => Read(c, store, "PU", "purchaseReturns"));
        app.MapPost("/api/purchasing/returns", (JsonObject b, HttpContext c, CloudStateStore s) => ReturnPurchase(b, c, s));
        return app;
    }

    private static async Task<IResult> Read(HttpContext c, CloudStateStore s, string module, string key)
    { var deny = CloudAuthorization.Require(c, module); return deny ?? Results.Ok(await s.ReadAsync(x => List(x, key).ToArray())); }

    private static async Task<IResult> CreateSupplier(JsonObject b, HttpContext c, CloudStateStore s)
    {
        var deny = CloudAuthorization.Require(c, "PU", "create"); if (deny is not null) return deny;
        return Results.Ok(await s.WriteAsync(x => { var v = new JsonObject { ["id"] = $"SUP-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^3..]}", ["name"] = Text(b, "name") ?? "Supplier Farmasi Baru", ["npwp"] = Text(b, "npwp") ?? "-", ["pbfLicense"] = Text(b, "pbfLicense") ?? "-", ["pic"] = Text(b, "pic") ?? "-", ["phone"] = Text(b, "phone") ?? "-", ["email"] = Text(b, "email") ?? "-", ["address"] = Text(b, "address"), ["paymentTerms"] = Text(b, "paymentTerms") ?? "TOP 30", ["status"] = "Aktif" }; List(x, "suppliers").Insert(0, v); Bump(x); return v; }));
    }

    private static async Task<IResult> CreatePr(JsonObject b, HttpContext c, CloudStateStore s)
    {
        var deny = CloudAuthorization.Require(c, "IN", "create"); if (deny is not null) return deny;
        try { return Results.Ok(await s.WriteAsync(x => NewPr(x, b, UserName(c)))); }
        catch (InvalidOperationException e) { return Results.BadRequest(new { message = e.Message }); }
    }

    private static JsonObject NewPr(JsonObject x, JsonObject b, string user)
    {
        var code = Text(b, "itemCode") ?? throw new InvalidOperationException("Pilih barang dari master obat.");
        var item = Find(List(x, "inventoryItems"), "code", code) ?? throw new InvalidOperationException("Pilih barang dari master obat.");
        var qty = Int(b, "qty", 0); if (qty < 1) throw new InvalidOperationException("Jumlah harus lebih dari 0.");
        var pr = new JsonObject { ["id"] = $"PR-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^6..]}", ["date"] = DateTime.Now.ToString("yyyy-MM-dd"), ["requestedBy"] = user, ["itemCode"] = code, ["itemName"] = Text(item, "name"), ["qty"] = qty, ["reason"] = Text(b, "reason") ?? "Penambahan stok Gudang Pusat", ["status"] = "Menunggu Proses Purchasing" };
        List(x, "purchaseRequests").Insert(0, pr); Bump(x); return pr;
    }

    private static async Task<IResult> ConvertPr(string id, JsonObject b, HttpContext c, CloudStateStore s)
    {
        var deny = CloudAuthorization.Require(c, "PU", "create"); if (deny is not null) return deny;
        try { var po = await s.WriteAsync(x => { var pr = Find(List(x, "purchaseRequests"), "id", id) ?? throw new KeyNotFoundException("PR tidak ditemukan"); if (Text(pr, "status") != "Menunggu Proses Purchasing") throw new InvalidOperationException($"PR sudah '{Text(pr, "status")}'."); var body = new JsonObject { ["supplierId"] = Text(b, "supplierId"), ["target"] = "Gudang Pusat", ["includePpn"] = b["includePpn"]?.DeepClone(), ["lines"] = new JsonArray(new JsonObject { ["code"] = Text(pr, "itemCode"), ["name"] = Text(pr, "itemName"), ["qty"] = Int(b, "qty", Int(pr, "qty", 1)), ["priceRp"] = Decimal(b, "priceRp", 0) }) }; var po = NewPo(x, body, UserName(c), UserEmail(c), true); pr["status"] = "Sudah Dibuat PO"; pr["poNumber"] = Text(po, "poNumber"); Bump(x); return po; }); return Results.Ok(po); }
        catch (KeyNotFoundException e) { return Results.NotFound(new { message = e.Message }); } catch (InvalidOperationException e) { return Results.BadRequest(new { message = e.Message }); }
    }

    private static async Task<IResult> RejectPr(string id, JsonObject b, HttpContext c, CloudStateStore s)
    {
        var deny = CloudAuthorization.Require(c, "PU", "edit"); if (deny is not null) return deny;
        var reason = Text(b, "reason"); if (string.IsNullOrWhiteSpace(reason)) return Results.BadRequest(new { message = "Tulis alasan penolakan." });
        var pr = await s.WriteAsync(x => { var p = Find(List(x, "purchaseRequests"), "id", id); if (p is null) return null; if (Text(p, "status") != "Menunggu Proses Purchasing") throw new InvalidOperationException($"PR sudah '{Text(p, "status")}'."); p["status"] = "Ditolak Purchasing"; p["rejectReason"] = reason[..Math.Min(300, reason.Length)]; Bump(x); return p; });
        return pr is null ? Results.NotFound(new { message = "PR tidak ditemukan" }) : Results.Ok(pr);
    }

    private static async Task<IResult> Ppn(HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "PU"); return deny ?? Results.Ok(await s.ReadAsync(x => new { ppnPersen = Decimal(Obj(x, "generalSettings"), "ppnPersen", 11) })); }

    private static async Task<IResult> PoReferences(HttpContext c, CloudStateStore s)
    {
        var deny = CloudAuthorization.Require(c, "PU"); if (deny is not null) return deny;
        return Results.Ok(await s.ReadAsync(x => { var g = Obj(x, "generalSettings"); var outlets = List(x, "outlets").Where(o => Text(o?.AsObject(), "status") != "Diarsipkan").Select(o => new { nama = Text(o?.AsObject(), "name") ?? "Outlet", alamat = Text(o?.AsObject(), "address"), telepon = Text(o?.AsObject(), "phone") }); return new { perusahaan = new { nama = Text(g, "groupName") ?? "Perusahaan", alamat = Text(g, "hqAddress"), telepon = Text(g, "hqPhone"), npwp = Text(g, "npwpGroup") }, ppnPersen = Decimal(g, "ppnPersen", 11), tujuan = new[] { new { nama = "Gudang Pusat", alamat = Text(g, "hqAddress"), telepon = Text(g, "hqPhone") } }.Concat(outlets), suppliers = List(x, "suppliers").Where(v => Text(v?.AsObject(), "status") != "Nonaktif").ToArray(), katalog = List(x, "inventoryItems").ToArray(), prs = List(x, "purchaseRequests").Where(v => Text(v?.AsObject(), "status") == "Menunggu Proses Purchasing").ToArray() }; }));
    }

    private static async Task<IResult> CreatePo(JsonObject b, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "PU", "create"); if (deny is not null) return deny; try { return Results.Ok(await s.WriteAsync(x => NewPo(x, b, UserName(c), UserEmail(c), Bool(b, "ajukan", true)))); } catch (InvalidOperationException e) { return Results.BadRequest(new { message = e.Message }); } }

    private static JsonObject NewPo(JsonObject x, JsonObject b, string user, string? email, bool ajukan)
    {
        var supplierId = Text(b, "supplierId") ?? throw new InvalidOperationException("Pilih supplier."); var supplier = Find(List(x, "suppliers"), "id", supplierId) ?? throw new InvalidOperationException("Pilih supplier.");
        var lines = b["lines"] as JsonArray ?? throw new InvalidOperationException("Tambahkan minimal satu item PO."); if (lines.Count == 0) throw new InvalidOperationException("Tambahkan minimal satu item PO.");
        var clean = new JsonArray(); decimal subtotal = 0; foreach (var node in lines) { var l = node?.AsObject() ?? throw new InvalidOperationException("Baris PO tidak valid."); var qty = Int(l, "qty", 0); var price = Decimal(l, "priceRp", 0); if (qty < 1 || price < 0) throw new InvalidOperationException("Jumlah dan harga PO tidak valid."); var code = Text(l, "code") ?? "-"; var item = Find(List(x, "inventoryItems"), "code", code); clean.Add(new JsonObject { ["code"] = code, ["name"] = Text(l, "name") ?? Text(item, "name") ?? code, ["qty"] = qty, ["priceRp"] = price, ["receivedQty"] = 0 }); subtotal += qty * price; }
        var ppn = Bool(b, "includePpn", true) ? Decimal(Obj(x, "generalSettings"), "ppnPersen", 11) : 0; var discount = Decimal(b, "discountRp", 0); var shipping = Decimal(b, "shippingCostRp", 0); var total = subtotal - discount + shipping + subtotal * ppn / 100m;
        var po = new JsonObject { ["poNumber"] = $"PO-{DateTime.Now:yyyy}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^5..]}", ["status"] = ajukan ? "Menunggu Approval Keuangan" : "Draft", ["createdBy"] = email, ["createdByName"] = user, ["approvals"] = new JsonArray(), ["orderDate"] = DateTime.Now.ToString("yyyy-MM-dd"), ["supplierId"] = supplierId, ["supplier"] = Text(supplier, "name"), ["target"] = Text(b, "target") ?? "Gudang Pusat", ["prId"] = Text(b, "prId"), ["paymentTerms"] = Text(supplier, "paymentTerms") ?? "TOP 30", ["ppnPersen"] = ppn, ["includePpn"] = ppn > 0, ["discountRp"] = discount, ["shippingCostRp"] = shipping, ["lines"] = clean, ["items"] = string.Join(", ", clean.Select(n => $"{Text(n?.AsObject(), "name")} ({Int(n?.AsObject(), "qty", 0)})")), ["totalRp"] = total, ["total"] = $"Rp {total.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}", ["butuhOwner"] = total > Decimal(Obj(x, "generalSettings"), "batasApprovalOwnerRp", 10_000_000), ["diajukanPada"] = ajukan ? DateTime.Now.ToString("yyyy-MM-dd HH:mm") : null };
        List(x, "purchaseOrders").Insert(0, po); Bump(x); return po;
    }

    private static async Task<IResult> UpdatePo(string poNumber, JsonObject b, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "PU", "edit"); if (deny is not null) return deny; var po = await s.WriteAsync(x => { var current = Find(List(x, "purchaseOrders"), "poNumber", poNumber); if (current is null) return null; if (Text(current, "status") != "Draft") throw new InvalidOperationException($"PO berstatus '{Text(current, "status")}' tidak bisa diubah lagi."); List(x, "purchaseOrders").Remove(current); var next = NewPo(x, b, UserName(c), UserEmail(c), Bool(b, "ajukan", false)); next["poNumber"] = poNumber; List(x, "purchaseOrders").Remove(next); List(x, "purchaseOrders").Insert(0, next); Bump(x); return next; }); return po is null ? Results.NotFound(new { message = "PO tidak ditemukan" }) : Results.Ok(po); }

    private static async Task<IResult> FinanceApprovals(HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "KE"); return deny ?? Results.Ok(await s.ReadAsync(x => new { batasOwnerRp = Decimal(Obj(x, "generalSettings"), "batasApprovalOwnerRp", 10_000_000), menunggu = List(x, "purchaseOrders").Where(p => new[] { "Menunggu Approval Keuangan", "Menunggu Approval Owner" }.Contains(Text(p?.AsObject(), "status"))).ToArray(), riwayat = List(x, "purchaseOrders").Where(p => (p?["approvals"] as JsonArray)?.Count > 0).Take(50).ToArray() })); }

    private static async Task<IResult> ApprovePo(string poNumber, JsonObject b, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "KE", "approve"); if (deny is not null) return deny; var po = await s.WriteAsync(x => { var p = Find(List(x, "purchaseOrders"), "poNumber", poNumber); if (p is null) return null; var decision = Text(b, "keputusan") ?? "setuju"; var approved = decision.Equals("setuju", StringComparison.OrdinalIgnoreCase) || decision.Equals("approve", StringComparison.OrdinalIgnoreCase); p["status"] = approved ? "Disetujui" : "Ditolak"; ((p["approvals"] as JsonArray) ?? (p["approvals"] = new JsonArray()).AsArray()).Add(new JsonObject { ["by"] = UserName(c), ["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["keputusan"] = approved ? "Disetujui" : "Ditolak", ["catatan"] = Text(b, "catatan") }); Bump(x); return p; }); return po is null ? Results.NotFound(new { message = "PO tidak ditemukan" }) : Results.Ok(po); }

    private static async Task<IResult> SendPo(string poNumber, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "PU", "edit"); if (deny is not null) return deny; var po = await s.WriteAsync(x => { var p = Find(List(x, "purchaseOrders"), "poNumber", poNumber); if (p is null) return null; if (Text(p, "status") != "Disetujui") throw new InvalidOperationException($"Hanya PO yang sudah disetujui yang bisa dikirim (status sekarang: {Text(p, "status")})."); p["status"] = "Dikirim ke Supplier"; p["sentAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"); Bump(x); return p; }); return po is null ? Results.NotFound(new { message = "PO tidak ditemukan" }) : Results.Ok(po); }

    private static async Task<IResult> ReadyForReceipt(HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "IN"); return deny ?? Results.Ok(await s.ReadAsync(x => List(x, "purchaseOrders").Where(p => new[] { "Disetujui", "Dikirim ke Supplier", "Diterima Sebagian" }.Contains(Text(p?.AsObject(), "status"))).ToArray())); }

    private static async Task<IResult> Receive(JsonObject b, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "IN", "create"); if (deny is not null) return deny; var result = await s.WriteAsync(x => { var po = Find(List(x, "purchaseOrders"), "poNumber", Text(b, "poNumber") ?? ""); if (po is null) return null; var items = b["items"] as JsonArray ?? new JsonArray(); if (items.Count == 0) throw new InvalidOperationException("Masukkan barang yang diterima."); var grn = new JsonObject { ["grnNo"] = $"GRN-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^5..]}", ["poNumber"] = Text(po, "poNumber"), ["supplier"] = Text(po, "supplier"), ["invoiceNo"] = Text(b, "invoiceNo") ?? "-", ["receivedDate"] = DateTime.Now.ToString("yyyy-MM-dd"), ["dueDate"] = Text(b, "dueDate"), ["totalRp"] = Decimal(po, "totalRp", 0), ["items"] = items.DeepClone(), ["status"] = "Selesai" }; List(x, "goodsReceipts").Insert(0, grn); po["status"] = "Diterima"; Bump(x); return grn; }); return result is null ? Results.NotFound(new { message = "PO tidak ditemukan" }) : Results.Ok(result); }

    private static async Task<IResult> ReturnPurchase(JsonObject b, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "PU", "create"); if (deny is not null) return deny; return Results.Ok(await s.WriteAsync(x => { var r = new JsonObject { ["id"] = $"RET-PO-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^4..]}", ["date"] = DateTime.Now.ToString("yyyy-MM-dd"), ["supplier"] = Text(b, "supplier") ?? "PT Kimia Farma Trading", ["grnNo"] = Text(b, "grnNo") ?? "-", ["itemCode"] = Text(b, "itemCode") ?? "KFA-93001", ["itemName"] = Text(b, "itemName") ?? "Amoxicillin 500mg Kaplet", ["batchNo"] = Text(b, "batchNo") ?? "-", ["qty"] = Int(b, "qty", 10), ["reason"] = Text(b, "reason") ?? "Kemasan rusak", ["resolution"] = Text(b, "resolution") ?? "Potong Hutang (Credit Note)", ["status"] = "Dikirim ke Supplier" }; List(x, "purchaseReturns").Insert(0, r); Bump(x); return r; })); }

    private static async Task<IResult> PoDocument(string no, HttpContext c, CloudStateStore s)
    { var deny = CloudAuthorization.Require(c, "PU"); if (deny is not null && CloudAuthorization.Require(c, "KE") is not null) return deny; var po = await s.ReadAsync(x => Find(List(x, "purchaseOrders"), "poNumber", no)); return po is null ? Results.NotFound(new { message = "PO tidak ditemukan" }) : Results.Ok(po); }
    private static JsonArray List(JsonObject x, string key) => x[key] as JsonArray ?? (x[key] = new JsonArray()).AsArray();
    private static JsonObject Obj(JsonObject x, string key) => x[key] as JsonObject ?? new JsonObject();
    private static JsonObject? Find(JsonArray values, string key, string? value) => values.Select(v => v?.AsObject()).FirstOrDefault(v => string.Equals(Text(v, key), value, StringComparison.OrdinalIgnoreCase));
    private static string? Text(JsonObject? v, string key) => v?[key]?.GetValue<string>();
    private static int Int(JsonObject? v, string key, int fallback) => v?[key] is JsonValue n && n.TryGetValue<int>(out var x) ? x : fallback;
    private static decimal Decimal(JsonObject? v, string key, decimal fallback) => v?[key] is JsonValue n && n.TryGetValue<decimal>(out var x) ? x : fallback;
    private static bool Bool(JsonObject v, string key, bool fallback) => v[key] is JsonValue n && n.TryGetValue<bool>(out var x) ? x : fallback;
    private static void Bump(JsonObject x) => x["masterVersion"] = Int(x, "masterVersion", 1) + 1;
    private static string UserName(HttpContext c) => (c.Items["CloudUser"] as JsonObject)?["name"]?.GetValue<string>() ?? "Pengguna ERP";
    private static string? UserEmail(HttpContext c) => (c.Items["CloudUser"] as JsonObject)?["email"]?.GetValue<string>();
}
