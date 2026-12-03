using System.Text.Json.Nodes;
using ServerCloud.Api.Infrastructure.Persistence;

namespace ServerCloud.Api.Infrastructure.Security;

public sealed class CloudAuthMiddleware(RequestDelegate next)
{
    public async Task Invoke(HttpContext context, CloudTokenService tokens, CloudStateStore state)
    {
        var raw = context.Request.Headers.Authorization.ToString();
        var payload = raw.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? tokens.Validate(raw[7..].Trim()) : null;
        var loaded = await state.ReadAsync(s => s);
        context.Items["CloudState"] = loaded;
        if (payload?["sub"] is not null)
        {
            var id = payload["sub"]!.GetValue<string>();
            var user = (loaded["users"] as JsonArray)?.Select(x => x?.AsObject()).FirstOrDefault(x => x?["id"]?.GetValue<string>() == id && x?["status"]?.GetValue<string>() != "Nonaktif");
            if (user is not null) context.Items["CloudUser"] = user;
        }
        await next(context);
    }
}
