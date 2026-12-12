using ThisWeeks20.Business;
using ThisWeeks20.Ranking;

namespace ThisWeeks20.Api;

// Uses Jev when Jev:ApiKey is set (user secrets locally, Jev__ApiKey on Vercel).
// Otherwise, or if Jev fails at request time, the offline SampleDonorRanker answers.
internal static class RankingSetup
{
    public static bool AddRanking(this IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<SampleDonorRanker>();
        var options = new JevOptions(
            config["Jev:ApiKey"],
            config["Jev:BaseUrl"] ?? "https://openrouter.ai/api/v1/systemone",
            config["Jev:Model"] ?? "typesafe/jev-1.13",
            TimeSpan.FromSeconds(double.TryParse(config["Jev:TimeoutSeconds"], out var s) ? s : 8));
        if (!options.Enabled)
        {
            services.AddScoped<IDonorRanker>(sp => sp.GetRequiredService<SampleDonorRanker>());
            return false;
        }
        services.AddHttpClient("jev");
        services.AddScoped<IDonorRanker>(sp => new JevDonorRanker(
            sp.GetRequiredService<SampleDonorRanker>(),
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("jev"), options));
        return true;
    }
}
