using Microsoft.Extensions.Configuration.Json;

namespace DiplomaManagementSystem.Web.Configuration;

internal static class FeatureConfigurationExtensions
{
    public static void AddFeatureDefaults(this WebApplicationBuilder builder)
    {
        // Shared defaults precede environment-specific settings and environment variables.
        IConfigurationBuilder featureConfiguration = new ConfigurationBuilder()
            .SetFileProvider(builder.Environment.ContentRootFileProvider)
            .AddJsonFile("features.json", optional: false, reloadOnChange: true);
        int baseSettingsIndex = builder.Configuration.Sources
            .ToList()
            .FindIndex(source => source is JsonConfigurationSource json && json.Path == "appsettings.json");
        if (baseSettingsIndex < 0)
        {
            throw new InvalidOperationException("The base appsettings.json configuration source was not found.");
        }

        builder.Configuration.Sources.Insert(baseSettingsIndex + 1, featureConfiguration.Sources.Single());
    }
}
