namespace Elzsi.Api.Entities;

public enum LocationType : byte { Warehouse = 0, ProjectSite = 1 }

public enum MovementType : byte { Receipt = 0, Issue = 1, Transfer = 2, Return = 3, Adjustment = 4, StockCount = 5, Reversal = 6 }

public class InventoryLocation
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string Name { get; set; } = "";
    public LocationType LocationType { get; set; }

    // A project store belongs to one project. A warehouse belongs to the company.
    public long? ProjectId { get; set; }
    public Project? Project { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
}

// How much of one material is in one location. Only the stock service writes this,
// in the same save as the movement that changes it.
public class StockBalance
{
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public long LocationId { get; set; }
    public InventoryLocation Location { get; set; } = null!;

    public decimal QuantityOnHand { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// The ledger. Only ever added. Never edited, never deleted. A mistake is undone by a Reversal.
public class StockMovement
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public long? ProjectId { get; set; }
    public Project? Project { get; set; }

    public long? SourceLocationId { get; set; }
    public InventoryLocation? SourceLocation { get; set; }

    public long? DestinationLocationId { get; set; }
    public InventoryLocation? DestinationLocation { get; set; }

    public MovementType MovementType { get; set; }
    public decimal Quantity { get; set; }                 // always positive; the type says the direction

    public long UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;
    public decimal? UnitCost { get; set; }                // the material's standard cost at that moment

    public DateOnly TransactionDate { get; set; }
    public DateTime PostedAt { get; set; } = DateTime.UtcNow;

    public string? Reference { get; set; }                // for example a delivery challan number
    public string? ReferenceType { get; set; }            // used by purchasing later (GoodsReceipt)
    public long? ReferenceId { get; set; }
    public string? Reason { get; set; }

    public decimal? CountedQuantity { get; set; }         // for a stock count
    public decimal? SystemQuantity { get; set; }

    public long? ReversesMovementId { get; set; }
    public Guid? IdempotencyKey { get; set; }

    public long CreatedBy { get; set; }
}