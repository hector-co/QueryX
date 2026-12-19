namespace QueryX.Tests;

public class ListExecutionTests
{
    private sealed record Row(int Id, int Tenant, string Title, int Points);
    private sealed record ConventionRow(int Id, string Title, Row Related, Row[] Children)
    {
        public static string StaticValue => "value";
        public string this[int index] => Title;
    }
    private sealed record UnconfiguredRow(int Id);
    private sealed record BlankFilterRow(int Id);

    private static readonly IQueryable<Row> Rows = new Row[]
    {
        new(5, 1, "A", 4), new(3, 1, "B", 4), new(2, 1, "A", 4), new(4, 1, "Z", 8), new(1, 2, "B", 8)
    }.AsQueryable();

    private static readonly QueryProfile<Row> Profile = new QueryProfile<Row>()
        .Map("number", row => row.Id, allowFilter: false, uniqueSort: true)
        .Map("title", row => row.Title)
        .Map("denied", row => row.Points, allowSort: false)
        .MapSort("estimated", row => row.Points * 2);

    [Fact]
    public void TrustedExpressionBypassesMappingAndMaintainsCallerScope()
    {
        var request = new QueryRequest { Filter = "title == 'A'", Skip = 1, Take = 1 };
        var profile = Profile.WithTieBreaker(row => row.Id);
        var filtered = Rows.Where(row => row.Tenant == 1).ApplyFilters(request, profile, row => row.Id < 6);
        Assert.Equal(2, filtered.Count());
        Assert.Equal(5, Assert.Single(filtered.ApplyOrderingAndPaging(request, profile)).Id);
        Assert.Throws<QueryInputException>(() => Rows.ApplyFilters(new QueryRequest { Filter = "number < 6" }, profile));
    }

