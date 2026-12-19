using System.Net;
using System.Net.Http.Json;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QueryX.Samples.WebApi;

namespace QueryX.IntegrationTests;

[Trait("Category", "WebApiSmoke")]
public class WebApiSmokeTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>, IAsyncLifetime
{
    private WebApplicationFactory<Program> host = null!;

    public async Task InitializeAsync()
    {
        host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:QueryX", database.ConnectionString));
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CardsDb>();
        if (!await context.Database.EnsureCreatedAsync()) return;
        context.Cards.AddRange(Enumerable.Range(1, 5).Select(id => new Card
        { Id = id, Title = $"Backend {id}", Points = 2, Visible = true }));
        context.Cards.Add(new Card { Id = 6, Title = "Backend internal", Points = 2, Visible = false });
        await context.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await host.DisposeAsync();

    [Fact]
    public async Task BindsNewUrlFieldsAndCountsBeforePaging()
    {
        using var client = host.CreateClient();
        var filter = Uri.EscapeDataString("bTitle =-* 'BACKEND' & estimatedPoints < 5");
        var page = await client.GetFromJsonAsync<CardPage>($"/cards?Filter={filter}&OrderBy=-estimatedPoints&Skip=1&Take=2");
        Assert.NotNull(page);
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(new[] { 2, 3 }, page.Items.Select(card => card.Id));
    }

    [Fact]
    public async Task TrustedCallerUsesSameHandlerAndDoesNotWidenTheBaseScope()
    {
        await using var scope = host.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var request = new ListCards(new QueryRequest { Filter = "estimatedPoints < 5", Take = 1 }, card => card.Id >= 3);
        var page = await sender.Send(request);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(3, Assert.Single(page.Items).Id);
    }

    [Theory]
    [InlineData("Filter=visible")]
    [InlineData("Filter=(")]
    [InlineData("Skip=-1")]
    [InlineData("Take=101")]
    [InlineData("Take=NaN")]
    public async Task InvalidInputReturnsClientError(string query)
    {
        using var client = host.CreateClient();
        using var response = await client.GetAsync($"/cards?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        if (query == "Filter=visible")
            Assert.Contains("visible", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task LegacyPagingAndExpressionParametersAreNotBindable()
    {
        using var client = host.CreateClient();
        var page = await client.GetFromJsonAsync<CardPage>("/cards?Offset=3&Limit=1&TrustedPredicate=ignored");
        Assert.NotNull(page);
        Assert.Equal(5, page.Items.Count);
        Assert.Equal(new[] { "Filter", "OrderBy", "Skip", "Take" }, typeof(QueryRequest).GetProperties().Select(property => property.Name).Order());
        var empty = await client.GetFromJsonAsync<CardPage>("/cards?Take=0");
        Assert.NotNull(empty);
        Assert.Empty(empty.Items);
        Assert.Equal(5, empty.TotalCount);
    }
}