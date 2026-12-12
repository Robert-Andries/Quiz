namespace Quiz.AspNetUI.Services;

internal static class AddHttpClients
{
    /// <summary>
    /// Adds named HTTP clients to the DI container.
    /// </summary>
    internal static void AddQuizHttpClients(this WebApplicationBuilder builder)
    {
        Uri GetEndpoint(string key)
        {
            if (Uri.TryCreate(builder.Configuration[key], UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https")
                return uri;

            throw new UriFormatException($"Expected an HTTP or HTTPS URL for {key}.");
        }

        builder.Services.AddHttpClient("apiBase", opts => opts.BaseAddress = GetEndpoint("Api:BaseUrl"));
        builder.Services.AddHttpClient("api", opts => opts.BaseAddress = GetEndpoint("Api:QuestionsEndpoint"));
        builder.Services.AddHttpClient("apiHealth", opts =>
        {
            opts.BaseAddress = GetEndpoint("Api:HealthEndpoint");
            opts.Timeout = TimeSpan.FromSeconds(5);
        });
    }
}
