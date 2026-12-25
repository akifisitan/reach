using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Reach.Module.SoapSearch;
using Reach.Module.SoapSearch.Extraction;

namespace Reach.Module.Tests.SoapSearch;

internal sealed class SoapSearcherTests
{
    private static CancellationToken Token => TestContext.Current!.Execution.CancellationToken;
    private static readonly DateTimeOffset Start = new(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddHours(4);

    [Test]
    public async Task ReadsSeraraCacheAndFindsSampleThroughLiveDiscovery()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.log"),
            SampleSoapLog.Create(),
            Token
        );
        var result = await fixture.Searcher.Search(fixture.Request(SampleSoapLog.Siid), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("utf-8")]
    [Arguments("utf-8-bom")]
    [Arguments("windows-1254")]
    public async Task PreservesSanitizedRealLogEnvelopesAndReportsItsTruncatedRequest(
        string encodingName
    )
    {
        using var fixture = new Fixture();
        var fixturePath = Path.Combine(
            AppContext.BaseDirectory,
            "SoapSearch",
            "SanitizedSoapFixture.log.txt"
        );
        var log = await File.ReadAllTextAsync(fixturePath, Token);
        var encoding = encodingName switch
        {
            "utf-8" => new UTF8Encoding(false, true),
            "utf-8-bom" => new UTF8Encoding(true, true),
            _ => CodePagesEncodingProvider.Instance.GetEncoding(1254)!,
        };
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        await File.WriteAllTextAsync(path, log, encoding, Token);

        var complete = await fixture.Searcher.SearchFile(path, "fixture-complete", Token);
        await Assert.That(complete.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(complete.Errors.Count).IsEqualTo(0);
        var originals = Regex.Matches(
            log,
            @"(?s)<(?<prefix>ns\d+):Envelope\b[^>]*>.*?</\k<prefix>:Envelope>"
        );
        // Anchor the response check after its marker because the downstream request is truncated.
        var responseStart = log.IndexOf("Servis cevap verdi:", StringComparison.Ordinal);
        var response = log[responseStart..];
        await SoapLogExtractorTests.AssertPreserved(originals[0].Value, complete.Request!);
        await SoapLogExtractorTests.AssertPreserved(
            Regex
                .Match(response, @"(?s)<(?<prefix>ns\d+):Envelope\b[^>]*>.*?</\k<prefix>:Envelope>")
                .Value,
            complete.Response!
        );
        await Assert.That(complete.Request!).Contains("&amp; &#x41; İıçöğüş");

        var truncated = await fixture.Searcher.SearchFile(path, "fixture-truncated", Token);
        await Assert.That(truncated.Outcome).IsEqualTo(SoapSearchOutcome.IncompleteSearch);
        await Assert.That(truncated.Errors.Single().Message).Contains("truncated request");
    }

    [Test]
    [Arguments("FFFE")]
    [Arguments("FEFF")]
    [Arguments("FFFE0000")]
    [Arguments("0000FEFF")]
    public async Task RejectsUnsupportedBomInPlainAndZipLogsInEveryMode(string hex)
    {
        var prefix = Convert.FromHexString(hex);
        // A valid log after the prefix would be readable if the BOM were mistaken for log text.
        foreach (var mode in new[] { "Auto", "UTF-8", "Windows-1254" })
        {
            using var fixture = new Fixture();
            await fixture.WriteMetadata();
            fixture.Options.ApplicationEncodings["application"] = mode;
            var encoding =
                mode == "Windows-1254"
                    ? CodePagesEncodingProvider.Instance.GetEncoding(1254)!
                    : Encoding.UTF8;
            var bytes = prefix.Concat(encoding.GetBytes("\n" + Pair())).ToArray();
            var path = Path.Combine(fixture.Live("server1"), "trace.log");
            await File.WriteAllBytesAsync(path, bytes, Token);
            await fixture.WriteZipBytes("server1", ("trace.log", End, bytes));

            foreach (var strategy in new[] { SoapSearchStrategy.Live, SoapSearchStrategy.Archive })
            {
                var result = await fixture.Searcher.Search(
                    fixture.Request() with
                    {
                        Strategy = strategy,
                    },
                    Token
                );
                await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.IncompleteSearch);
                await Assert
                    .That(result.Errors.Single().Message)
                    .Contains("unsupported UTF-16 or UTF-32 BOM");
            }
        }
    }

