using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace McpServer.OpenApi.OpenApi;

public sealed class OpenApiToolLoader(HttpClient http, ILogger<OpenApiToolLoader> logger)
{
    public async Task<IReadOnlyList<OpenApiToolDescriptor>> LoadAsync(Uri documentUrl, CancellationToken ct)
    {
        logger.LogInformation("Fetching OpenAPI document from {Url}", documentUrl);
        await using var stream = await http.GetStreamAsync(documentUrl, ct);
        var result = await OpenApiDocument.LoadAsync(stream, "json", cancellationToken: ct);
        var doc = result.Document
            ?? throw new InvalidOperationException($"Could not parse OpenAPI document at {documentUrl}.");

        if (result.Diagnostic?.Errors.Count > 0)
        {
            foreach (var err in result.Diagnostic.Errors)
            {
                logger.LogWarning("OpenAPI parse warning: {Message} at {Pointer}", err.Message, err.Pointer);
            }
        }

        var tools = new List<OpenApiToolDescriptor>();
        foreach (var (path, pathItem) in doc.Paths)
        {
            if (pathItem.Operations is null) continue;
            foreach (var (method, op) in pathItem.Operations)
            {
                if (op.RequestBody is not null)
                {
                    logger.LogWarning("Skipping {Method} {Path}: request bodies are not supported in this sample.", method, path);
                    continue;
                }

                var methodName = method.Method.ToUpperInvariant();
                var name = !string.IsNullOrWhiteSpace(op.OperationId)
                    ? op.OperationId
                    : $"{method.Method.ToLowerInvariant()}_{path.Trim('/').Replace('/', '_').Replace("{", "").Replace("}", "")}";

                var schema = BuildInputSchema(op);

                tools.Add(new OpenApiToolDescriptor(
                    Name: name,
                    Description: op.Summary ?? op.Description,
                    InputSchema: schema,
                    HttpMethod: methodName,
                    PathTemplate: path,
                    Operation: op));
            }
        }

        logger.LogInformation("Generated {Count} MCP tools from OpenAPI document.", tools.Count);
        return tools;
    }

    private static JsonObject BuildInputSchema(OpenApiOperation op)
    {
        var properties = new JsonObject();
        var required = new JsonArray();

        if (op.Parameters is not null)
        {
            foreach (var p in op.Parameters)
            {
                var prop = new JsonObject { ["type"] = MapType(p.Schema?.Type) };
                if (!string.IsNullOrWhiteSpace(p.Description)) prop["description"] = p.Description;
                if (!string.IsNullOrWhiteSpace(p.Schema?.Format)) prop["format"] = p.Schema!.Format;
                properties[p.Name ?? ""] = prop;
                if (p.Required) required.Add(p.Name);
            }
        }

        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties
        };
        if (required.Count > 0) schema["required"] = required;
        return schema;
    }

    private static string MapType(JsonSchemaType? openApiType)
    {
        if (openApiType is null) return "string";
        return openApiType.Value switch
        {
            JsonSchemaType.Integer => "integer",
            JsonSchemaType.Number  => "number",
            JsonSchemaType.Boolean => "boolean",
            JsonSchemaType.Array   => "array",
            JsonSchemaType.Object  => "object",
            _                      => "string",
        };
    }
}
