namespace QueryX.Tests;

public class ScalarFilterTests
{
    private enum State { New, Ready }
    private sealed record Product(int Stock);
    private sealed record Row(int Id, string? Name, bool? Active, Product? Product, State State, DateTimeOffset Created);

    private static readonly Row[] Rows =
    [
        new(1, "Alpha", true, new Product(3), State.Ready, DateTimeOffset.Parse("2020-01-02T00:00:00Z")),
        new(2, "beta", false, new Product(1), State.New, DateTimeOffset.Parse("2020-01-01T00:00:00Z")),
        new(3, null, null, null, State.New, DateTimeOffset.Parse("2019-12-31T23:00:00Z"))
    ];

    private static readonly QueryProfile<Row> Profile = new QueryProfile<Row>()
        .Map("number", row => row.Id, value => int.Parse(value!) + 1)
        .Map("name", row => row.Name)
        .Map("active", row => row.Active)
        .Map("product", row => row.Product, allowSort: false)
        .Map("product.stock", row => row.Product!.Stock)
        .Map("state", row => row.State)
        .Map("created", row => row.Created)
        .Map("denied", row => row.Id, allowFilter: false);

    [Theory]
    [InlineData("NUMBER == 0", 1)]
    [InlineData("number |= [0,1]", 1, 2)]
    [InlineData("number < product.stock", 1)]
    [InlineData("product == null", 3)]
    [InlineData("product != null", 1, 2)]
    [InlineData("product.stock == null", 3)]
    [InlineData("!(product.stock > 0)", 3)]
    [InlineData("!active", 2, 3)]
    [InlineData("active == null", 3)]
    [InlineData("state == 'Ready' & created > '2020-01-01'", 1)]
    [InlineData("state == 1", 1)]
    [InlineData("name =-* 'AL'", 1)]
    [InlineData("name -=* 'TA'", 2)]
    [InlineData("name -=-* 'PH'", 1)]
    [InlineData("name |=* ['BETA', null]", 2, 3)]
    [InlineData("name |= []")]
    public void EvaluatesScalarPredicates(string filter, params int[] expected) =>
        Assert.Equal(expected, Rows.AsQueryable().Where(QueryFilter.Create(filter, Profile)).Select(row => row.Id));

    [Theory]
    [InlineData("active | denied == 1")]
    [InlineData("number == name")]
    [InlineData("number == 'bad'")]
    [InlineData("created == '2020-01-01T00:00:00'")]
    [InlineData("name > 'a'")]
    [InlineData("number ==* 0")]
    [InlineData("id == 1")]
    public void RejectsInvalidInputBeforeExecution(string filter) =>
        Assert.NotNull(Assert.Throws<QueryInputException>(() => QueryFilter.Create(filter, Profile)).Position);

    [Fact]
    public void DerivedProfilesRetainRulesAndDoNotModifyTheOriginal()
    {
        var derived = Profile.WithAccess("name", allowFilter: false);
        Assert.Equal(new[] { 1, 2 }, Rows.AsQueryable().Where(QueryFilter.Create("number |= [0,1]", derived)).Select(row => row.Id));
        Assert.Throws<QueryInputException>(() => QueryFilter.Create("denied == 1", derived));
        Assert.Throws<QueryInputException>(() => QueryFilter.Create("name == 'Alpha'", derived));
        Assert.Single(Rows.AsQueryable().Where(QueryFilter.Create("name == 'Alpha'", Profile)));
        Assert.Throws<ArgumentException>(() => Profile.Map("NUMBER", row => row.Id));
    }
}