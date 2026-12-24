using Microsoft.Extensions.Logging.Abstractions;
using Reach.Module.Example.LogSearch;

namespace Reach.Module.Tests.LogSearch;

internal sealed class FileSearcherTests
{
    [Test]
    public async Task SearchHonorsCancellation()
    {
        var searcher = new FileSearcher(NullLogger<FileSearcher>.Instance);
        using var source = new CancellationTokenSource();
        var search = searcher.Search("error", source.Token);

        await source.CancelAsync();

        await Assert.That(async () => await search).Throws<OperationCanceledException>();
    }
}
