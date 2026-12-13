using System.Net;
using System.Net.Http.Json;
using Consultations.Application;
using Consultations.Domain;
using Consultations.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Consultations.Tests;

public sealed class AppFactory : WebApplicationFactory<Program>
{
    private readonly string file = Path.Combine(Path.GetTempPath(),$"consultations-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(x => x.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock,FixedClock>();
        });
        var postgres = Environment.GetEnvironmentVariable("NURSE_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(postgres))
        {
            builder.ConfigureAppConfiguration((_,config) => config.AddInMemoryCollection(
                new Dictionary<string,string?> { ["ConnectionStrings:Database"] = postgres }));
            return;
        }
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ConsultationsDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ConsultationsDbContext>>();
            services.AddDbContext<ConsultationsDbContext>(options => options.UseSqlite($"Data Source={file}"));
        });
    }

    public async Task<HttpClient> LoginAsync(string login = "client")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        var response = await client.PostAsJsonAsync("/api/session",new { login,password=InitialData.Password },TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return client;
    }
}

public sealed class ApiTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task CreationSavesConsultationAssignmentAndFirstMessage()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        var response = await client.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<ConsultationReceipt>(TestContext.Current.CancellationToken);
        Assert.Equal("Assigned",receipt!.Status);
        Assert.Equal(TestData.Now.AddMinutes(15),receipt.FirstReplyDueAt);
        Assert.Equal("Asia/Yekaterinburg",receipt.TimeZoneId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
        Assert.Equal(1,await db.Consultations.CountAsync(x => x.Id == command.OperationId,TestContext.Current.CancellationToken));
        Assert.Equal(1,await db.Assignments.CountAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken));
        Assert.Equal(command.Question,(await db.Messages.SingleAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken)).Text);
    }

    [Fact]
    public async Task RepeatedConcurrentRequestCreatesOneConsultation()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        var responses = await Task.WhenAll(Enumerable.Range(0,12).Select(_ => client.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken)));
        Assert.Single(responses,x => x.StatusCode == HttpStatusCode.Created);
        Assert.All(responses,x => Assert.True(x.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
        Assert.Equal(1,await db.Messages.CountAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken));
        Assert.Equal(1,await db.Assignments.CountAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConcurrentNewRequestsKeepLoadsBalanced()
    {
        using var client = await factory.LoginAsync();
        var responses = await Task.WhenAll(Enumerable.Range(0,12).Select(_ => client.PostAsJsonAsync("/api/consultations",TestData.Command(),TestContext.Current.CancellationToken)));
        Assert.All(responses,x => Assert.Equal(HttpStatusCode.Created,x.StatusCode));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
        var first = await db.Assignments.CountAsync(x => x.NurseId == InitialData.Id(11) && x.EndedAt == null,TestContext.Current.CancellationToken);
        var second = await db.Assignments.CountAsync(x => x.NurseId == InitialData.Id(12) && x.EndedAt == null,TestContext.Current.CancellationToken);
        Assert.InRange(Math.Abs(first-second),0,1);
    }

    [Fact]
    public async Task UnsupportedNurseLanguageLeavesRequestWaiting()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command() with { Language="de" };
        var response = await client.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<ConsultationReceipt>(TestContext.Current.CancellationToken);
        Assert.Equal("Waiting",receipt!.Status);
        Assert.Null(receipt.NurseId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
        Assert.False(await db.Assignments.AnyAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken));
        Assert.True(await db.Messages.AnyAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EnglishRequestGetsEnglishSpeakingNurse()
    {
        using var client = await factory.LoginAsync();
        var response = await client.PostAsJsonAsync("/api/consultations",TestData.Command() with { Language="en",CountryCode="US",City="New York" },TestContext.Current.CancellationToken);
        var receipt = await response.Content.ReadFromJsonAsync<ConsultationReceipt>(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        Assert.Equal(InitialData.Id(13),receipt!.NurseId);
        Assert.Equal("America/New_York",receipt.TimeZoneId);
    }

    [Fact]
    public async Task ChangedQuestionWithSameIdReturnsConflict()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        await client.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken);
        var response = await client.PostAsJsonAsync("/api/consultations",command with { Question="Другой вопрос." },TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
    }

    [Theory]
    [InlineData("RU","Пермь","Asia/Yekaterinburg")]
    [InlineData("DE","Berlin","Europe/Berlin")]
    [InlineData("US","New York","America/New_York")]
    public async Task ClientRegionDeterminesTimeZone(string country, string city, string zone)
    {
        using var client = await factory.LoginAsync();
        var response = await client.PostAsJsonAsync("/api/consultations",TestData.Command() with { CountryCode=country,City=city },TestContext.Current.CancellationToken);
        var receipt = await response.Content.ReadFromJsonAsync<ConsultationReceipt>(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        Assert.Equal(zone,receipt!.TimeZoneId);
        Assert.Equal(TimeSpan.Zero,receipt.CreatedAt.Offset);
    }

    [Fact]
    public async Task NurseWithClosedShiftIsNotAssigned()
    {
        using var client = await factory.LoginAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
        var shift = await db.NurseShifts.SingleAsync(x => x.Id == InitialData.Id(113),TestContext.Current.CancellationToken);
        shift.EndedAt = TestData.Now.UtcDateTime.AddMinutes(-1);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        try
        {
            var response = await client.PostAsJsonAsync("/api/consultations",TestData.Command() with { Language="en" },TestContext.Current.CancellationToken);
            var receipt = await response.Content.ReadFromJsonAsync<ConsultationReceipt>(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Created,response.StatusCode);
            Assert.Equal("Waiting",receipt!.Status);
            Assert.Null(receipt.NurseId);
        }
        finally
        {
            shift.EndedAt = null;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task AnotherClientCannotReadRequestThroughReplay()
    {
        using var first = await factory.LoginAsync();
        using var second = await factory.LoginAsync("client2");
        var command = TestData.Command();
        await first.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken);
        var response = await second.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
        Assert.DoesNotContain("nurseId",await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("nurse1")]
    [InlineData("registrar")]
    public async Task NonClientRoleCannotCreateRequest(string login)
    {
        using var client = await factory.LoginAsync(login);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PostAsJsonAsync("/api/consultations",TestData.Command(),TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task AnonymousRequestIsRejected()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync("/api/consultations",TestData.Command(),TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task MissingQuestionIsRejectedBeforeSaving()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command();
        var body = new { command.OperationId,command.CountryCode,command.City,command.Language };
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/consultations",body,TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task UnknownRegionDoesNotCreateRecords()
    {
        using var client = await factory.LoginAsync();
        var command = TestData.Command() with { City="Неизвестный город" };
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/api/consultations",command,TestContext.Current.CancellationToken)).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>().Consultations.AnyAsync(x => x.Id == command.OperationId,TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DatabaseStoreHonorsSameContractAsMemoryStore()
    {
        using var client = await factory.LoginAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        await IntakeContract.AssertAsync(scope.ServiceProvider.GetRequiredService<IIntakeStore>());
    }

    [Fact]
    public async Task InvalidClientRollsBackWholeConsultation()
    {
        using var client = await factory.LoginAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IIntakeStore>();
        var command = TestData.Command();
        var receipt = new ConsultationReceipt(command.OperationId,TestData.Now,TestData.Now.AddMinutes(15),"Waiting",null,null,"Asia/Yekaterinburg");
        await Assert.ThrowsAsync<DbUpdateException>(() => store.ExecuteAsync(session =>
        {
            session.Add(new(Guid.NewGuid(),new string('A',64),command,new(InitialData.Id(31),"Asia/Yekaterinburg"),receipt,null));
            return Task.FromResult(0);
        },TestContext.Current.CancellationToken));
        var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
        Assert.False(await db.Consultations.AnyAsync(x => x.Id == command.OperationId,TestContext.Current.CancellationToken));
        Assert.False(await db.Messages.AnyAsync(x => x.ConsultationId == command.OperationId,TestContext.Current.CancellationToken));
    }
}
