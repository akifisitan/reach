using Microsoft.Extensions.DependencyInjection;
using Reach.Infra.OptionsValidation;
using Reach.Module.SoapSearch.Extraction;
using Reach.Module.SoapSearch.Features.SoapSearchStart;
using Reach.Module.SoapSearch.Features.SoapSearchStatus;
using Reach.Module.Toolkit.ResultStore.Sqlite;

namespace Reach.Module.SoapSearch;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddSoapSearchModule(this ModuleBuilder module)
    {
        module.OnLocalServer(services =>
        {
            services.AddSqliteResultStore<SoapSearchResult>(
                "soap_search_results",
                TimeSpan.FromHours(24)
            );
        });
        module.OnRemoteAgent(services =>
        {
            services
                .AddOptions<SoapSearchOptions>()
                .BindConfiguration(SoapSearchOptions.SectionName)
                .PostConfigure<ModuleEnvironment>(
                    (options, environment) =>
                    {
                        if (!string.IsNullOrWhiteSpace(options.MetadataFilePath))
                        {
                            options.MetadataFilePath = environment.ResolvePath(
                                options.MetadataFilePath
                            );
                        }
                    }
                )
                .WithValidator<SoapSearchOptions, SoapSearchOptionsValidator>();
            services.AddSingleton<ISoapEnvelopeFormatter, SoapEnvelopeFormatter>();
            services.AddSingleton<SoapLogExtractor>();
            services.AddSingleton<SoapSearcher>();
        });

        module.AddRootCliCommand<SoapSearchCliCommand>();
        module.AddSoapSearchStartFeature();
        module.AddSoapSearchStatusFeature();
        return module;
    }
}