    [Test]
    public async Task MixedEncodingEvidenceIsReported()
    {
        using var fixture = new Fixture();
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        var utf8 = Encoding.UTF8.GetBytes(
            SoapLogExtractorTests.Event("other", "Servis request i aldı:", "other")
        );
        var windows1254 = CodePagesEncodingProvider.Instance.GetEncoding(1254)!;
        var content = windows1254.GetBytes(Pair(request: "İıçöğüş"));
        await File.WriteAllBytesAsync(path, [.. utf8, .. content], Token);
        var result = await fixture.Searcher.SearchFile(path, "target", Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.IncompleteSearch);
        await Assert.That(result.Errors.Single().Message).Contains("conflicts");
    }

    [Test]
    public async Task ACompletePairDoesNotReadLaterEncodingConflicts()
    {
        using var fixture = new Fixture();
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        var utf8 = Encoding.UTF8.GetBytes(Pair(request: "İıçöğüş"));
        var later = CodePagesEncodingProvider.Instance.GetEncoding(1254)!.GetBytes(Pair("other"));
        await File.WriteAllBytesAsync(path, [.. utf8, .. later], Token);
        var result = await fixture.Searcher.SearchFile(path, "target", Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ApplicationOverrideAlsoAppliesToZipEntries()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        fixture.Options.ApplicationEncodings["APPLICATION"] = "Windows-1254";
        var windows1254 = CodePagesEncodingProvider.Instance.GetEncoding(1254)!;
        await fixture.WriteZipWithEncoding(
            windows1254,
            "server1",
            ("trace.log", Start.AddHours(1), Pair(request: "İıçöğüş"))
        );
        var request = fixture.Request() with { Strategy = SoapSearchStrategy.Archive };
        var result = await fixture.Searcher.Search(request, Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Request!).Contains("İıçöğüş");

        fixture.Options.ApplicationEncodings["APPLICATION"] = "UTF-8";
        result = await fixture.Searcher.Search(request, Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.IncompleteSearch);
        await Assert.That(result.Errors.Single().Message).Contains("Invalid log bytes");
    }

    [Test]
    public async Task ZipDatesUseLocalDaysAndNonLogEntriesDoNotSplitRotations()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var wallTime = new DateTime(2026, 10, 16, 23, 50, 0);
        var localOffset = TimeZoneInfo.Local.GetUtcOffset(wallTime);
        var callerOffset = TimeSpan.FromHours(14);
        if (localOffset == callerOffset)
        {
            wallTime = wallTime.Date.AddMinutes(10);
            callerOffset = TimeSpan.FromHours(-12);
        }

        var start = new DateTimeOffset(wallTime, localOffset);
        var end = start.AddMinutes(3);
        await fixture.WriteZip(
            "server1",
            ("trace.notes.txt", end.AddMinutes(1), "metadata"),
            ("trace.log", end.AddMinutes(2), Pair())
        );
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Strategy = SoapSearchStrategy.Archive,
                StartTime = start.ToOffset(callerOffset),
                EndTime = end.ToOffset(callerOffset),
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
    }

