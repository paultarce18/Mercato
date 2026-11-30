using FluentValidation;
using Mercato.Application.Catalog.Categories;
using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Products.UpdateProduct;

/// <summary>
/// Input rules for <see cref="UpdateProductCommand"/>. Whether the product itself exists is not
/// checked here: that is the handler's job and results in a 404, not a 400.
/// </summary>
public sealed class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductValidator(ICategoryQueries categoryQueries)
    {
        // Within one field, stop at the first failed rule.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.Name).NotEmpty().MaximumLength(Product.NameMaxLength);

        // The description may be empty, but not missing.
        RuleFor(command => command.Description).NotNull().MaximumLength(Product.DescriptionMaxLength);

        RuleFor(command => command.ImageUrl).MaximumLength(Product.ImageUrlMaxLength);

        RuleFor(command => command.CategoryId)
            .NotEmpty()
            .MustAsync(categoryQueries.ExistsActiveAsync)
            .WithMessage("The category does not exist or is not active.");
    }
}
