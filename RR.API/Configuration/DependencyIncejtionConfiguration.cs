using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Azure.Storage.Blobs;

namespace RR.API.Configuration;

public static class DependencyIncejtionConfiguration
{
    public static IHostApplicationBuilder ConfigureDependencyInjection(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        var assembliesToScan = new[]
        {
            Assembly.GetExecutingAssembly(),
            Assembly.GetAssembly(typeof(ISecurityService)),
            Assembly.GetAssembly(typeof(IUserRepository))
        };

        /*
         * [RegisterAsSingleton]
         * [RegisterAsTransient]
         * [RegisterAsScoped]
         * [DoNotAutoRegister]
         */
        services.RegisterAssemblyPublicNonGenericClasses(assembliesToScan)
                .AsPublicImplementedInterfaces();
        services.AddValidatorsFromAssemblyContaining<ReceiptValidator>(ServiceLifetime.Scoped);

        services.AddHttpContextAccessor();
        services.AddTransient<AutoRefreshTokenMiddleware>();
        services.AddSingleton(x =>
        {
            var settings = x.GetRequiredService<IOptions<AzureDocumentIntelligenceAPISettings>>().Value;
            return new DocumentAnalysisClient(new Uri(settings.Endpoint), new AzureKeyCredential(settings.ApiKey));
        });
        services.AddSingleton(x =>
        {
            var settings = x.GetRequiredService<IOptions<AzureBlobStorageSettings>>().Value;
            return new BlobServiceClient(settings.ConnectionString);
        });
        return builder;
    }
}
