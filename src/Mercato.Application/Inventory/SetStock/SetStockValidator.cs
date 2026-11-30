using FluentValidation;

namespace Mercato.Application.Inventory.SetStock;

/// <summary>
/// Input rules for <see cref="SetStockCommand"/>. Only what the request alone can tell:
/// "not below what is already promised to customers" depends on current state, so it is a
/// business rule in the domain and results in a 409, not a 400.
/// </summary>
public sealed class SetStockValidator : AbstractValidator<SetStockCommand>
{
    public SetStockValidator()
    {
        RuleFor(command => command.Quantity).GreaterThanOrEqualTo(0);
    }
}
