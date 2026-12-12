using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quiz.DomainLayer.Entities;
using Quiz.PersistenceLayer.DbContexts;

namespace Quiz.Tests.Api;

public class CustomWebApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"UnitTestsApi_{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            // Replace SQL Server with an in-memory database so the tests need no database server.
            // EF Core 9 also registers IDbContextOptionsConfiguration<QuestionsDbContext>, so drop every
            // registration tied to the context, not just its options.
            foreach (var descriptor in services.Where(d =>
                         d.ServiceType == typeof(QuestionsDbContext) ||
                         d.ServiceType == typeof(DbContextOptions) ||
                         (d.ServiceType.IsGenericType &&
                          d.ServiceType.GenericTypeArguments.Contains(typeof(QuestionsDbContext)))).ToList())
                services.Remove(descriptor);
            services.AddDbContext<QuestionsDbContext>(options => options.UseInMemoryDatabase(_databaseName));

            using var scope = services.BuildServiceProvider().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<QuestionsDbContext>();
            db.Questions.AddRange(
                new Question(0, "Q1?", null, new List<string> { "A", "B" }, new List<int> { 0, 1 },
                    QuestionType.Choice),
                new Question(0, "Q2?", null, new List<string> { "C", "D" }, new List<int> { 0, 1 },
                    QuestionType.Choice));
            db.SaveChanges();
        });
    }
}
