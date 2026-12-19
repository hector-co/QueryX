using Microsoft.EntityFrameworkCore;

namespace QueryX.Samples.WebApi;

public sealed class Card
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int Points { get; set; }
    public bool Visible { get; set; }
}

public sealed class CardsDb(DbContextOptions<CardsDb> options) : DbContext(options)
{
    public DbSet<Card> Cards => Set<Card>();
}