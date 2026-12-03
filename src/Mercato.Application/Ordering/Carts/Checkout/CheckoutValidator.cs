using FluentValidation;
using Mercato.Domain.Ordering;

namespace Mercato.Application.Ordering.Carts.Checkout;

/// <summary>
/// Input rules for <see cref="CheckoutCommand"/>: the shape of the shipping address. Whether the
/// cart can be checked out (not empty, no expired hold) depends on current state, so those are
/// business rules in the Cart aggregate and result in a 409.
/// </summary>
public sealed class CheckoutValidator : AbstractValidator<CheckoutCommand>
{
    public CheckoutValidator()
    {
        RuleFor(command => command.CustomerId).NotEmpty();

        // The limits come from the domain constants, so each exists in one place only.
        RuleFor(command => command.Recipient).NotEmpty().MaximumLength(ShippingAddress.RecipientMaxLength);
        RuleFor(command => command.Street).NotEmpty().MaximumLength(ShippingAddress.StreetMaxLength);
        RuleFor(command => command.PostalCode).NotEmpty().MaximumLength(ShippingAddress.PostalCodeMaxLength);
        RuleFor(command => command.City).NotEmpty().MaximumLength(ShippingAddress.CityMaxLength);
        RuleFor(command => command.Country).NotEmpty().MaximumLength(ShippingAddress.CountryMaxLength);
    }
}
