using FluentValidation;
using Mercato.Application.Catalog.Categories;
using Mercato.Application.Catalog.Vendors;
using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Products.CreateProduct;

/// <summary>
/// Input rules for <see cref="CreateProductCommand"/>. Besides the shape of the fields it checks
/// three things that need the database: the vendor and category exist, and the SKU is free.
/// </summary>
public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    // A validator can take dependencies like any other class; the container creates one per request.
    public CreateProductValidator(
        IVendorQueries vendorQueries,
        ICategoryQueries categoryQueries,
        IProductQueries productQueries)
    {
        // Within one field, stop at the first failed rule: no database check for an empty id,
        // and one message per field instead of two.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.Name).NotEmpty().MaximumLength(Product.NameMaxLength);

        // The description may be empty, but not missing.
        RuleFor(command => command.Description).NotNull().MaximumLength(Product.DescriptionMaxLength);

        RuleFor(command => command.Price)
            .GreaterThan(0m)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true); // At most two decimals, as Money requires.

        RuleFor(command => command.ImageUrl).MaximumLength(Product.ImageUrlMaxLength);

        // MustAsync runs a check that needs the database. The port method fits directly:
        // it takes the value and a cancellation token and returns true when the rule holds.
        RuleFor(command => command.VendorId)
            .NotEmpty()
            .MustAsync(vendorQueries.ExistsActiveAsync)
            .WithMessage("The vendor does not exist or is not active.");

        RuleFor(command => command.CategoryId)
            .NotEmpty()
            .MustAsync(categoryQueries.ExistsActiveAsync)
            .WithMessage("The category does not exist or is not active.");

        // This rule needs two fields (vendor and SKU), so the lambda also receives the whole command.
        // The SKU is trimmed because the domain stores it trimmed.
        RuleFor(command => command.Sku)
            .NotEmpty()
            .MaximumLength(Product.SkuMaxLength)
            .MustAsync(async (command, sku, cancellationToken) =>
                !await productQueries.SkuExistsAsync(command.VendorId, sku.Trim(), cancellationToken).ConfigureAwait(false))
            .WithMessage("This vendor already has a product with this SKU.");
    }
}
