using System.Text.RegularExpressions;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class MaterialListQueryValidator : PagedQueryValidator<MaterialListQuery> { }
public class BalanceListQueryValidator : PagedQueryValidator<BalanceListQuery> { }

public class MovementListQueryValidator : PagedQueryValidator<MovementListQuery>
{
    public MovementListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public class SaveUnitValidator : AbstractValidator<SaveUnitDto>
{
    public SaveUnitValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Unit code is required.")
            .Matches("^[A-Za-z0-9]{1,10}$").WithMessage("Unit code is 1 to 10 letters or digits.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("Unit name is required.")
            .MaximumLength(50).WithMessage("Unit name is too long (max 50).");
        RuleFor(x => x.DecimalPlaces).InclusiveBetween((byte)0, (byte)3).WithMessage("Decimal places must be 0 to 3.");
    }
}

public class SaveCategoryValidator : AbstractValidator<SaveCategoryDto>
{
    public SaveCategoryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(100).WithMessage("Category name is too long (max 100).");
    }
}

public class SaveLocationValidator : AbstractValidator<SaveLocationDto>
{
    public SaveLocationValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Store name is required.")
            .MaximumLength(100).WithMessage("Store name is too long (max 100).");
        RuleFor(x => x.LocationType).IsInEnum().WithMessage("Choose Warehouse or ProjectSite.");
        RuleFor(x => x.ProjectId).NotNull().WithMessage("A project store needs a project.")
            .When(x => x.LocationType == LocationType.ProjectSite);
        RuleFor(x => x.ProjectId).Null().WithMessage("A warehouse does not belong to a project.")
            .When(x => x.LocationType == LocationType.Warehouse);
    }
}

public class SaveMaterialValidator : AbstractValidator<SaveMaterialDto>
{
    public SaveMaterialValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Material name is required.")
            .MaximumLength(200).WithMessage("Material name is too long (max 200).");
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Choose a category.");
        RuleFor(x => x.UnitId).GreaterThan(0).WithMessage("Choose a unit.");
        RuleFor(x => x.StandardUnitCost)
            .GreaterThanOrEqualTo(0).WithMessage("Cost cannot be negative.")
            .LessThanOrEqualTo(InventoryRules.MaxQuantity).WithMessage("Cost is too large.")
            .PrecisionScale(18, 4, false).WithMessage("Cost can have at most 4 decimal places.");
        RuleFor(x => x.MinimumStock)
            .GreaterThanOrEqualTo(0).WithMessage("Minimum stock cannot be negative.")
            .LessThanOrEqualTo(InventoryRules.MaxQuantity).WithMessage("Minimum stock is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Minimum stock can have at most 3 decimal places.");
        RuleFor(x => x.Description).MaximumLength(500).WithMessage("Description is too long (max 500).");
    }
}

public class UpdateMaterialValidator : AbstractValidator<UpdateMaterialDto>
{
    public UpdateMaterialValidator()
    {
        Include(new SaveMaterialValidator());
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class CreateMovementValidator : AbstractValidator<CreateMovementDto>
{
    public CreateMovementValidator()
    {
        RuleFor(x => x.MovementType).IsInEnum().WithMessage("Choose a movement type.")
            .Must(InventoryRules.IsPostable).WithMessage("Use the stock count or reverse option for this type.");
        RuleFor(x => x.MaterialId).GreaterThan(0).WithMessage("Choose a material.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be more than zero.")
            .LessThanOrEqualTo(InventoryRules.MaxQuantity).WithMessage("Quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");

        RuleFor(x => x).Custom((x, ctx) =>
        {
            var problem = InventoryRules.CheckLocations(x.MovementType, x.SourceLocationId, x.DestinationLocationId);
            if (problem is not null) ctx.AddFailure("SourceLocationId", problem);
        });

        RuleFor(x => x.TransactionDate).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        RuleFor(x => x.TransactionDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("A movement cannot be dated in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("Date is not valid.")
            .When(x => x.TransactionDate != default);

        RuleFor(x => x.Reference).MaximumLength(100).WithMessage("Reference is too long (max 100).");
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("Reason is too long (max 500).");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Give a reason for the adjustment.")
            .When(x => x.MovementType == MovementType.Adjustment);
        RuleFor(x => x.IdempotencyKey).NotEqual(Guid.Empty).When(x => x.IdempotencyKey.HasValue)
            .WithMessage("The request key is not valid.");
    }
}

public class ReverseMovementValidator : AbstractValidator<ReverseMovementDto>
{
    public ReverseMovementValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

public class StockCountValidator : AbstractValidator<StockCountDto>
{
    public StockCountValidator()
    {
        RuleFor(x => x.MaterialId).GreaterThan(0).WithMessage("Choose a material.");
        RuleFor(x => x.LocationId).GreaterThan(0).WithMessage("Choose a location.");
        RuleFor(x => x.CountedQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("The counted quantity cannot be negative.")
            .LessThanOrEqualTo(InventoryRules.MaxQuantity).WithMessage("The counted quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");
        RuleFor(x => x.TransactionDate)
            .Must(d => d!.Value <= IndiaTime.Today).WithMessage("A count cannot be dated in the future.")
            .When(x => x.TransactionDate.HasValue);
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("Reason is too long (max 500).");
    }
}