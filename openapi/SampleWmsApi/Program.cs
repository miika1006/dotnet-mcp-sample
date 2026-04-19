using Microsoft.EntityFrameworkCore;
using SampleWmsApi.Data;
using SampleWmsApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<WmsDbContext>(o => o.UseSqlite("Data Source=wms.db"));
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WmsDbContext>();
    db.Database.EnsureCreated();
    WmsDbContext.Seed(db);
}

app.MapOpenApi();

app.MapGet("/warehouses", async (WmsDbContext db) =>
    await db.Warehouses.OrderBy(w => w.Id).ToListAsync())
    .WithName("getWarehouses")
    .WithSummary("List all warehouses.")
    .WithDescription("Returns every warehouse in the WMS.");

app.MapGet("/items", async (WmsDbContext db, string? q) =>
{
    var query = db.Items.AsQueryable();
    if (!string.IsNullOrWhiteSpace(q))
    {
        var like = $"%{q}%";
        query = query.Where(i => EF.Functions.Like(i.Sku, like) || EF.Functions.Like(i.Name, like));
    }
    return await query.OrderBy(i => i.Sku).Take(50).ToListAsync();
})
    .WithName("searchItems")
    .WithSummary("Search items by SKU or name.")
    .WithDescription("Case-insensitive partial match on SKU or name. Omit q to list all items (capped at 50).");

app.MapGet("/inventory/{warehouseId:int}", async (int warehouseId, WmsDbContext db) =>
{
    var rows = await (
        from inv in db.Inventory
        join it in db.Items on inv.Sku equals it.Sku
        where inv.WarehouseId == warehouseId
        orderby inv.Sku
        select new InventoryDto(inv.Sku, it.Name, inv.Quantity, it.Unit)
    ).ToListAsync();
    return Results.Ok(rows);
})
    .WithName("getInventory")
    .WithSummary("Get current inventory for a warehouse.")
    .WithDescription("Returns all stocked SKUs for the given warehouse with item names and units.");

app.MapGet("/shipments", async (WmsDbContext db, string? status) =>
{
    var query = db.Shipments.AsQueryable();
    if (!string.IsNullOrWhiteSpace(status))
    {
        query = query.Where(s => s.Status == status);
    }
    return await query
        .OrderByDescending(s => s.CreatedAt)
        .Take(100)
        .Select(s => new ShipmentDto(s.Id, s.WarehouseId, s.Status, s.CreatedAt))
        .ToListAsync();
})
    .WithName("listShipments")
    .WithSummary("List recent shipments, optionally filtered by status.")
    .WithDescription("Status must be one of: pending, picking, shipped, delivered, cancelled.");

app.MapGet("/shipments/{id:int}", async (int id, WmsDbContext db) =>
{
    var header = await (
        from s in db.Shipments
        join w in db.Warehouses on s.WarehouseId equals w.Id
        where s.Id == id
        select new { s.Id, s.WarehouseId, WarehouseName = w.Name, s.Status, s.CreatedAt }
    ).FirstOrDefaultAsync();

    if (header is null) return Results.NotFound();

    var lines = await (
        from l in db.ShipmentLines
        join it in db.Items on l.Sku equals it.Sku
        where l.ShipmentId == id
        orderby l.Sku
        select new ShipmentLineDto(l.Sku, it.Name, l.Quantity, it.Unit)
    ).ToListAsync();

    return Results.Ok(new ShipmentDetailsDto(header.Id, header.WarehouseId, header.WarehouseName, header.Status, header.CreatedAt, lines));
})
    .WithName("getShipmentDetails")
    .WithSummary("Get a shipment header plus its line items.");

app.Run();
