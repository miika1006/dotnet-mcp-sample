using Npgsql;

namespace McpServer.Database.Data;

public sealed class WmsRepository(NpgsqlDataSource dataSource)
{
    public async Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT id, name, city FROM warehouses ORDER BY id";
        await using var cmd = dataSource.CreateCommand(sql);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<Warehouse>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new Warehouse(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }
        return rows;
    }

    public async Task<IReadOnlyList<Item>> SearchItemsAsync(string query, CancellationToken ct = default)
    {
        const string sql = """
            SELECT sku, name, description, unit
            FROM items
            WHERE sku ILIKE @q OR name ILIKE @q
            ORDER BY sku
            LIMIT 50
            """;
        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("q", $"%{query}%");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<Item>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new Item(
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3)));
        }
        return rows;
    }

    public async Task<IReadOnlyList<InventoryRow>> GetInventoryAsync(int warehouseId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT i.sku, it.name, i.quantity, it.unit
            FROM inventory i
            JOIN items it ON it.sku = i.sku
            WHERE i.warehouse_id = @wid
            ORDER BY i.sku
            """;
        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("wid", warehouseId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<InventoryRow>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new InventoryRow(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3)));
        }
        return rows;
    }

    public async Task<IReadOnlyList<Shipment>> ListShipmentsAsync(string? status, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, warehouse_id, status, created_at
            FROM shipments
            WHERE (@status IS NULL OR status = @status)
            ORDER BY created_at DESC
            LIMIT 100
            """;
        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("status", (object?)status ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<Shipment>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new Shipment(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetDateTime(3)));
        }
        return rows;
    }

    public async Task<ShipmentDetails?> GetShipmentDetailsAsync(int shipmentId, CancellationToken ct = default)
    {
        const string headerSql = """
            SELECT s.id, s.warehouse_id, w.name, s.status, s.created_at
            FROM shipments s
            JOIN warehouses w ON w.id = s.warehouse_id
            WHERE s.id = @id
            """;
        await using var headerCmd = dataSource.CreateCommand(headerSql);
        headerCmd.Parameters.AddWithValue("id", shipmentId);
        await using var headerReader = await headerCmd.ExecuteReaderAsync(ct);
        if (!await headerReader.ReadAsync(ct))
        {
            return null;
        }

        var header = new ShipmentHeader(
            headerReader.GetInt32(0),
            headerReader.GetInt32(1),
            headerReader.GetString(2),
            headerReader.GetString(3),
            headerReader.GetDateTime(4));
        await headerReader.CloseAsync();

        const string linesSql = """
            SELECT l.sku, it.name, l.quantity, it.unit
            FROM shipment_lines l
            JOIN items it ON it.sku = l.sku
            WHERE l.shipment_id = @id
            ORDER BY l.sku
            """;
        await using var linesCmd = dataSource.CreateCommand(linesSql);
        linesCmd.Parameters.AddWithValue("id", shipmentId);
        await using var linesReader = await linesCmd.ExecuteReaderAsync(ct);
        var lines = new List<ShipmentLine>();
        while (await linesReader.ReadAsync(ct))
        {
            lines.Add(new ShipmentLine(linesReader.GetString(0), linesReader.GetString(1), linesReader.GetInt32(2), linesReader.GetString(3)));
        }

        return new ShipmentDetails(header, lines);
    }
}

public record Warehouse(int Id, string Name, string City);
public record Item(string Sku, string Name, string? Description, string Unit);
public record InventoryRow(string Sku, string Name, int Quantity, string Unit);
public record Shipment(int Id, int WarehouseId, string Status, DateTime CreatedAt);
public record ShipmentHeader(int Id, int WarehouseId, string WarehouseName, string Status, DateTime CreatedAt);
public record ShipmentLine(string Sku, string Name, int Quantity, string Unit);
public record ShipmentDetails(ShipmentHeader Header, IReadOnlyList<ShipmentLine> Lines);
