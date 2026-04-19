using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<WmsDb>(o => o.UseSqlite("Data Source=wms.db"));
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WmsDb>();
    db.Database.EnsureCreated();
    WmsDb.Seed(db);
}

app.MapOpenApi();

app.MapGet("/warehouses", (WmsDb db) => db.Warehouses.OrderBy(w => w.Id).ToListAsync())
    .WithName("getWarehouses").WithSummary("List all warehouses.");

app.MapGet("/items", (WmsDb db, string? q) =>
    db.Items.Where(i => q == null || EF.Functions.Like(i.Sku, $"%{q}%") || EF.Functions.Like(i.Name, $"%{q}%"))
        .OrderBy(i => i.Sku).Take(50).ToListAsync())
    .WithName("searchItems").WithSummary("Search items by SKU or name.");

app.MapGet("/inventory/{warehouseId:int}", (int warehouseId, WmsDb db) =>
    (from inv in db.Inventory
     join it in db.Items on inv.Sku equals it.Sku
     where inv.WarehouseId == warehouseId
     orderby inv.Sku
     select new { inv.Sku, it.Name, inv.Quantity, it.Unit }).ToListAsync())
    .WithName("getInventory").WithSummary("Get current inventory for a warehouse.");

app.MapGet("/shipments", (WmsDb db, string? status) =>
    db.Shipments.Where(s => status == null || s.Status == status)
        .OrderByDescending(s => s.CreatedAt).Take(100)
        .Select(s => new { s.Id, s.WarehouseId, s.Status, s.CreatedAt }).ToListAsync())
    .WithName("listShipments").WithSummary("List recent shipments, optionally filtered by status.");

app.MapGet("/shipments/{id:int}", async (int id, WmsDb db) =>
{
    var header = await (from s in db.Shipments
                        join w in db.Warehouses on s.WarehouseId equals w.Id
                        where s.Id == id
                        select new { s.Id, s.WarehouseId, WarehouseName = w.Name, s.Status, s.CreatedAt }).FirstOrDefaultAsync();
    if (header is null) return Results.NotFound();
    var lines = await (from l in db.ShipmentLines
                       join it in db.Items on l.Sku equals it.Sku
                       where l.ShipmentId == id
                       orderby l.Sku
                       select new { l.Sku, it.Name, l.Quantity, it.Unit }).ToListAsync();
    return Results.Ok(new { header, lines });
}).WithName("getShipmentDetails").WithSummary("Get a shipment header plus its line items.");

app.Run();

public class WmsDb(DbContextOptions<WmsDb> options) : DbContext(options)
{
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<InventoryRow> Inventory => Set<InventoryRow>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentLine> ShipmentLines => Set<ShipmentLine>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Item>().HasKey(i => i.Sku);
        b.Entity<InventoryRow>().HasKey(i => new { i.WarehouseId, i.Sku });
    }

    public static void Seed(WmsDb db)
    {
        if (db.Warehouses.Any()) return;
        var now = DateTime.UtcNow;
        db.Warehouses.AddRange(
            new(1, "North DC", "Helsinki"), new(2, "South DC", "Tampere"), new(3, "Harbor DC", "Turku"));
        db.Items.AddRange(
            new("SKU-0001", "Blue Widget",   "Standard blue widget, 10cm",   "pcs"),
            new("SKU-0002", "Red Widget",    "Standard red widget, 10cm",    "pcs"),
            new("SKU-0003", "Green Gadget",  "Gadget with extra features",   "pcs"),
            new("SKU-0004", "Cardboard Box", "30x30x30 shipping box",        "pcs"),
            new("SKU-0005", "Packing Tape",  "50m clear tape roll",          "roll"),
            new("SKU-0006", "Bubble Wrap",   "10m x 50cm protective wrap",   "roll"),
            new("SKU-0007", "Pallet",        "Standard EUR pallet 1200x800", "pcs"));
        db.Inventory.AddRange(
            new(1, "SKU-0001", 120), new(1, "SKU-0002",  80), new(1, "SKU-0004", 500), new(1, "SKU-0005", 60),
            new(2, "SKU-0001",  30), new(2, "SKU-0003",  15), new(2, "SKU-0006",  40), new(2, "SKU-0007", 12),
            new(3, "SKU-0002",  95), new(3, "SKU-0003",   5), new(3, "SKU-0004", 220), new(3, "SKU-0007",  8));
        db.Shipments.AddRange(
            new(1, 1, "shipped",   now.AddDays(-3)),
            new(2, 1, "pending",   now.AddHours(-1)),
            new(3, 2, "picking",   now.AddHours(-6)),
            new(4, 3, "delivered", now.AddDays(-10)),
            new(5, 3, "cancelled", now.AddDays(-2)));
        db.ShipmentLines.AddRange(
            new(1, 1, "SKU-0001", 10), new(2, 1, "SKU-0004", 5), new(3, 2, "SKU-0002", 4),
            new(4, 3, "SKU-0003",  2), new(5, 3, "SKU-0006", 1), new(6, 4, "SKU-0007", 3),
            new(7, 5, "SKU-0002",  6));
        db.SaveChanges();
    }
}

public record Warehouse(int Id, string Name, string City);
public record Item(string Sku, string Name, string? Description, string Unit);
public record InventoryRow(int WarehouseId, string Sku, int Quantity);
public record Shipment(int Id, int WarehouseId, string Status, DateTime CreatedAt);
public record ShipmentLine(int Id, int ShipmentId, string Sku, int Quantity);
