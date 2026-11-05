namespace Elzsi.Api.Entities;

public class UnitOfMeasure
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string Code { get; set; } = "";        // kg, bag, cum ...
    public string Name { get; set; } = "";
    public byte DecimalPlaces { get; set; }       // how many decimals a quantity may have (bags: 0, kg: 2)
    public bool IsActive { get; set; } = true;
}

public class MaterialCategory
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class Material
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string MaterialCode { get; set; } = "";        // generated, e.g. MAT-000001
    public string Name { get; set; } = "";

    public long CategoryId { get; set; }
    public MaterialCategory Category { get; set; } = null!;

    public long UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    public decimal StandardUnitCost { get; set; }
    public decimal MinimumStock { get; set; }             // below this total, the material shows as low stock
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}