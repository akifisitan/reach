using Reach.Module.Example.LogSearch.Features.LogSearchStart;
using Reach.Module.Example.LogSearch.Features.LogSearchStatus;
using Reach.Module.Toolkit.ResultStore.Sqlite;

namespace Reach.Module.Example.LogSearch;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddExampleLogSearchModule(this ModuleBuilder module)
    {
        module.OnLocalServer(services =>
        {
            services.AddSqliteResultStore<SearchFileResult>(
                "log_search_results",
                TimeSpan.FromHours(24)
            );
        });
        module.OnRemoteAgent(services =>
        {
            services.AddSingleton<IFileSearcher, FileSearcher>();
        });

        module.AddRootCliCommand<LogSearchCliCommand>();

        module.AddLogSearchStartFeature();
        module.AddLogSearchStatusFeature();
        return module;
    }
}
