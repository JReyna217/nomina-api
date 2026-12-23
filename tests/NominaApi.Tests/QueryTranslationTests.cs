using Microsoft.EntityFrameworkCore;
using NominaApi.Infrastructure.Persistence;
using NominaApi.Infrastructure.Persistence.Repositories;

namespace NominaApi.Tests;

public class CfdiQueryTranslationTests
{
    [Fact]
    public void Queries_TranslateToSql_AndAlwaysFilterByUser()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=x;Username=x;Password=x").Options;
        using var db = new ApplicationDbContext(options);
        var repo = new CfdiNominaRepository(db);

        var monthly = repo.MonthlyTotalsQuery(1, 2026, "EKU9003173C9").ToQueryString();
        Assert.Contains("\"UserId\" =", monthly);
        Assert.Matches("(?i)(extract\\(month|date_part)", monthly);
        Assert.Contains("GROUP BY", monthly);
        Assert.Contains("\"EmisorRfc\" =", monthly);

        var uid = 1;
        Assert.Contains("UserId", repo.YearsQuery(uid).ToQueryString());
        Assert.Contains("GROUP BY", repo.EmisoresQuery(uid).ToQueryString());

        var list = repo.Filtered(1, null, null).ToQueryString();
        Assert.Contains("\"UserId\" =", list);
    }
}