    [Fact]
    public void SortsInRequestedOrderAndAppendsTypedTieBreaker()
    {
        var profile = Profile.WithTieBreaker(row => row.Id);
        var result = Rows.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "-estimated,title", Skip = 2, Take = 2 }, profile);
        Assert.Equal(new[] { 2, 5 }, result.Select(row => row.Id));
        Assert.Contains("ThenBy", result.Expression.ToString());
        Assert.DoesNotContain("Object", result.Expression.ToString());
    }

    [Fact]
    public void AcceptsExplicitUniqueSortWithoutAnAdditionalTieBreaker()
    {
        var result = Rows.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "-NUMBER", Take = 1 }, Profile);
        Assert.Equal(5, Assert.Single(result).Id);
        Assert.DoesNotContain("ThenBy", result.Expression.ToString());
    }

    [Fact]
    public void NullPagingDoesNotLimitAndZeroTakeReturnsNone()
    {
        Assert.Equal(5, Rows.ApplyOrderingAndPaging(new QueryRequest(), Profile).Count());
        Assert.Empty(Rows.ApplyOrderingAndPaging(new QueryRequest { Take = 0 }, Profile.WithTieBreaker(row => row.Id)));
    }

    [Theory]
    [InlineData("denied", null, null)]
    [InlineData("title,", null, null)]
    [InlineData("-", null, null)]
    [InlineData("number", -1, null)]
    [InlineData("number", null, -1)]
    [InlineData("title", 0, 1)]
    public void RejectsInvalidSortingAndPaging(string orderBy, int? skip, int? take) =>
        Assert.Throws<QueryInputException>(() => Rows.ApplyOrderingAndPaging(new QueryRequest { OrderBy = orderBy, Skip = skip, Take = take }, Profile));

    [Fact]
    public void SharedDefaultPreservesScopeAndPageAndCanBeOverriddenWithoutMerging()
    {
        QueryDefaults.EnableConventions<Row>();
        QueryDefaults.Register(Profile.WithTieBreaker(row => row.Id));
        Assert.Throws<InvalidOperationException>(() => QueryDefaults.Register(Profile));
        var request = new QueryRequest { Filter = "title == 'A'", OrderBy = "title", Skip = 1, Take = 1 };
        var source = Rows.Append(new Row(6, 1, "A", 8)).Where(row => row.Tenant == 1);
        var filtered = source.ApplyQuery(request, trustedPredicate: row => row.Points == 4);
        var restricted = new QueryProfile<Row>().Map("points", row => row.Points);

        Assert.Equal(2, filtered.Count());
        Assert.Equal(5, Assert.Single(filtered.ApplyOrderingAndPaging(request)).Id);
        Assert.Throws<ArgumentNullException>(() => filtered.ApplyOrderingAndPaging(request, null!));
        Assert.Throws<QueryInputException>(() => source.ApplyQuery(request, restricted));
        Assert.Throws<QueryInputException>(() => filtered.ApplyOrderingAndPaging(request, restricted));
        Assert.Throws<QueryInputException>(() => source.ApplyQuery(new QueryRequest { Filter = "Id == 5" }));
        Assert.Throws<QueryInputException>(() => source.ApplyQuery(request, limits: new FilterLimits(maxLength: 3)));
        Assert.Equal(3, source.ApplyQuery(request).Count());
        Assert.Throws<InvalidOperationException>(() => QueryDefaults.EnableConventions<Row>());
    }

    [Fact]
    public void ConventionOnlyExposesSupportedScalarPropertiesAndDoesNotInferUniqueOrder()
    {
        QueryDefaults.EnableConventions<ConventionRow>();
        var source = new[] { new ConventionRow(2, "B", Rows.First(), []), new ConventionRow(1, "A", Rows.First(), []) }.AsQueryable();

        Assert.Equal(1, Assert.Single(source.ApplyQuery(new QueryRequest { Filter = "title == 'A'" })).Id);
        Assert.Equal(new[] { 1, 2 }, source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "Title" }).Select(row => row.Id));
        Assert.Throws<QueryInputException>(() => source.ApplyQuery(new QueryRequest { Filter = "Related.Id == 5" }));
        Assert.Throws<QueryInputException>(() => source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "Children" }));
        Assert.Throws<QueryInputException>(() => source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "StaticValue" }));
        Assert.Throws<QueryInputException>(() => source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "Item" }));
        Assert.Throws<QueryInputException>(() => source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "Id", Take = 1 }));
        Assert.Throws<InvalidOperationException>(() => QueryDefaults.Register(new QueryProfile<ConventionRow>()));
    }

    [Fact]
    public void UnconfiguredTypeRejectsUrlInputAndCannotBeConfiguredAfterImplicitLookup()
    {
        var source = new[] { new UnconfiguredRow(1) }.AsQueryable();

        Assert.Throws<QueryInputException>(() => source.ApplyQuery(new QueryRequest { Filter = "Id == 1" }));
        Assert.Throws<QueryInputException>(() => source.ApplyOrderingAndPaging(new QueryRequest { Take = 1 }));
        Assert.Throws<InvalidOperationException>(() => QueryDefaults.EnableConventions<UnconfiguredRow>());
        Assert.Throws<InvalidOperationException>(() => QueryDefaults.Register(new QueryProfile<UnconfiguredRow>()));
    }

    [Fact]
    public void BlankRequestsDoNotResolveAProfile()
    {
        var source = new[] { new BlankFilterRow(1), new BlankFilterRow(2) }.AsQueryable();
        foreach (var filter in new[] { null, "", "  " })
        {
            var request = new QueryRequest { Filter = filter };
            Assert.Same(source, source.ApplyQuery(request));
            Assert.Equal(2, Assert.Single(source.ApplyQuery(request, trustedPredicate: row => row.Id == 2)).Id);
        }

        Assert.Same(source, source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "  " }));
        Assert.Throws<ArgumentNullException>(() => QueryDefaults.Register<BlankFilterRow>(null!));
        var profile = new QueryProfile<BlankFilterRow>().Map("number", row => row.Id);
        Assert.Equal(1, Assert.Single(source.ApplyQuery(new QueryRequest { Filter = "number == 1" }, profile)).Id);
        Assert.Equal(2, source.ApplyOrderingAndPaging(new QueryRequest { OrderBy = "-number" }, profile).First().Id);
        QueryDefaults.Register(profile);
        Assert.Equal(2, Assert.Single(source.ApplyQuery(new QueryRequest { Filter = "number == 2" })).Id);
    }
}