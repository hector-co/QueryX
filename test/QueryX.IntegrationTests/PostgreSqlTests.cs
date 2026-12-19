using Microsoft.EntityFrameworkCore;

namespace QueryX.IntegrationTests;

[Trait("Category", "PostgreSql")]
public class PostgreSqlTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>, IAsyncLifetime
{
    private enum State { New, Ready }

    private sealed class Entry
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public State State { get; set; }
        public DateTimeOffset Created { get; set; }
        public Category? Category { get; set; }
        public List<Detail> Details { get; set; } = [];
    }

    private sealed class Category
    {
        public int Id { get; set; }
        public int Stock { get; set; }
    }

    private sealed class Detail
    {
        public int Id { get; set; }
        public int Quantity { get; set; }
    }

    private sealed class ProbeContext(DbContextOptions<ProbeContext> options) : DbContext(options)
    {
        public DbSet<Entry> Entries => Set<Entry>();
    }

    private static readonly QueryProfile<Entry> Profile = new QueryProfile<Entry>()
        .Map("number", entry => entry.Id)
        .Map("name", entry => entry.Name)
        .Map("state", entry => entry.State)
        .Map("created", entry => entry.Created)
        .Map("category", entry => entry.Category, allowSort: false)
        .Map("category.stock", entry => entry.Category!.Stock)
        .MapCollection("details", entry => entry.Details, new QueryProfile<Detail>()
            .MapPredicate<int>("estimated", operand => operand is
            {
                Operator: "<", Kind: QueryOperandKind.Literal,
                Values: [System.Linq.Expressions.ConstantExpression { Value: int limit }]
            }
                ? detail => detail.Quantity * 2 < limit : null))
        .MapSort("rank", entry => entry.State == State.Ready ? 1 : 0)
        .WithTieBreaker(entry => entry.Id);

    private ProbeContext Open() => new(new DbContextOptionsBuilder<ProbeContext>().UseNpgsql(database.ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var context = Open();
        if (!await context.Database.EnsureCreatedAsync()) return;
        var date = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        context.Entries.AddRange(
            new() { Id = 1, Name = "Alpha", State = State.Ready, Created = date.AddDays(1), Category = new() { Stock = 6 }, Details = [new() { Quantity = 1 }] },
            new() { Id = 2, Name = "alpha", State = State.Ready, Created = date, Details = [new() { Quantity = 5 }] },
            new() { Id = 3, Name = null, State = State.New, Created = date.AddDays(-1) },
            new() { Id = 4, Name = "Beta", State = State.New, Created = date });
        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("details(estimated < 3) & category.stock > 5", 1)]
    [InlineData("!(category.stock > 5)", 2, 3, 4)]
    [InlineData("category == null", 2, 3, 4)]
    [InlineData("details*(estimated < 3)", 1, 3, 4)]
    [InlineData("details# == 0", 3, 4)]
    [InlineData("state == 'Ready' & created > '2020-01-01'", 1)]
    [InlineData("name |=* ['ALPHA', null] & number |= [1,2,3]", 1, 2, 3)]
    [InlineData("name =-* 'AL'", 1, 2)]
    public async Task ExecutesFilterOnPostgreSql(string filter, params int[] expected)
    {
        await using var context = Open();
        var query = context.Entries.Where(QueryFilter.Create(filter, Profile)).OrderBy(entry => entry.Id).Select(entry => entry.Id);
        Assert.Equal(expected, await query.ToArrayAsync());
    }

    [Fact]
    public async Task ExecutesTypedOrderingAndStablePagesOnPostgreSql()
    {
        await using var context = Open();
        var request = new QueryRequest { Filter = "state |= [0,1]", OrderBy = "-rank,name", Skip = 1, Take = 2 };
        var filtered = context.Entries.ApplyFilters(request, Profile);
        Assert.Equal(4, await filtered.CountAsync());
        request.OrderBy = "-rank,state";
        Assert.Equal(new[] { 2, 3 }, await filtered.ApplyOrderingAndPaging(request, Profile).Select(entry => entry.Id).ToArrayAsync());
    }
}