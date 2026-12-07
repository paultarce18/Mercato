using FluentValidation;

namespace Mercato.Application.Catalog.Products.ChangeProductPrice;

/// <summary>
/// Input rules for <see cref="ChangeProductPriceCommand"/>: the same price rules as when a product is created.
/// </summary>
public sealed class ChangeProductPriceValidator : AbstractValidator<ChangeProductPriceCommand>
{
    public ChangeProductPriceValidator()
    {
        RuleFor(command => command.Price)
            .GreaterThan(0m)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true); // At most two decimals, as Money requires.
    }
}
