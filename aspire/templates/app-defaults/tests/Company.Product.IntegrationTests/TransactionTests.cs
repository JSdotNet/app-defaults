using Company.Product.Items;
using Company.Product.Items.Domain;
using JSdotNet.Domain.Entities;
using JSdotNet.Handlers;
using JSdotNet.Results;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Company.Product.IntegrationTests;

/// <summary>
/// The transaction across handlers of ADR 0005 against a real database: a step that rolls back leaves
/// nothing behind, and its events are dispatched again when it runs again.
/// </summary>
public sealed class TransactionTests : IClassFixture<ApiFactory>, IDisposable
{
    private static readonly Error _refused = Error.Validation("test.refused", "The step refuses.");

    private readonly RecordingHandler _handler = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly IServiceScope _scope;
    private readonly IModuleNameUnitOfWork _unitOfWork;

    public TransactionTests(ApiFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IDomainEventHandler<Raised>>(_handler)));
        _scope = _factory.Services.CreateScope();
        _unitOfWork = _scope.ServiceProvider.GetRequiredService<IModuleNameUnitOfWork>();
    }

    [Fact]
    public async Task InTransaction_EventDispatchedBeforeTheStep_IsNotDispatchedAgain()
    {
        var aggregate = new Sample(Guid.NewGuid()).Change("before");
        await SaveAsync(aggregate, TestContext.Current.CancellationToken);

        var result = await _unitOfWork.InTransactionAsync(
            ct => SaveAsync(aggregate.Change("inside"), ct), TestContext.Current.CancellationToken);

        Assert.IsType<Ok<int>>(result.Value);
        Assert.Equal(["before", "inside"], _handler.Handled);
    }

    [Fact]
    public async Task InTransaction_StepRunsAgainAfterATransientFault_DispatchesItsEventAgain()
    {
        var aggregate = new Sample(Guid.NewGuid()).Change("inside");
        var attempts = 0;

        var result = await _unitOfWork.InTransactionAsync(
            async ct =>
            {
                var saved = await SaveAsync(aggregate, ct);
                return ++attempts == 1 ? throw new TimeoutException("transient") : saved;
            },
            TestContext.Current.CancellationToken);

        Assert.IsType<Ok<int>>(result.Value);
        Assert.Equal(["inside", "inside"], _handler.Handled);
    }

    [Fact]
    public async Task InTransaction_StepRefused_DispatchesItsEventAgainWhenItIsSavedAgain()
    {
        var aggregate = new Sample(Guid.NewGuid()).Change("inside");
        await _unitOfWork.InTransactionAsync<int>(
            async ct =>
            {
                await SaveAsync(aggregate, ct);
                return _refused;
            },
            TestContext.Current.CancellationToken);

        await SaveAsync(aggregate, TestContext.Current.CancellationToken);

        Assert.Equal(["inside", "inside"], _handler.Handled);
    }

    [Fact]
    public async Task InTransaction_StepRefused_LeavesNoChangeForALaterSave()
    {
        var items = _scope.ServiceProvider.GetRequiredService<IItemRepository>();
        var item = Assert.IsType<Ok<Item>>(Item.Create("Refused", DateTimeOffset.UnixEpoch).Value).Value;
        await _unitOfWork.InTransactionAsync<int>(
            ct =>
            {
                items.Add(item);
                return Task.FromResult<Result<int>>(_refused);
            },
            TestContext.Current.CancellationToken);

        await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Null(await items.GetByIdAsync(item.Id, TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        _scope.Dispose();
        _factory.Dispose();
    }

    private async Task<Result<int>> SaveAsync(Sample aggregate, CancellationToken cancellationToken)
    {
        _unitOfWork.Track(aggregate);
        Assert.IsType<Ok>((await _unitOfWork.SaveChangesAsync(cancellationToken)).Value);
        return 0;
    }

    private sealed record Raised(string Name) : IDomainEvent;

    private sealed record Sample : ImmutableAggregateRoot<Sample, Guid>
    {
        public Sample(Guid id) => Id = id;

        public override Guid Id { get; }

        public Sample Change(string name) => Raise(new Raised(name));

        public bool Equals(Sample? other) => base.Equals(other);

        public override int GetHashCode() => base.GetHashCode();
    }

    private sealed class RecordingHandler : IDomainEventHandler<Raised>
    {
        public List<string> Handled { get; } = [];

        public Task<Result> Handle(Raised domainEvent, CancellationToken ct)
        {
            Handled.Add(domainEvent.Name);
            return Task.FromResult(Result.Success());
        }
    }
}
