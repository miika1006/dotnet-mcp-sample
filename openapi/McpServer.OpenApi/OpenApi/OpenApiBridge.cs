using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace McpServer.OpenApi.OpenApi;

public sealed record OpenApiTool(string Name, string? Description, JsonObject InputSchema, HttpMethod Method, string PathTemplate, OpenApiOperation Operation);

public sealed class OpenApiBridge(HttpClient http, ILogger<OpenApiBridge> logger)
{
    public async Task<IReadOnlyList<OpenApiTool>> LoadAsync(Uri documentUrl, CancellationToken ct)
    {
        logger.LogInformation("Fetching OpenAPI document from {Url}", documentUrl);
        await using var stream = await http.GetStreamAsync(documentUrl, ct);
        var doc = (await OpenApiDocument.LoadAsync(stream, "json", cancellationToken: ct)).Document
            ?? throw new InvalidOperationException($"Could not parse OpenAPI document at {documentUrl}.");

        var tools = (
            from path in doc.Paths
            from kv in path.Value.Operations ?? []
            where kv.Value.RequestBody is null
            let name = string.IsNullOrWhiteSpace(kv.Value.OperationId)
                ? $"{kv.Key.Method.ToLowerInvariant()}_{path.Key.Trim('/').Replace('/', '_').Replace("{", "").Replace("}", "")}"
                : kv.Value.OperationId
            select new OpenApiTool(name, kv.Value.Summary ?? kv.Value.Description, BuildSchema(kv.Value), kv.Key, path.Key, kv.Value)
        ).ToList();

        logger.LogInformation("Generated {Count} MCP tools from OpenAPI document.", tools.Count);
        return tools;
    }

    public async Task<string> InvokeAsync(OpenApiTool tool, IDictionary<string, JsonElement> args, CancellationToken ct)
    {
        var path = tool.PathTemplate;
        var query = new List<string>();
        foreach (var p in tool.Operation.Parameters ?? [])
        {
            if (p.Name is null || !args.TryGetValue(p.Name, out var v)) continue;
            var encoded = WebUtility.UrlEncode(v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText());
            if (p.In == ParameterLocation.Path) path = path.Replace("{" + p.Name + "}", encoded);
            else if (p.In == ParameterLocation.Query) query.Add($"{WebUtility.UrlEncode(p.Name)}={encoded}");
        }
        using var res = await http.SendAsync(new HttpRequestMessage(tool.Method, path + (query.Count > 0 ? "?" + string.Join("&", query) : "")), ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode) throw new HttpRequestException($"Upstream API returned {(int)res.StatusCode}: {body}");
        return body;
    }

    private static JsonObject BuildSchema(OpenApiOperation op)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var p in op.Parameters ?? [])
        {
            var prop = new JsonObject { ["type"] = MapType(p.Schema?.Type) };
            if (!string.IsNullOrWhiteSpace(p.Description)) prop["description"] = p.Description;
            if (!string.IsNullOrWhiteSpace(p.Schema?.Format)) prop["format"] = p.Schema!.Format;
            properties[p.Name ?? ""] = prop;
            if (p.Required) required.Add(p.Name);
        }
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required.Count > 0) schema["required"] = required;
        return schema;
    }

    private static string MapType(JsonSchemaType? t) => t switch
    {
        JsonSchemaType.Integer => "integer",
        JsonSchemaType.Number  => "number",
        JsonSchemaType.Boolean => "boolean",
        JsonSchemaType.Array   => "array",
        JsonSchemaType.Object  => "object",
        _                      => "string",
    };
}
