using Consultations.Domain;
using Consultations.Infrastructure;

namespace Consultations.Tests;

public sealed class DomainAndServiceTests
{
    [Fact]
    public void LeastLoadedNurseIsSelected()
    {
        var selected = new LeastLoadedNursePolicy().Select([
            new(InitialData.Id(11),InitialData.Id(111),4),new(InitialData.Id(12),InitialData.Id(112),1)]);
        Assert.Equal(InitialData.Id(12),selected!.NurseId);
    }

    [Fact]
    public void EqualLoadsHaveDeterministicOrder()
    {
        var policy = new LeastLoadedNursePolicy();
        var first = new NurseCandidate(InitialData.Id(11),InitialData.Id(111),0);
        var second = new NurseCandidate(InitialData.Id(12),InitialData.Id(112),0);
        Assert.Equal(first,policy.Select([second,first]));
        Assert.Equal(first,policy.Select([first,second]));
    }

    [Fact]
    public void EmptyCandidateListReturnsNull() => Assert.Null(new LeastLoadedNursePolicy().Select([]));

    [Fact]
    public void DeadlineIsFifteenMinutesAfterCreation() =>
        Assert.Equal(TestData.Now.AddMinutes(15),new FirstReplyPolicy().DueAt(TestData.Now));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void EmptyQuestionIsRejected(string? question) => Assert.Throws<IntakeValidationException>(() =>
        (TestData.Command() with { Question = question! }).Normalize());

    [Fact]
    public void RequiredIdentifiersAreChecked() => Assert.Throws<IntakeValidationException>(() =>
        (TestData.Command() with { OperationId = Guid.Empty }).Normalize());

    [Fact]
    public async Task MissingNurseLeavesConsultationInQueue()
    {
        var result = await TestData.Service(new MemoryIntakeStore()).CreateAsync(
            TestData.Command() with { Language = "de" },InitialData.Id(1),TestContext.Current.CancellationToken);
        Assert.Equal("Waiting",result.Receipt.Status);
        Assert.Null(result.Receipt.NurseId);
        Assert.Null(result.Receipt.AssignmentId);
        Assert.Equal(TestData.Now.AddMinutes(15),result.Receipt.FirstReplyDueAt);
    }

    [Fact]
    public async Task UnknownLanguageIsRejected() => await Assert.ThrowsAsync<IntakeValidationException>(() =>
        TestData.Service(new MemoryIntakeStore()).CreateAsync(TestData.Command() with { Language = "xx" },
            InitialData.Id(1),TestContext.Current.CancellationToken));

    [Fact]
    public async Task UnknownRegionIsRejected() => await Assert.ThrowsAsync<IntakeValidationException>(() =>
        TestData.Service(new MemoryIntakeStore()).CreateAsync(TestData.Command() with { City = "Неизвестный город" },
            InitialData.Id(1),TestContext.Current.CancellationToken));

    [Fact]
    public async Task FormattingDoesNotCreateAnotherOperation()
    {
        var service = TestData.Service(new MemoryIntakeStore());
        var command = TestData.Command();
        var ct = TestContext.Current.CancellationToken;
        await service.CreateAsync(command,InitialData.Id(1),ct);
        var repeat = await service.CreateAsync(command with { CountryCode=" ru ",City=" ПЕРМЬ ",Language=" RU ",Question=" Нужна консультация. " },InitialData.Id(1),ct);
        Assert.False(repeat.IsNew);
    }

    [Fact]
    public Task MemoryStoreHonorsContract() => IntakeContract.AssertAsync(new MemoryIntakeStore());
}
