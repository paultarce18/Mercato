using FluentValidation;

namespace Mercato.Application.Ordering.Carts.SetCartItem;

/// <summary>
/// Input rules for <see cref="SetCartItemCommand"/>. Whether enough stock exists is not checked
/// here: it depends on current state, so it is a business rule in the domain (409, not 400).
/// </summary>
public sealed class SetCartItemValidator : AbstractValidator<SetCartItemCommand>
{
    /// <summary>Upper limit per cart line, so one request cannot hold a vendor's whole stock by accident.</summary>
    public const int MaxQuantityPerItem = 100;

    public SetCartItemValidator()
    {
        RuleFor(command => command.CustomerId).NotEmpty();
        RuleFor(command => command.ProductId).NotEmpty();

        // Zero is not allowed: taking a product out of the cart is its own use case (remove item).
        RuleFor(command => command.Quantity).InclusiveBetween(1, MaxQuantityPerItem);
    }
}
