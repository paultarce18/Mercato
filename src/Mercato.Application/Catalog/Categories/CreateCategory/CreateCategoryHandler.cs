using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Domain.Catalog;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Catalog.Categories.CreateCategory;

/// <summary>
/// Handles <see cref="CreateCategoryCommand"/>: create through the domain, add, save.
/// </summary>
public sealed class CreateCategoryHandler : IRequestHandler<CreateCategoryCommand, Guid>
{
    private readonly ILogger<CreateCategoryHandler> logger;

    private readonly ICategoryRepository categoryRepository;
    private readonly IUnitOfWork unitOfWork;

    public CreateCategoryHandler(ICategoryRepository categoryRepository, IUnitOfWork unitOfWork, ILogger<CreateCategoryHandler> logger)
    {
        this.categoryRepository = categoryRepository;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task<Guid> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        // 1. The domain creates the object and checks its rules (name not empty, max length).
        var category = Category.Create(request.Name);

        // 2. Still only in memory: EF Core now knows this category must be inserted.
        categoryRepository.Add(category);

        // 3. The INSERT is sent here, in one transaction (ADR-029: the handler saves explicitly).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // A business event worth finding later: Information level, identifiers as named values.
        logger.LogInformation("Category {CategoryId} created with name {CategoryName}", category.Id, category.Name);

        return category.Id;
    }
}
