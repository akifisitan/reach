namespace Reach.Module.Example.LogSearch;

internal sealed record SearchFileResult(int TotalLines, int TotalMatches, SearchMatch[] Matches);

internal sealed record SearchMatch(int LineNumber, string Content);
