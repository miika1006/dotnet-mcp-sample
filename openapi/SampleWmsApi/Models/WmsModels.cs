using System.ComponentModel.DataAnnotations;

namespace SampleWmsApi.Models;

public class Warehouse
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Required, MaxLength(100)] public string City { get; set; } = "";
}

public class Item
{
    [Key, MaxLength(20)] public string Sku { get; set; } = "";
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(500)] public string? Description { get; set; }
    [Required, MaxLength(20)] public string Unit { get; set; } = "";
}

public class InventoryRow
{
    public int WarehouseId { get; set; }
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
}

public class Shipment
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    [Required] public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<ShipmentLine> Lines { get; set; } = new();
}

public class ShipmentLine
{
    public int Id { get; set; }
    public int ShipmentId { get; set; }
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
}

public record InventoryDto(string Sku, string Name, int Quantity, string Unit);
public record ShipmentDto(int Id, int WarehouseId, string Status, DateTime CreatedAt);
public record ShipmentDetailsDto(int Id, int WarehouseId, string WarehouseName, string Status, DateTime CreatedAt, IReadOnlyList<ShipmentLineDto> Lines);
public record ShipmentLineDto(string Sku, string Name, int Quantity, string Unit);
