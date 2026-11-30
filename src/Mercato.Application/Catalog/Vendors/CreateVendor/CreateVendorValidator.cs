using FluentValidation;
using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Vendors.CreateVendor;

/// <summary>
///     Input rules for <see cref="CreateVendorCommand" />. They run before the handler,
///     so the user gets a clear message per field instead of an exception from the domain.
/// </summary>
public sealed class CreateVendorValidator : AbstractValidator<CreateVendorCommand>
{
    public CreateVendorValidator()
    {
        // The limit comes from the domain constant, so the rule exists in one place only.
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(Vendor.NameMaxLength);
        RuleFor(command => command.ContactEmail)
            .NotEmpty().MaximumLength(Vendor.ContactEmailMaxLength)
            .EmailAddress();
    }
}
