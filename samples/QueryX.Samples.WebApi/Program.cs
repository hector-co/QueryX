using Microsoft.EntityFrameworkCore;
using QueryX;
using QueryX.Samples.WebApi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<ListCards>());
builder.Services.AddDbContext<CardsDb>((services, options) => options.UseNpgsql(
    services.GetRequiredService<IConfiguration>().GetConnectionString("QueryX")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:QueryX before querying cards.")));

var app = builder.Build();
app.MapControllers();
if (app.Configuration.GetValue<bool>("SeedDemoData"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<CardsDb>();
    if (await database.Database.EnsureCreatedAsync())
    {
        database.Cards.AddRange(
            new Card { Title = "Backend API", Points = 2, Visible = true },
            new Card { Title = "Backend migration", Points = 3, Visible = true },
            new Card { Title = "Internal backlog", Points = 1, Visible = false });
        await database.SaveChangesAsync();
    }
}
await app.RunAsync();

public partial class Program
{
    static Program() => QueryDefaults.Register(ListCardsHandler.CreateProfile());
}