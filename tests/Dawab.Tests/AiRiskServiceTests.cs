using System.Net;
using System.Text;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

[Collection("EnvironmentVariable")]
public class AiRiskServiceTests
{
    [Fact]
    public async Task AnalyzeCycleRiskAsync_UsesFallbackAndPersistsAssessmentWhenApiRejectsRequest()
    {
        await using var context = CreateContext();
        var cycle = CreateCycle();
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var previousKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        Environment.SetEnvironmentVariable("GEMINI_API_KEY", "unit-test-key");
        try
        {
            var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var service = new AiRiskService(context, new HttpClient(handler));

            var report = await service.AnalyzeCycleRiskAsync(cycle.Id);

            var assessment = await context.AiRiskAssessments.SingleAsync();
            Assert.Contains("Test cattle", report.AnalysisReport);
            Assert.Contains("يوصى بإضافة تأمين", report.AnalysisReport);
            Assert.Equal(cycle.Id, report.CycleId);
            Assert.Equal(2.5m, report.RiskScore);
            Assert.Equal("Test cattle", assessment.PromptPayload);
            Assert.Equal(report.AnalysisReport, assessment.AiResponse);
            Assert.Equal(1, handler.RequestCount);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY", previousKey);
        }
    }

    [Fact]
    public async Task AnalyzeCycleRiskAsync_ReturnsProviderTextAndPersistsIt()
    {
        await using var context = CreateContext();
        var cycle = CreateCycle();
        context.Cycles.Add(cycle);
        await context.SaveChangesAsync();
        var previousKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        Environment.SetEnvironmentVariable("GEMINI_API_KEY", "unit-test-key");
        try
        {
            const string responseBody = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"provider report\"}]}}]}";
            var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            });
            var service = new AiRiskService(context, new HttpClient(handler));

            var report = await service.AnalyzeCycleRiskAsync(cycle.Id);

            Assert.Equal("provider report", report.AnalysisReport);
            Assert.Equal("provider report", (await context.AiRiskAssessments.SingleAsync()).AiResponse);
            Assert.Equal(1, handler.RequestCount);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY", previousKey);
        }
    }

    [Fact]
    public async Task AnalyzeCycleRiskAsync_ThrowsWhenCycleDoesNotExist()
    {
        await using var context = CreateContext();
        var service = new AiRiskService(context, new HttpClient(new StubHttpMessageHandler(_ =>
            throw new InvalidOperationException("No HTTP request should be sent."))));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.AnalyzeCycleRiskAsync(Guid.NewGuid()));

        Assert.Equal("دورة التسمين غير موجودة.", exception.Message);
        Assert.Empty(await context.AiRiskAssessments.ToListAsync());
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static Cycle CreateCycle() => new()
    {
        Id = Guid.NewGuid(),
        BreederId = Guid.NewGuid(),
        AnimalType = "Test cattle",
        ContractNumber = $"TEST-{Guid.NewGuid():N}",
        InitialWeight = 30m,
        TargetWeight = 60m,
        FundingGoal = 10_000m,
        ExpectedDurationDays = 180,
        IsBarnInsured = false,
        Status = CycleStatus.Funding
    };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(responseFactory(request));
        }
    }
}
