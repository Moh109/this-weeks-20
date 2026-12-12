using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ThisWeeks20.Outreach;

namespace ThisWeeks20.Storage;

public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Call after the in-memory IOutreachStore is registered. When ConnectionStrings:Supabase
    /// is set (user secrets locally, ConnectionStrings__Supabase on Vercel) the database stores
    /// replace it. Otherwise nothing changes and the in-memory fallback stays.
    /// </summary>
    public static bool AddSupabaseStorage(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Supabase");
        if (string.IsNullOrWhiteSpace(cs))
        {
            services.TryAddSingleton<InMemoryWeeklyListStore>();
            services.TryAddSingleton<IWeeklyListStore>(sp => sp.GetRequiredService<InMemoryWeeklyListStore>());
            return false;
        }

        services.TryAddSingleton(_ => new NpgsqlDataSourceBuilder(cs).Build());
        services.RemoveAll<IOutreachStore>();
        services.AddScoped<IOutreachStore, PostgresOutreachStore>();
        services.TryAddScoped<IWeeklyListStore, PostgresWeeklyListStore>();
        return true;
    }
}
