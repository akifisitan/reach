namespace Reach.Hosting;

public static class ReachConfiguration
{
    public static IConfigurationBuilder ConfigureReachConfiguration(
        this IConfigurationBuilder configuration,
        string appDataBasePath
    )
    {
        configuration.Sources.Clear();

        Directory.CreateDirectory(appDataBasePath);

        configuration.AddJsonFile(
            Path.Combine(appDataBasePath, "config.json"),
            optional: true,
            reloadOnChange: false
        );

        configuration.AddJsonFile(
            Path.Combine(AppContext.BaseDirectory, "config.json"),
            optional: true,
            reloadOnChange: false
        );

        configuration.AddEnvironmentVariables("REACH_CONFIG_");
        return configuration;
    }
}
