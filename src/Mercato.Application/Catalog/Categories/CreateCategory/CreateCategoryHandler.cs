using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Categories.CreateCategory;

/// <summary>
/// Handles <see cref="CreateCategoryCommand"/>: create through the domain, add, save.
/// </summary>
public sealed class CreateCategoryHandler : IRequestHandler<CreateCategoryCommand, Guid>
{
    private readonly ICategoryRepository categoryRepository;
    private readonly IUnitOfWork unitOfWork;

    public CreateCategoryHandler(ICategoryRepository categoryRepository, IUnitOfWork unitOfWork)
    {
        this.categoryRepository = categoryRepository;
        this.unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        // 1. The domain creates the object and checks its rules (name not empty, max length).
        var category = Category.Create(request.Name);

        // 2. Still only in memory: EF Core now knows this category must be inserted.
        categoryRepository.Add(category);

        // 3. The INSERT is sent here, in one transaction (ADR-029: the handler saves explicitly).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return category.Id;
    }
}
