using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quiz.AspNetUI.Controllers;
using Xunit;

namespace Quiz.Tests.AspNetUI;

public class QuizStartTests
{
    [Fact]
    public async Task StartQuiz_ChecksCurrentHealthBeforeRequestingQuestions()
    {
        var api = new QuizApi();
        await using var factory = new WebApplicationFactory<HomeController>()
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddLogging(logging => logging.ClearProviders().AddConsole());
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddHttpClient("apiHealth").ConfigurePrimaryHttpMessageHandler(() => api);
                services.AddHttpClient("api").ConfigurePrimaryHttpMessageHandler(() => api);
            }));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        Assert.Equal(0, api.HealthChecks);

        using var unavailable = await client.GetAsync("/Quiz");
        Assert.Equal(HttpStatusCode.Redirect, unavailable.StatusCode);
        Assert.StartsWith("/Home/Error", unavailable.Headers.Location!.OriginalString);
        Assert.Equal(0, api.QuizStarts);

        api.Healthy = true;
        using var recovered = await client.GetAsync("/Quiz");
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        Assert.True(recovered.Headers.CacheControl?.NoStore);

        api.Healthy = false;
        using var downAgain = await client.GetAsync("/Quiz");
        Assert.Equal(HttpStatusCode.Redirect, downAgain.StatusCode);
        Assert.Equal(3, api.HealthChecks);
        Assert.Equal(1, api.QuizStarts);
    }

    private sealed class QuizApi : HttpMessageHandler
    {
        public bool Healthy { get; set; }
        public int HealthChecks { get; private set; }
        public int QuizStarts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.TrimEnd('/') == "/health")
            {
                HealthChecks++;
                return Task.FromResult(new HttpResponseMessage(
                    Healthy ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable));
            }

            Assert.Equal("/api/v1/questions", request.RequestUri.AbsolutePath.ToLowerInvariant());
            QuizStarts++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"questions":[{"id":1,"text":"Question","options":["A","B"]}]}""")
            });
        }
    }
}
