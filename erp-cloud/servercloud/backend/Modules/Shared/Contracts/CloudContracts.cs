using System.Text.Json.Nodes;

namespace ServerCloud.Api.Modules.Shared.Contracts;

public sealed record CloudLoginRequest(string? Email, string? Password, string? Otp);
public sealed record SyncStatusRequest(string? OutletId, string? OutletName, bool IsOnline, int PendingCount);
public sealed record SyncItem(string? Id, string? EntityType, string? Summary, decimal AmountMillions, string? VisitDate, string? Payer, string? DoctorName, JsonObject? Payload = null);
public sealed record SyncPushRequest(string? OutletId, string? OutletName, List<SyncItem>? Items);