    [Test]
    public async Task ReturnsResponseOnlyAfterExhaustingServersAndKeepsMalformedErrors()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server1"), "trace.log"),
            SoapLogExtractorTests.Event("target", "Servis cevap verdi:", SampleSoapLog.Response),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server2"), "trace.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", "<unfinished>"),
            Token
        );

        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Servers = ["server1", "server2"],
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Partial);
        await Assert.That(result.Request).IsNull();
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Response, result.Response!);
        await Assert.That(result.Errors.Any(x => x.Message.Contains("truncated request"))).IsTrue();
        await Assert
            .That(result.Errors.Any(x => x.Message.Contains("No complete service request")))
            .IsTrue();
    }

    [Test]
    public async Task EnvelopeAndLineLimitsLeaveLaterEventsSearchable()
    {
        using var fixture = new Fixture();
        fixture.Options.MaxEnvelopeCharacters = 200;
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        await File.WriteAllTextAsync(
            path,
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", new string('x', 9000))
                + SoapLogExtractorTests.Event(
                    "target",
                    "Servis request i aldı:",
                    SoapLogExtractorTests.Envelope(new string('x', 201))
                )
                + Pair(),
            Token
        );
        var result = await fixture.Searcher.SearchFile(path, "target", Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors[0].Message).Contains("Log line character limit");
        await Assert.That(result.Errors[1].Message).Contains("Envelope character limit");
    }

    [Test]
    public async Task DepthAndFormattedLimitsLeaveLaterEventsSearchable()
    {
        using var fixture = new Fixture();
        fixture.Options.MaxFormattedCharacters = 300;
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        var deep =
            string.Concat(Enumerable.Repeat("<x>", 63))
            + "<leaf/>"
            + string.Concat(Enumerable.Repeat("</x>", 63));
        var expands = "<a>" + string.Concat(Enumerable.Repeat("<x/>", 12)) + "</a>";
        await File.WriteAllTextAsync(
            path,
            SoapLogExtractorTests.Event(
                "target",
                "Servis request i aldı:",
                SoapLogExtractorTests.Envelope(deep)
            )
                + SoapLogExtractorTests.Event(
                    "target",
                    "Servis request i aldı:",
                    SoapLogExtractorTests.Envelope(expands)
                )
                + Pair(),
            Token
        );
        var result = await fixture.Searcher.SearchFile(path, "target", Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors[0].Message).Contains("XML depth limit");
        await Assert.That(result.Errors[1].Message).Contains("Formatted envelope character limit");
    }

    [Test]
    [Arguments(3, 1, SoapSearchOutcome.Partial)]
    [Arguments(4, 1, SoapSearchOutcome.Complete)]
    [Arguments(65, 62, SoapSearchOutcome.Complete)]
    public async Task ConfiguredXmlDepthCountsEmptyElements(
        int maxDepth,
        int wrappers,
        SoapSearchOutcome expected
    )
    {
        using var fixture = new Fixture();
        fixture.Options.MaxXmlDepth = maxDepth;
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        var payload =
            string.Concat(Enumerable.Repeat("<x>", wrappers))
            + "<leaf/>"
            + string.Concat(Enumerable.Repeat("</x>", wrappers));
        await File.WriteAllTextAsync(path, Pair(request: payload), Token);

        var result = await fixture.Searcher.SearchFile(path, "target", Token);

        await Assert.That(result.Outcome).IsEqualTo(expected);
        if (expected == SoapSearchOutcome.Partial)
        {
            await Assert.That(result.Errors[0].Message).Contains("XML depth limit");
        }
        else
        {
            await Assert.That(result.Request).Contains("<leaf/>");
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(257)]
    public async Task RejectsUnsafeConfiguredXmlDepth(int maxDepth)
    {
        using var fixture = new Fixture();
        fixture.Options.MaxXmlDepth = maxDepth;
        await Assert
            .That(async () => await fixture.Searcher.Search(fixture.Request(), Token))
            .Throws<SoapSearchConfigurationException>();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PairsAcrossRotationsRegardlessOfScanOrder(bool responseFirst)
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.1.log"),
            SoapLogExtractorTests.Event(
                SampleSoapLog.Siid,
                "Servis request i aldı:",
                SampleSoapLog.Request
            ),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.log"),
            SoapLogExtractorTests.Event(
                SampleSoapLog.Siid,
                "Servis cevap verdi:",
                SampleSoapLog.Response
            ),
            Token
        );
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.1.log"),
            (responseFirst ? End : Start.AddHours(1)).UtcDateTime
        );
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.log"),
            (responseFirst ? Start.AddHours(1) : End).UtcDateTime
        );
        var result = await fixture.Searcher.Search(fixture.Request(SampleSoapLog.Siid), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Request, result.Request!);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Response, result.Response!);
    }

    [Test]
    public async Task ReturnsPartialAfterSearchingAllCandidateLogsOnTheRequestServer()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.1.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.log"),
            SoapLogExtractorTests.Event("other", "Servis cevap verdi:", SampleSoapLog.Response),
            Token
        );
        var result = await fixture.Searcher.Search(fixture.Request(), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Partial);
        await Assert.That(result.Response).IsNull();
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Request, result.Request!);
        await Assert.That(result.Errors.Count).IsEqualTo(1);
        await Assert.That(result.Errors[0].Source).IsEqualTo("server1");
    }

    [Test]
    public async Task FirstRequestServerWinsEvenWhenAnotherServerHasADuplicatePair()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server1"), "trace.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server2"), "trace.log"),
            Pair(),
            Token
        );
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Servers = ["server1", "server2"],
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Partial);
        await Assert.That(result.Response).IsNull();
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Request, result.Request!);
        await Assert.That(result.Errors.Single().Source).IsEqualTo("server1");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task NeverPairsAcrossServers(bool responseFirst)
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server1"), "trace.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server2"), "trace.log"),
            SoapLogExtractorTests.Event("target", "Servis cevap verdi:", SampleSoapLog.Response),
            Token
        );
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Servers = responseFirst ? ["server2", "server1"] : ["server1", "server2"],
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Partial);
        await Assert.That(result.Response).IsNull();
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Request, result.Request!);
    }

    [Test]
    public async Task ResponseOnlyOnOneServerDoesNotStopAnotherServersCompletePair()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server1"), "trace.log"),
            SoapLogExtractorTests.Event(
                "target",
                "Servis cevap verdi:",
                SoapLogExtractorTests.Envelope("wrong-server")
            ),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server2"), "trace.log"),
            Pair(),
            Token
        );
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Servers = ["server1", "server2"],
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert
            .That(result.Response!.Contains("wrong-server", StringComparison.Ordinal))
            .IsFalse();
        await Assert.That(result.Errors.Count).IsEqualTo(0);
    }

    [Test]
    public async Task SplitResponseStillRequiresExactSiidAndServiceMarker()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.1.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.log"),
            SoapLogExtractorTests.Event(
                "target-long",
                "Servis cevap verdi:",
                SoapLogExtractorTests.Envelope("wrong")
            )
                + SoapLogExtractorTests.Event(
                    "TARGET",
                    "Servis cevap verdi:",
                    SoapLogExtractorTests.Envelope("wrong")
                )
                + SoapLogExtractorTests.Event(
                    "other",
                    "Servis cevap verdi:",
                    SoapLogExtractorTests.Envelope("target")
                )
                + SoapLogExtractorTests.Event(
                    "target",
                    "Client response aldı:",
                    SoapLogExtractorTests.Envelope("wrong")
                )
                + SoapLogExtractorTests.Event(
                    "target",
                    "Servis cevap verdi:",
                    SampleSoapLog.Response
                ),
            Token
        );
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.1.log"),
            Start.AddHours(1).UtcDateTime
        );
        File.SetLastWriteTimeUtc(Path.Combine(directory, "trace.log"), End.UtcDateTime);
        var result = await fixture.Searcher.Search(fixture.Request(), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Response, result.Response!);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PairsAcrossZipEntriesAndStopsBeforeMalformedLaterEvents(bool responseFirst)
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var request = SoapLogExtractorTests.Event(
            "target",
            "Servis request i aldı:",
            SampleSoapLog.Request
        );
        var response = SoapLogExtractorTests.Event(
            "target",
            "Servis cevap verdi:",
            SampleSoapLog.Response
        );
        var malformed = SoapLogExtractorTests.Event("target", "Servis cevap verdi:", "<broken");
        await fixture.WriteZip(
            "server1",
            ("folder/trace.1.log", Start.AddHours(1), responseFirst ? response : request),
            ("folder/trace.log", End, (responseFirst ? request : response) + malformed),
            ("folder/trace.0.log", End.AddHours(1), malformed)
        );
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Strategy = SoapSearchStrategy.Archive,
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Request, result.Request!);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Response, result.Response!);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PairsAcrossLiveAndArchiveOnTheSameServer(bool archiveRequest)
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var request = SoapLogExtractorTests.Event(
            "target",
            "Servis request i aldı:",
            SampleSoapLog.Request
        );
        var response = SoapLogExtractorTests.Event(
            "target",
            "Servis cevap verdi:",
            SampleSoapLog.Response
        );
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server1"), "trace.log"),
            archiveRequest ? response : request,
            Token
        );
        await fixture.WriteZip("server1", ("trace.log", End, archiveRequest ? request : response));
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Strategy = SoapSearchStrategy.Both,
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Request, result.Request!);
        await SoapLogExtractorTests.AssertPreserved(SampleSoapLog.Response, result.Response!);
    }

    [Test]
    public async Task DoesNotSearchExcludedRotationForAResponse()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.1.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request),
            Token
        );
        await File.WriteAllTextAsync(Path.Combine(directory, "trace.log"), Pair("other"), Token);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.0.log"),
            SoapLogExtractorTests.Event("target", "Servis cevap verdi:", SampleSoapLog.Response),
            Token
        );
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.1.log"),
            Start.AddHours(1).UtcDateTime
        );
        File.SetLastWriteTimeUtc(Path.Combine(directory, "trace.log"), End.AddHours(1).UtcDateTime);
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.0.log"),
            End.AddHours(2).UtcDateTime
        );
        var result = await fixture.Searcher.Search(fixture.Request(), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Partial);
        await Assert.That(result.Response).IsNull();
    }

    [Test]
    public async Task RetainsExtractionErrorsButNotPerFileMissingResponseErrors()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.1.log"),
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request)
                + SoapLogExtractorTests.Event("target", "Servis cevap verdi:", "<broken"),
            Token
        );
        await File.WriteAllTextAsync(
            Path.Combine(directory, "trace.log"),
            SoapLogExtractorTests.Event("target", "Servis cevap verdi:", SampleSoapLog.Response),
            Token
        );
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.1.log"),
            Start.AddHours(1).UtcDateTime
        );
        File.SetLastWriteTimeUtc(Path.Combine(directory, "trace.log"), End.UtcDateTime);
        var result = await fixture.Searcher.Search(fixture.Request(), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(1);
        await Assert
            .That(result.Errors[0].LineNumber)
            .IsEqualTo(SampleSoapLog.Request.Count(x => x == '\n') + 2);
        await Assert
            .That(result.Errors[0].Source.EndsWith("trace.1.log", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task SearchFileRemainsIndependentAndReturnsPartialAtItsOwnEof()
    {
        using var fixture = new Fixture();
        var path = Path.Combine(fixture.Live("server1"), "trace.log");
        await File.WriteAllTextAsync(
            path,
            SoapLogExtractorTests.Event("target", "Servis request i aldı:", SampleSoapLog.Request),
            Token
        );
        var result = await fixture.Searcher.SearchFile(path, "target", Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Partial);
        await Assert.That(result.Response).IsNull();
        await Assert.That(result.Errors.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ContinuesAfterMissingServerDirectoryAndRetainsError()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server2"), "trace.log"),
            Pair(),
            Token
        );
        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Servers = ["server1", "server2"],
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(1);
        await Assert
            .That(result.Errors[0].Source.Contains("server1", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task SearchesDatedZipEntriesAndContinuesAfterCorruptArchive()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var brokenDirectory = Path.Combine(
            fixture.Options.ArchiveServerBasePath,
            "application",
            "SERVER1",
            "logs"
        );
        Directory.CreateDirectory(brokenDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(brokenDirectory, "16.10.2026.zip"),
            "not a zip",
            Token
        );
        var directory = Path.Combine(
            fixture.Options.ArchiveServerBasePath,
            "application",
            "SERVER2",
            "logs"
        );
        Directory.CreateDirectory(directory);
        await using (
            var archive = await ZipFile.OpenAsync(
                Path.Combine(directory, "16.10.2026.zip"),
                ZipArchiveMode.Create,
                cancellationToken: Token
            )
        )
        {
            var ignored = archive.CreateEntry("trace.txt");
            ignored.LastWriteTime = End;
            await using (var writer = new StreamWriter(await ignored.OpenAsync(Token)))
            {
                await writer.WriteAsync(Pair(request: "ignored-text-entry").AsMemory(), Token);
            }

            var entry = archive.CreateEntry("folder/trace.log");
            entry.LastWriteTime = End;
            await using var output = new StreamWriter(await entry.OpenAsync(Token));
            await output.WriteAsync(Pair().AsMemory(), Token);
        }

        var result = await fixture.Searcher.Search(
            fixture.Request() with
            {
                Strategy = SoapSearchStrategy.Archive,
                Servers = ["server1", "server2"],
            },
            Token
        );
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.Complete);
        await Assert.That(result.Errors.Count).IsEqualTo(1);
        await Assert.That(result.Request!.Contains("request", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    [Arguments("trace.2.log", SoapSearchOutcome.NotFound)]
    [Arguments("trace.1.log", SoapSearchOutcome.Complete)]
    [Arguments("trace.log", SoapSearchOutcome.Complete)]
    [Arguments("trace.0.log", SoapSearchOutcome.NotFound)]
    [Arguments("15.10.2026.zip", SoapSearchOutcome.NotFound)]
    [Arguments("16.10.2026.zip", SoapSearchOutcome.Complete)]
    [Arguments("17.10.2026.zip", SoapSearchOutcome.NotFound)]
    [Arguments("arbitrary.zip", SoapSearchOutcome.NotFound)]
    public async Task SearchesOnlyFilesWhoseRotationIntervalOrZipDateOverlapsTheWindow(
        string siid,
        SoapSearchOutcome expected
    )
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        var directory = fixture.Live("server1");
        foreach (
            var name in new[]
            {
                "trace.2.log",
                "trace.1.log",
                "trace.log",
                "trace.0.log",
                "15.10.2026.zip",
                "16.10.2026.zip",
                "17.10.2026.zip",
                "arbitrary.zip",
            }
        )
        {
            var path = Path.Combine(directory, name);
            if (name.EndsWith(".zip", StringComparison.Ordinal))
            {
                await using var archive = await ZipFile.OpenAsync(
                    path,
                    ZipArchiveMode.Create,
                    cancellationToken: Token
                );
                var entry = archive.CreateEntry("trace.log");
                entry.LastWriteTime = End;
                await using var writer = new StreamWriter(await entry.OpenAsync(Token));
                await writer.WriteAsync(Pair(name).AsMemory(), Token);
            }
            else
            {
                await File.WriteAllTextAsync(path, Pair(name), Token);
            }
        }

        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.2.log"),
            Start.AddHours(-1).UtcDateTime
        );
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.1.log"),
            Start.AddHours(1).UtcDateTime
        );
        File.SetLastWriteTimeUtc(Path.Combine(directory, "trace.log"), End.AddHours(1).UtcDateTime);
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "trace.0.log"),
            End.AddHours(2).UtcDateTime
        );
        var result = await fixture.Searcher.Search(fixture.Request(siid), Token);
        await Assert.That(result.Outcome).IsEqualTo(expected);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
    }

    [Test]
    public async Task MissingMetadataIsAnIncompleteSearchNotNoMatch()
    {
        using var fixture = new Fixture();
        var result = await fixture.Searcher.Search(fixture.Request(), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.IncompleteSearch);
        await Assert.That(result.Errors.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("{")]
    [Arguments("{}")]
    [Arguments("null")]
    [Arguments("[null]")]
    [Arguments("[{\"private-property\": \"private-value\"}]")]
    public async Task InvalidMetadataIsAConfigurationErrorWithASafeMessage(string contents)
    {
        using var fixture = new Fixture();
        await File.WriteAllTextAsync(fixture.Options.MetadataFilePath, contents, Token);
        try
        {
            await fixture.Searcher.Search(fixture.Request(), Token);
        }
        catch (SoapSearchConfigurationException ex)
        {
            await Assert.That(ex.Message).IsEqualTo("The SOAP metadata file is invalid.");
            return;
        }

        throw new InvalidOperationException("Expected a SOAP configuration error.");
    }

    [Test]
    public async Task ValidatesSelectedServers()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await Assert
            .That(async () =>
                await fixture.Searcher.Search(
                    fixture.Request() with
                    {
                        Servers = ["unknown"],
                    },
                    Token
                )
            )
            .Throws<SoapSearchConfigurationException>();
    }

    [Test]
    public async Task NoMatchesWithoutErrorsIsNotFound()
    {
        using var fixture = new Fixture();
        await fixture.WriteMetadata();
        await File.WriteAllTextAsync(
            Path.Combine(fixture.Live("server1"), "trace.log"),
            Pair("other"),
            Token
        );
        var result = await fixture.Searcher.Search(fixture.Request(), Token);
        await Assert.That(result.Outcome).IsEqualTo(SoapSearchOutcome.NotFound);
        await Assert.That(result.Errors.Count).IsEqualTo(0);
    }

    private static string Pair(string siid = "target", string request = "request") =>
        SoapLogExtractorTests.Event(
            siid,
            "Servis request i aldı:",
            SoapLogExtractorTests.Envelope(request)
        )
        + SoapLogExtractorTests.Event(
            siid,
            "Servis cevap verdi:",
            SoapLogExtractorTests.Envelope("response")
        );

    private sealed class Fixture : IDisposable
    {
        private readonly string _root = Path.Combine(
            Path.GetTempPath(),
            "opencode",
            "reach-soap-tests",
            Guid.NewGuid().ToString("N")
        );
        public SoapSearchOptions Options { get; }
        public SoapSearcher Searcher { get; }

        public Fixture()
        {
            Directory.CreateDirectory(_root);
            Options = new SoapSearchOptions
            {
                MetadataFilePath = Path.Combine(_root, "cached-metadata.json"),
                LiveServerBasePath = Path.Combine(_root, "live"),
                ArchiveServerBasePath = Path.Combine(_root, "archive"),
            };
            Searcher = new SoapSearcher(
                Microsoft.Extensions.Options.Options.Create(Options),
                new SoapLogExtractor(new SoapEnvelopeFormatter())
            );
        }

        public string Live(string server)
        {
            var directory = Path.Combine(Options.LiveServerBasePath, server, "logs");
            Directory.CreateDirectory(directory);
            return directory;
        }

        public Task WriteZip(
            string server,
            params (string Name, DateTimeOffset Time, string Content)[] entries
        ) => WriteZipWithEncoding(new UTF8Encoding(false, true), server, entries);

        public async Task WriteZipWithEncoding(
            Encoding encoding,
            string server,
            params (string Name, DateTimeOffset Time, string Content)[] entries
        ) =>
            await WriteZipBytes(
                server,
                entries
                    .Select(entry =>
                        (
                            entry.Name,
                            entry.Time,
                            encoding
                                .GetPreamble()
                                .Concat(encoding.GetBytes(entry.Content))
                                .ToArray()
                        )
                    )
                    .ToArray()
            );

        public async Task WriteZipBytes(
            string server,
            params (string Name, DateTimeOffset Time, byte[] Content)[] entries
        )
        {
            var directory = Path.Combine(
                Options.ArchiveServerBasePath,
                "application",
                server.ToUpperInvariant(),
                "logs"
            );
            Directory.CreateDirectory(directory);
            await using var archive = await ZipFile.OpenAsync(
                Path.Combine(directory, "16.10.2026.zip"),
                ZipArchiveMode.Create,
                cancellationToken: Token
            );
            foreach (var item in entries)
            {
                var entry = archive.CreateEntry(item.Name);
                entry.LastWriteTime = item.Time.ToLocalTime();
                await using var stream = await entry.OpenAsync(Token);
                await stream.WriteAsync(item.Content, Token);
            }
        }

        public SoapSearchRequest Request(string siid = "target") =>
            new(siid, "application", ["server1"], Start, End, SoapSearchStrategy.Live);

        public Task WriteMetadata() =>
            File.WriteAllTextAsync(
                Options.MetadataFilePath,
                """
                [
                  {
                    "Name": "application",
                    "TeamName": "team",
                    "UK": "",
                    "ACI": "",
                    "LogPath": "logs",
                    "SearchTerm": "",
                    "Servers": ["server1", "server2"],
                    "LogSearchPattern": "",
                    "ArchiveDirectoryName": "application"
                  }
                ]
                """,
                Token
            );

        public void Dispose() => Directory.Delete(_root, recursive: true);
    }
}
