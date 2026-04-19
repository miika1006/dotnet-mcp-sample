using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace McpServer.OpenApi.OpenApi;

public sealed record OpenApiToolDescriptor(
    string Name,
    string? Description,
    JsonObject InputSchema,
    string HttpMethod,
    string PathTemplate,
    OpenApiOperation Operation);
