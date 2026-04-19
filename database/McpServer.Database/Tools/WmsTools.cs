using System.ComponentModel;
using Dapper;
using ModelContextProtocol.Server;
using Npgsql;

namespace McpServer.Database.Tools;

[McpServerToolType]
public static class WmsTools
{
    [McpServerTool, Description("List all warehouses.")]
    public static Task<IEnumerable<object>> ListWarehouses(NpgsqlDataSource db, CancellationToken ct) =>
        Query(db, "SELECT id, name, city FROM warehouses ORDER BY id", null, ct);

    [McpServerTool, Description("Search items by SKU or name (case-insensitive partial match).")]
    public static Task<IEnumerable<object>> SearchItems(NpgsqlDataSource db, string query, CancellationToken ct) =>
        Query(db,
            "SELECT sku, name, description, unit FROM items WHERE sku ILIKE @q OR name ILIKE @q ORDER BY sku LIMIT 50",
            new { q = $"%{query}%" }, ct);

    [McpServerTool, Description("Get current inventory for a warehouse joined with item names.")]
    public static Task<IEnumerable<object>> GetInventory(NpgsqlDataSource db, int warehouseId, CancellationToken ct) =>
        Query(db,
            "SELECT i.sku, it.name, i.quantity, it.unit FROM inventory i JOIN items it ON it.sku = i.sku WHERE i.warehouse_id = @wid ORDER BY i.sku",
            new { wid = warehouseId }, ct);

    [McpServerTool, Description("List recent shipments, optionally filtered by status.")]
    public static Task<IEnumerable<object>> ListShipments(NpgsqlDataSource db, string? status, CancellationToken ct) =>
        Query(db,
            "SELECT id, warehouse_id, status, created_at FROM shipments WHERE (@status IS NULL OR status = @status) ORDER BY created_at DESC LIMIT 100",
            new { status }, ct);

    [McpServerTool, Description("Get a shipment header plus its line items.")]
    public static async Task<object?> GetShipmentDetails(NpgsqlDataSource db, int shipmentId, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var header = await conn.QueryFirstOrDefaultAsync(new CommandDefinition(
            "SELECT s.id, s.warehouse_id, w.name AS warehouse_name, s.status, s.created_at FROM shipments s JOIN warehouses w ON w.id = s.warehouse_id WHERE s.id = @id",
            new { id = shipmentId }, cancellationToken: ct));
        if (header is null) return null;
        var lines = await conn.QueryAsync(new CommandDefinition(
            "SELECT l.sku, it.name, l.quantity, it.unit FROM shipment_lines l JOIN items it ON it.sku = l.sku WHERE l.shipment_id = @id ORDER BY l.sku",
            new { id = shipmentId }, cancellationToken: ct));
        return new { header, lines };
    }

    private static async Task<IEnumerable<object>> Query(NpgsqlDataSource db, string sql, object? param, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        return await conn.QueryAsync(new CommandDefinition(sql, param, cancellationToken: ct));
    }
}
