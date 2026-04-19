using System.ComponentModel;
using McpServer.Database.Data;
using ModelContextProtocol.Server;

namespace McpServer.Database.Tools;

[McpServerToolType]
public sealed class WmsTools(WmsRepository repo)
{
    [McpServerTool, Description("List all warehouses in the WMS system.")]
    public Task<IReadOnlyList<Warehouse>> ListWarehouses(CancellationToken ct)
        => repo.ListWarehousesAsync(ct);

    [McpServerTool, Description("Search items by SKU or name. Matches are case-insensitive and partial.")]
    public Task<IReadOnlyList<Item>> SearchItems(
        [Description("Search text matched against SKU and name.")] string query,
        CancellationToken ct)
        => repo.SearchItemsAsync(query, ct);

    [McpServerTool, Description("Get current inventory for a warehouse, joined with item names.")]
    public Task<IReadOnlyList<InventoryRow>> GetInventory(
        [Description("Warehouse id as returned by ListWarehouses.")] int warehouseId,
        CancellationToken ct)
        => repo.GetInventoryAsync(warehouseId, ct);

    [McpServerTool, Description("List recent shipments, optionally filtered by status (pending, picking, shipped, delivered, cancelled).")]
    public Task<IReadOnlyList<Shipment>> ListShipments(
        [Description("Optional status filter. Omit to list all recent shipments.")] string? status,
        CancellationToken ct)
        => repo.ListShipmentsAsync(status, ct);

    [McpServerTool, Description("Get a shipment header plus its line items.")]
    public Task<ShipmentDetails?> GetShipmentDetails(
        [Description("Shipment id.")] int shipmentId,
        CancellationToken ct)
        => repo.GetShipmentDetailsAsync(shipmentId, ct);
}
