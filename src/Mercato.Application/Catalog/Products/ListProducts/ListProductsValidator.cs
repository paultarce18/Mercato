using FluentValidation;
using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Products.ListProducts;

/// <summary>
/// Input rules for <see cref="ListProductsQuery"/>. The page size has an upper limit so that
/// no client can ask the database for a million rows in one request.
/// </summary>
public sealed class ListProductsValidator : AbstractValidator<ListProductsQuery>
{
    public const int MaxPageSize = 100;

    public ListProductsValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(query => query.Search).MaximumLength(Product.NameMaxLength);
    }
}
