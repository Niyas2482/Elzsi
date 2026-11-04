using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Inventory;

// ---------- setup: units, categories, stores ----------

public class SaveUnitDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public byte DecimalPlaces { get; set; }
}

public class UnitDto
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public byte DecimalPlaces { get; set; }
    public bool IsActive { get; set; }
}

public class SaveCategoryDto
{
    public string Name { get; set; } = "";
}

public class CategoryDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int MaterialCount { get; set; }
}

public class SaveLocationDto
{
    public string Name { get; set; } = "";
    public LocationType LocationType { get; set; }
    public long? ProjectId { get; set; }          // required for a project store, empty for a warehouse
}

public class LocationDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public LocationType LocationType { get; set; }
    public long? ProjectId { get; set; }
    public string? ProjectCode { get; set; }
    public string? ProjectName { get; set; }
    public bool IsActive { get; set; }
    public int StockLines { get; set; }           // materials currently held here
}

// ---------- materials ----------

public class SaveMaterialDto
{
    public string Name { get; set; } = "";
    public long CategoryId { get; set; }
    public long UnitId { get; set; }
    public decimal StandardUnitCost { get; set; }
    public decimal MinimumStock { get; set; }
    public string? Description { get; set; }
}

public class UpdateMaterialDto : SaveMaterialDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class MaterialListQuery : PagedQuery
{
    public long? CategoryId { get; set; }
    public bool? IsActive { get; set; }
    public bool? LowStockOnly { get; set; }
}

public class MaterialDto
{
    public long Id { get; set; }
    public string MaterialCode { get; set; } = "";
    public string Name { get; set; } = "";
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public long UnitId { get; set; }
    public string UnitCode { get; set; } = "";
    public int UnitDecimals { get; set; }
    public decimal StandardUnitCost { get; set; }
    public decimal MinimumStock { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public decimal TotalStock { get; set; }       // across the stores this user may see
    public bool IsLowStock { get; set; }
    public bool HasMovements { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class StockLevelDto
{
    public long LocationId { get; set; }
    public string LocationName { get; set; } = "";
    public LocationType LocationType { get; set; }
    public string? ProjectCode { get; set; }
    public decimal Quantity { get; set; }
}

public class MaterialDetailDto
{
    public MaterialDto Material { get; set; } = new();
    public List<StockLevelDto> Stock { get; set; } = new();
}

public class LowStockDto
{
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal MinimumStock { get; set; }
    public decimal TotalStock { get; set; }
    public decimal Shortfall { get; set; }
}

// ---------- balances and movements ----------

public class BalanceListQuery : PagedQuery
{
    public long? MaterialId { get; set; }
    public long? LocationId { get; set; }
    public long? ProjectId { get; set; }
}

public class StockBalanceDto
{
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public long LocationId { get; set; }
    public string LocationName { get; set; } = "";
    public LocationType LocationType { get; set; }
    public string? ProjectCode { get; set; }
    public decimal Quantity { get; set; }
    public decimal MinimumStock { get; set; }
}

public class CreateMovementDto
{
    public MovementType MovementType { get; set; }
    public long MaterialId { get; set; }
    public long? ProjectId { get; set; }
    public long? SourceLocationId { get; set; }
    public long? DestinationLocationId { get; set; }
    public decimal Quantity { get; set; }
    public DateOnly TransactionDate { get; set; }
    public string? Reference { get; set; }
    public string? Reason { get; set; }
    public Guid? IdempotencyKey { get; set; }     // send the same key again to retry safely
}

public class ReverseMovementDto
{
    public string Reason { get; set; } = "";
}

public class StockCountDto
{
    public long MaterialId { get; set; }
    public long LocationId { get; set; }
    public decimal CountedQuantity { get; set; }
    public DateOnly? TransactionDate { get; set; }
    public string? Reason { get; set; }
    public Guid? IdempotencyKey { get; set; }
}

public class CountResultDto
{
    public bool NoDifference { get; set; }
    public decimal SystemQuantity { get; set; }
    public decimal CountedQuantity { get; set; }
    public StockMovementDto? Movement { get; set; }
}

public class MovementListQuery : PagedQuery
{
    public long? MaterialId { get; set; }
    public long? LocationId { get; set; }
    public long? ProjectId { get; set; }
    public MovementType? Type { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class StockMovementDto
{
    public long Id { get; set; }
    public long MaterialId { get; set; }
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public MovementType MovementType { get; set; }
    public decimal Quantity { get; set; }
    public long? SourceLocationId { get; set; }
    public string? SourceLocationName { get; set; }
    public long? DestinationLocationId { get; set; }
    public string? DestinationLocationName { get; set; }
    public long? ProjectId { get; set; }
    public string? ProjectCode { get; set; }
    public DateOnly TransactionDate { get; set; }
    public DateTime PostedAt { get; set; }
    public string? Reference { get; set; }
    public string? ReferenceType { get; set; }     // "GoodsReceipt" for stock that came from a purchase
    public string? Reason { get; set; }
    public decimal? CountedQuantity { get; set; }
    public decimal? SystemQuantity { get; set; }
    public long? ReversesMovementId { get; set; }
    public bool IsReversed { get; set; }
    public string? PostedByName { get; set; }
    public bool CanReverse { get; set; }          // worked out by the server for the current user
}