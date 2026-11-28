using FluentValidation;
using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Categories.CreateCategory;

/// <summary>
/// Input rules for <see cref="CreateCategoryCommand"/>. They run before the handler,
/// so the user gets a clear message per field instead of an exception from the domain.
/// </summary>
public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator()
    {
        // The limit comes from the domain constant, so the rule exists in one place only.
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(Category.NameMaxLength);
    }
}
