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
            services.AddSingleton<SearchResults>();
            services.AddSqliteResultStore<SearchFileResult>("log_search_results");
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
