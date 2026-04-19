using Microsoft.EntityFrameworkCore;
using SampleWmsApi.Models;

namespace SampleWmsApi.Data;

public class WmsDbContext(DbContextOptions<WmsDbContext> options) : DbContext(options)
{
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<InventoryRow> Inventory => Set<InventoryRow>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentLine> ShipmentLines => Set<ShipmentLine>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InventoryRow>().HasKey(i => new { i.WarehouseId, i.Sku });
        modelBuilder.Entity<Shipment>()
            .HasMany(s => s.Lines)
            .WithOne()
            .HasForeignKey(l => l.ShipmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    public static void Seed(WmsDbContext db)
    {
        if (db.Warehouses.Any()) return;

        db.Warehouses.AddRange(
            new Warehouse { Id = 1, Name = "North DC",  City = "Helsinki" },
            new Warehouse { Id = 2, Name = "South DC",  City = "Tampere" },
            new Warehouse { Id = 3, Name = "Harbor DC", City = "Turku" });

        db.Items.AddRange(
            new Item { Sku = "SKU-0001", Name = "Blue Widget",   Description = "Standard blue widget, 10cm",   Unit = "pcs" },
            new Item { Sku = "SKU-0002", Name = "Red Widget",    Description = "Standard red widget, 10cm",    Unit = "pcs" },
            new Item { Sku = "SKU-0003", Name = "Green Gadget",  Description = "Gadget with extra features",   Unit = "pcs" },
            new Item { Sku = "SKU-0004", Name = "Cardboard Box", Description = "30x30x30 shipping box",        Unit = "pcs" },
            new Item { Sku = "SKU-0005", Name = "Packing Tape",  Description = "50m clear tape roll",          Unit = "roll" },
            new Item { Sku = "SKU-0006", Name = "Bubble Wrap",   Description = "10m x 50cm protective wrap",   Unit = "roll" },
            new Item { Sku = "SKU-0007", Name = "Pallet",        Description = "Standard EUR pallet 1200x800", Unit = "pcs" });

        db.Inventory.AddRange(
            new InventoryRow { WarehouseId = 1, Sku = "SKU-0001", Quantity = 120 },
            new InventoryRow { WarehouseId = 1, Sku = "SKU-0002", Quantity = 80 },
            new InventoryRow { WarehouseId = 1, Sku = "SKU-0004", Quantity = 500 },
            new InventoryRow { WarehouseId = 1, Sku = "SKU-0005", Quantity = 60 },
            new InventoryRow { WarehouseId = 2, Sku = "SKU-0001", Quantity = 30 },
            new InventoryRow { WarehouseId = 2, Sku = "SKU-0003", Quantity = 15 },
            new InventoryRow { WarehouseId = 2, Sku = "SKU-0006", Quantity = 40 },
            new InventoryRow { WarehouseId = 2, Sku = "SKU-0007", Quantity = 12 },
            new InventoryRow { WarehouseId = 3, Sku = "SKU-0002", Quantity = 95 },
            new InventoryRow { WarehouseId = 3, Sku = "SKU-0003", Quantity = 5 },
            new InventoryRow { WarehouseId = 3, Sku = "SKU-0004", Quantity = 220 },
            new InventoryRow { WarehouseId = 3, Sku = "SKU-0007", Quantity = 8 });

        var now = DateTime.UtcNow;
        db.Shipments.AddRange(
            new Shipment
            {
                Id = 1, WarehouseId = 1, Status = "shipped", CreatedAt = now.AddDays(-3),
                Lines = new() { new() { Sku = "SKU-0001", Quantity = 10 }, new() { Sku = "SKU-0004", Quantity = 5 } }
            },
            new Shipment
            {
                Id = 2, WarehouseId = 1, Status = "pending", CreatedAt = now.AddHours(-1),
                Lines = new() { new() { Sku = "SKU-0002", Quantity = 4 } }
            },
            new Shipment
            {
                Id = 3, WarehouseId = 2, Status = "picking", CreatedAt = now.AddHours(-6),
                Lines = new() { new() { Sku = "SKU-0003", Quantity = 2 }, new() { Sku = "SKU-0006", Quantity = 1 } }
            },
            new Shipment
            {
                Id = 4, WarehouseId = 3, Status = "delivered", CreatedAt = now.AddDays(-10),
                Lines = new() { new() { Sku = "SKU-0007", Quantity = 3 } }
            },
            new Shipment
            {
                Id = 5, WarehouseId = 3, Status = "cancelled", CreatedAt = now.AddDays(-2),
                Lines = new() { new() { Sku = "SKU-0002", Quantity = 6 } }
            });

        db.SaveChanges();
    }
}
