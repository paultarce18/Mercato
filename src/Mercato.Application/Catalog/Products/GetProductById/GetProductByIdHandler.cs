using MediatR;

namespace Mercato.Application.Catalog.Products.GetProductById;

/// <summary>
/// Handles <see cref="GetProductByIdQuery"/>. MediatR finds this class through the
/// IRequestHandler interface and calls Handle when the query is sent.
/// </summary>
public sealed class GetProductByIdHandler : IRequestHandler<GetProductByIdQuery, ProductDto?>
{
    private readonly IProductQueries productQueries;

    // The container passes in the Infrastructure class that implements IProductQueries.
    public GetProductByIdHandler(IProductQueries productQueries)
    {
        this.productQueries = productQueries;
    }

    public Task<ProductDto?> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        // A read has no business rules, so the handler only passes the question on.
        return productQueries.GetByIdAsync(request.ProductId, cancellationToken);
    }
}
