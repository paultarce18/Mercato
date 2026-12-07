using MediatR;

namespace Mercato.Application.Ordering.Carts.GetCart;

/// <summary>
/// Handles <see cref="GetCartQuery"/>. Whether a hold has expired depends on the current time,
/// so the handler takes "now" from the injected clock and passes it to the query.
/// </summary>
public sealed class GetCartHandler : IRequestHandler<GetCartQuery, CartDto>
{
    private readonly ICartQueries cartQueries;
    private readonly TimeProvider timeProvider;

    public GetCartHandler(ICartQueries cartQueries, TimeProvider timeProvider)
    {
        this.cartQueries = cartQueries;
        this.timeProvider = timeProvider;
    }

    public async Task<CartDto> Handle(GetCartQuery request, CancellationToken cancellationToken)
    {
        CartDto? cart = await cartQueries
            .GetActiveByCustomerIdAsync(request.CustomerId, timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        // No cart row is a normal state ("nothing added yet"), so the answer is an empty cart, not a 404.
        return cart ?? CartDto.Empty;
    }
}
