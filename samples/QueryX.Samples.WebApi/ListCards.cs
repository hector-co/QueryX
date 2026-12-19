using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace QueryX.Samples.WebApi;

public sealed record ListCards(QueryRequest Query, Expression<Func<Card, bool>>? TrustedPredicate = null) : IRequest<CardPage>;
public sealed record CardDto(int Id, string Title, int EstimatedPoints);
public sealed record CardPage(IReadOnlyList<CardDto> Items, int TotalCount);

public sealed class ListCardsHandler(CardsDb database) : IRequestHandler<ListCards, CardPage>
{
    internal static QueryProfile<Card> CreateProfile() => new QueryProfile<Card>()
        .Map("number", card => card.Id, uniqueSort: true)
        .Map("bTitle", card => card.Title)
        .MapPredicate<int>("estimatedPoints", operand => operand is
        { Kind: QueryOperandKind.Literal, FoldCase: false, Values: [ConstantExpression { Value: int points }] }
            ? operand.Operator switch
            {
                "<" => card => card.Points * 2 < points,
                "==" => card => card.Points * 2 == points,
                ">" => card => card.Points * 2 > points,
                _ => null
            }
            : null)
        .WithSort("estimatedPoints", card => card.Points * 2)
        .WithTieBreaker(card => card.Id);

    public async Task<CardPage> Handle(ListCards request, CancellationToken cancellationToken)
    {
        var source = database.Cards.AsNoTracking().Where(card => card.Visible);
        var filtered = source.ApplyQuery(request.Query, trustedPredicate: request.TrustedPredicate);
        var page = filtered.ApplyOrderingAndPaging(request.Query);
        var count = await filtered.CountAsync(cancellationToken);
        var items = await page.Select(card => new CardDto(card.Id, card.Title, card.Points * 2)).ToListAsync(cancellationToken);
        return new CardPage(items, count);
    }
}