using Microsoft.Extensions.Logging.Abstractions;
using Reach.Module.Example.LogSearch;

namespace Reach.Module.Tests.LogSearch;

internal sealed class FileSearcherTests
{
    [Test]
    public async Task MatchingIgnoresCaseAndPreservesLineNumbers()
    {
        var searcher = new FileSearcher(NullLogger<FileSearcher>.Instance);
        var result = await searcher.Search(
            "eRrOr",
            TestContext.Current!.Execution.CancellationToken
        );
        await Assert.That(result.TotalLines).IsEqualTo(4);
        await Assert.That(result.TotalMatches).IsEqualTo(2);
        await Assert
            .That(result.Matches[0])
            .IsEqualTo(new SearchMatch(2, "ERROR Connection refused"));
        await Assert
            .That(result.Matches[1])
            .IsEqualTo(new SearchMatch(4, "ERROR Connection timeout"));
    }

    [Test]
    public async Task SearchHonorsCancellation()
    {
        var searcher = new FileSearcher(NullLogger<FileSearcher>.Instance);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var search = searcher.Search("error", source.Token);

        await Assert.That(async () => await search).Throws<OperationCanceledException>();
    }
}
