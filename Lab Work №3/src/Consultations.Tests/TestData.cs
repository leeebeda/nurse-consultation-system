using Consultations.Application;
using Consultations.Domain;
using Consultations.Infrastructure;

namespace Consultations.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026,12,13,10,0,0,TimeSpan.Zero);
    public static CreateConsultationCommand Command() => new(Guid.NewGuid(),"RU","Пермь","ru","Нужна консультация.");
    public static ConsultationService Service(IIntakeStore store) =>
        new(store, new LeastLoadedNursePolicy(), new FirstReplyPolicy(), new FixedClock());
}

internal sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow => TestData.Now;
}

internal sealed class MemoryIntakeStore : IIntakeStore, IIntakeSession
{
    private readonly SemaphoreSlim gate = new(1,1);
    private Dictionary<Guid,StoredConsultation> values = [];

    public async Task<T> ExecuteAsync<T>(Func<IIntakeSession,Task<T>> action, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        var original = values;
        values = new(values);
        try { return await action(this); }
        catch { values = original; throw; }
        finally { gate.Release(); }
    }

    public Task<StoredConsultation?> FindAsync(Guid operationId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(values.GetValueOrDefault(operationId));
    }

    public Task<Region?> FindRegionAsync(string countryCode, string cityKey, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Region? region = (countryCode,cityKey) switch
        {
            ("RU","ПЕРМЬ") => new(InitialData.Id(31),"Asia/Yekaterinburg"),
            ("DE","BERLIN") => new(InitialData.Id(32),"Europe/Berlin"),
            ("US","NEW YORK") => new(InitialData.Id(33),"America/New_York"),
            _ => null
        };
        return Task.FromResult(region);
    }

    public Task<bool> IsLanguageSupportedAsync(string language, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(language is "ru" or "en" or "de");
    }

    public Task<IReadOnlyList<NurseCandidate>> ReadCandidatesAsync(string language, DateTimeOffset at, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        int[] supported = language switch { "ru" => [11,12], "en" => [13], _ => [] };
        IReadOnlyList<NurseCandidate> result = at >= new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero)
            ? supported.Select(n => new NurseCandidate(InitialData.Id(n), InitialData.Id(n+100),
                values.Values.Count(x => x.Receipt.NurseId == InitialData.Id(n)))).ToArray() : [];
        return Task.FromResult(result);
    }

    public void Add(NewConsultation consultation) => values.Add(consultation.Receipt.Id,
        new(consultation.ClientId, consultation.RequestHash, consultation.Receipt));
}

internal static class IntakeContract
{
    public static async Task AssertAsync(IIntakeStore store)
    {
        var service = TestData.Service(store);
        var command = TestData.Command();
        var ct = TestContext.Current.CancellationToken;
        Assert.Null(await store.ExecuteAsync(session => session.FindAsync(command.OperationId,ct),ct));
        var first = await service.CreateAsync(command,InitialData.Id(1),ct);
        var repeat = await service.CreateAsync(command,InitialData.Id(1),ct);
        Assert.True(first.IsNew);
        Assert.False(repeat.IsNew);
        Assert.Equal(first.Receipt,repeat.Receipt);
        await Assert.ThrowsAsync<OperationConflictException>(() => service.CreateAsync(
            command with { Question = "Другой вопрос." },InitialData.Id(1),ct));
        Assert.Equal(first.Receipt,(await store.ExecuteAsync(session => session.FindAsync(command.OperationId,ct),ct))!.Receipt);
    }
}
