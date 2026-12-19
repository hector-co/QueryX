using System.Linq.Expressions;

namespace QueryX.Tests;

public class CompositeFilterTests
{
    private sealed record Detail(int Quantity, int Stock);
    private sealed record Order(bool Cancelled, Detail[]? Details);
    private sealed record Row(int Id, string? Name, Order[]? Orders);

    private static readonly Row[] Rows =
    [
        new(1, "One", [new(false, [new(2, 1), new(1, 3)])]),
        new(2, null, null),
        new(3, "Three", []),
        new(4, "Four", [new(true, null)])
    ];

    private static QueryProfile<Row> Profile(List<int>? occurrences = null)
    {
        var details = new QueryProfile<Detail>().Map("quantity", detail => detail.Quantity).Map("stock", detail => detail.Stock)
            .MapPredicate<int>("estimated", operand => operand is { Operator: "<", Values: [ConstantExpression { Value: int limit }] }
                && operand.Kind == QueryOperandKind.Literal ? detail => detail.Quantity * 2 < limit : null);
        var orders = new QueryProfile<Order>().Map("cancelled", order => order.Cancelled)
            .MapCollection("details", order => order.Details, details);
        return new QueryProfile<Row>().Map("name", row => row.Name).MapCollection("orders", row => row.Orders, orders)
            .MapPredicate<int>("estimated", operand =>
            {
                if (operand is not { Operator: "<", Kind: QueryOperandKind.Literal, Values: [ConstantExpression { Value: int limit }] })
                    return null;
                occurrences?.Add(limit);
                return row => row.Id * 2 < limit;
            });
    }

    [Theory]
    [InlineData("orders(details(quantity > stock))", 1)]
    [InlineData("orders(details(estimated < 3))", 1)]
    [InlineData("orders(details# == 2 & !cancelled)", 1)]
    [InlineData("orders*(details*(quantity < stock))", 2, 3, 4)]
    [InlineData("orders# == 0", 2, 3)]
    [InlineData("name# == null | name# == 3", 1, 2)]
    public void EvaluatesScopedPredicates(string filter, params int[] expected) =>
        Assert.Equal(expected, Rows.AsQueryable().Where(QueryFilter.Create(filter, Profile())).Select(row => row.Id));

    [Fact]
    public void CustomFactoriesRunPerOccurrenceInBooleanOrder()
    {
        var occurrences = new List<int>();
        var predicate = QueryFilter.Create("estimated < 3 | !(estimated < 7)", Profile(occurrences));
        Assert.Equal(new[] { 3, 7 }, occurrences);
        Assert.Equal(new[] { 1, 4 }, Rows.AsQueryable().Where(predicate).Select(row => row.Id));
    }

    [Fact]
    public void RejectsUnsupportedFactoryOperands() =>
        Assert.Throws<QueryInputException>(() => QueryFilter.Create("estimated |= [1,2]", Profile()));
}