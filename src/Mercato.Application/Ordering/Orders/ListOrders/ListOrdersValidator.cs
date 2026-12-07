using FluentValidation;

namespace Mercato.Application.Ordering.Orders.ListOrders;

/// <summary>
/// Input rules for <see cref="ListOrdersQuery"/>: sane paging values, with a capped page size.
/// </summary>
public sealed class ListOrdersValidator : AbstractValidator<ListOrdersQuery>
{
    public const int MaxPageSize = 100;

    public ListOrdersValidator()
    {
        RuleFor(query => query.CustomerId).NotEmpty();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}
