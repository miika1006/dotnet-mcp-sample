using System.Net;
using System.Text.Json;
using Microsoft.OpenApi;

namespace McpServer.OpenApi.OpenApi;

public sealed class HttpToolInvoker(HttpClient http)
{
    public async Task<string> InvokeAsync(
        OpenApiToolDescriptor tool,
        IDictionary<string, JsonElement> args,
        CancellationToken ct)
    {
        var path = tool.PathTemplate;
        var query = new List<string>();

        foreach (var p in tool.Operation.Parameters ?? [])
        {
            if (p.Name is null || !args.TryGetValue(p.Name, out var value)) continue;
            var encoded = WebUtility.UrlEncode(JsonValueToString(value));

            switch (p.In)
            {
                case ParameterLocation.Path:
                    path = path.Replace("{" + p.Name + "}", encoded);
                    break;
                case ParameterLocation.Query:
                    query.Add($"{WebUtility.UrlEncode(p.Name)}={encoded}");
                    break;
            }
        }

        var url = path + (query.Count > 0 ? "?" + string.Join("&", query) : "");
        using var req = new HttpRequestMessage(new HttpMethod(tool.HttpMethod), url);
        using var res = await http.SendAsync(req, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Upstream API returned {(int)res.StatusCode} {res.StatusCode}: {body}");
        }
        return body;
    }

    private static string JsonValueToString(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "",
        _ => value.GetRawText(),
    };
}
