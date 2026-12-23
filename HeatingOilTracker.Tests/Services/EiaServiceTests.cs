using FluentAssertions;
using HeatingOilTracker.Core.Models;
using HeatingOilTracker.Core.Services;
using System.Globalization;
using System.Net;
using Xunit;

namespace HeatingOilTracker.Tests.Services;

public class EiaServiceTests
{
    private const string TestKey = "test-key";

    private const string BlockedPage =
        "<HTML><HEAD><TITLE>Access Denied</TITLE></HEAD><BODY><H1>Access Denied</H1></BODY></HTML>";

    private const string PriceJson = """
        {"response":{"data":[
          {"period":"2026-12-07","duoarea":"NUS","area-name":"U.S.","process":"PRS","value":"5.088"},
          {"period":"2026-12-14","duoarea":"NUS","area-name":"U.S.","process":"PRS","value":"4.828"},
          {"period":"2026-11-30","duoarea":"NUS","area-name":"U.S.","process":"PRS","value":null}
        ]}}
        """;

    private static string ErrorJson(string code) =>
        $$"""{"error": {"code": "{{code}}", "message": "details"} }""";

    private static EiaService CreateSut(StubHandler handler, string key = TestKey) =>
        new(() => key, new HttpClient(handler));

    [Fact]
    public async Task GetWeeklyPricesAsync_RequestsResidentialPricesWithinDateWindow()
    {
        var handler = new StubHandler(HttpStatusCode.OK, PriceJson);
        var expectedStart = DateTime.Today.AddDays(-7 * 56).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await CreateSut(handler).GetWeeklyPricesAsync("NUS", weeks: 56);

        var query = Uri.UnescapeDataString(handler.RequestUri!.Query);
        query.Should().Contain("facets[product][]=EPD2F")
            .And.Contain("facets[process][]=PRS")
            .And.Contain($"start={expectedStart}");
    }

    [Fact]
    public async Task Requests_IdentifyAppWithProjectUrl()
    {
        var handler = new StubHandler(HttpStatusCode.OK, PriceJson);

        await CreateSut(handler).GetWeeklyPricesAsync("NUS");

        // EIA's firewall rejects a User-Agent without a reference URL.
        handler.UserAgent.Should().Be("HeatingOilTracker/1.0 (+https://github.com/bernpuc/HeatingOilTracker)");
    }

    [Fact]
    public async Task GetWeeklyPricesAsync_ReturnsPricesNewestFirstAndSkipsMissingValues()
    {
        var result = await CreateSut(new StubHandler(HttpStatusCode.OK, PriceJson)).GetWeeklyPricesAsync("NUS");

        result.Select(p => p.PricePerGallon).Should().Equal(4.828m, 5.088m);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "API_KEY_INVALID", EiaFailure.ApiKeyRejected)]
    [InlineData(HttpStatusCode.Forbidden, "API_KEY_DISABLED", EiaFailure.ApiKeyRejected)]
    [InlineData(HttpStatusCode.TooManyRequests, "OVER_RATE_LIMIT", EiaFailure.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, "OTHER", EiaFailure.HttpError)]
    public async Task ApiError_IsClassifiedByErrorCode(HttpStatusCode status, string code, EiaFailure expected)
    {
        var act = () => CreateSut(new StubHandler(status, ErrorJson(code))).GetWeeklyPricesAsync("NUS");

        var ex = (await act.Should().ThrowAsync<EiaApiException>()).Which;
        ex.Failure.Should().Be(expected);
        ex.StatusCode.Should().Be(status);
        ex.ToString().Should().NotContain(TestKey);
    }

    [Fact]
    public async Task HtmlForbiddenPage_IsReportedAsBlockedNotAsBadKey()
    {
        var act = () => CreateSut(new StubHandler(HttpStatusCode.Forbidden, BlockedPage)).GetWeeklyPricesAsync("NUS");

        (await act.Should().ThrowAsync<EiaApiException>()).Which.Failure.Should().Be(EiaFailure.Blocked);
    }

    [Fact]
    public async Task ConnectionFailureAndTimeout_AreReportedAsNetwork()
    {
        foreach (Exception error in new Exception[] { new HttpRequestException("no route"), new TaskCanceledException() })
        {
            var act = () => CreateSut(new StubHandler(error)).GetWeeklyPricesAsync("NUS");

            (await act.Should().ThrowAsync<EiaApiException>()).Which.Failure.Should().Be(EiaFailure.Network);
        }
    }

    [Fact]
    public async Task MissingKey_FailsWithoutSendingRequest()
    {
        var handler = new StubHandler(HttpStatusCode.OK, PriceJson);

        var act = () => CreateSut(handler, key: " ").GetWeeklyPricesAsync("NUS");

        (await act.Should().ThrowAsync<EiaApiException>()).Which.Failure.Should().Be(EiaFailure.ApiKeyMissing);
        handler.RequestUri.Should().BeNull();
    }

    [Fact]
    public void FindYearAgo_MatchesByDateAcrossOffSeasonGap()
    {
        var prices = new[] { Price(2026, 12, 14), Price(2026, 10, 5), Price(2026, 3, 30), Price(2025, 12, 22), Price(2025, 12, 15) };

        EiaHeatingOilPrice.FindYearAgo(prices)!.Period.Should().Be(new DateOnly(2025, 12, 15));
    }

    [Fact]
    public void FindYearAgo_ReturnsNullWhenNoPriceIsCloseEnough()
    {
        EiaHeatingOilPrice.FindYearAgo([Price(2026, 12, 14), Price(2026, 10, 5)]).Should().BeNull();
        EiaHeatingOilPrice.FindYearAgo([]).Should().BeNull();
    }

    private static EiaHeatingOilPrice Price(int year, int month, int day) =>
        new(new DateOnly(year, month, day), "NUS", "U.S.", 4m);

    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public StubHandler(HttpStatusCode status, string body)
            : this(() => new HttpResponseMessage(status) { Content = new StringContent(body) }) { }

        public StubHandler(Exception error) : this(() => throw error) { }

        public Uri? RequestUri { get; private set; }
        public string? UserAgent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            UserAgent = request.Headers.UserAgent.ToString();
            return Task.FromResult(respond());
        }
    }
}
