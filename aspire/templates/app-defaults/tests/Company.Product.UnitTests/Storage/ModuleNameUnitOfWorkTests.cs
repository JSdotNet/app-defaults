using Company.Product.Storage;
using JSdotNet.Domain.Entities;
using JSdotNet.Handlers;
using JSdotNet.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Company.Product.UnitTests.Storage;

/// <summary>
/// The save of ADR 0005 hands each domain event to its handlers once, whichever base its aggregate has.
/// Nothing is staged on the DbContext, so no test opens a connection.
/// </summary>
public sealed class ModuleNameUnitOfWorkTests : IDisposable
{
    private readonly RecordingHandler _handler = new();
    private readonly ServiceProvider _services;
    private readonly ModuleNameDbContext _db = new(new DbContextOptionsBuilder<ModuleNameDbContext>().UseSqlServer().Options);
    private readonly ModuleNameUnitOfWork _unitOfWork;

    public ModuleNameUnitOfWorkTests()
    {
        _services = new ServiceCollection().AddSingleton<IDomainEventHandler<Raised>>(_handler).BuildServiceProvider();
        _unitOfWork = new ModuleNameUnitOfWork(_db, new DomainEventDispatcher(_services));
    }

    [Fact]
    public async Task Save_MutableAggregate_DispatchesItsEventOnce()
    {
        var aggregate = new MutableSample(Guid.NewGuid());
        Assert.IsType<Ok>(aggregate.Change("changed").Value);
        _unitOfWork.Track(aggregate);

        var result = await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal(["changed"], _handler.Handled);
    }

    [Fact]
    public async Task Save_MutableAggregateRaisesOneEventObjectTwice_DispatchesBoth()
    {
        var changed = new Raised("changed");
        var aggregate = new MutableSample(Guid.NewGuid());
        Assert.IsType<Ok>(aggregate.Record(changed).Value);
        Assert.IsType<Ok>(aggregate.Record(changed).Value);
        _unitOfWork.Track(aggregate);

        var result = await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal(["changed", "changed"], _handler.Handled);
    }

    [Fact]
    public async Task Save_ImmutableAggregate_DispatchesItsEventOnce()
    {
        _unitOfWork.Track(new ImmutableSample(Guid.NewGuid()).Change("changed"));

        var result = await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal(["changed"], _handler.Handled);
    }

    [Fact]
    public async Task Save_ReactionTracksTheNextVersion_DispatchesOnlyWhatThatVersionAdded()
    {
        var aggregate = new ImmutableSample(Guid.NewGuid()).Change("changed");
        _unitOfWork.Track(aggregate);
        _handler.Reactions["changed"] = () => _unitOfWork.Track(aggregate.Change("reacted"));

        var result = await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal(["changed", "reacted"], _handler.Handled);
    }

    [Fact]
    public async Task Save_AgainInTheSameScope_DoesNotRepeatAnEvent()
    {
        _unitOfWork.Track(new ImmutableSample(Guid.NewGuid()).Change("changed"));
        await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal(["changed"], _handler.Handled);
    }

    [Fact]
    public async Task Save_TwoEventsWithTheSameValues_DispatchesBoth()
    {
        _unitOfWork.Track(new ImmutableSample(Guid.NewGuid()).Change("changed").Change("changed"));

        var result = await _unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.IsType<Ok>(result.Value);
        Assert.Equal(["changed", "changed"], _handler.Handled);
    }

    public void Dispose()
    {
        _db.Dispose();
        _services.Dispose();
    }

    private sealed record Raised(string Name) : IDomainEvent;

    private sealed class MutableSample(Guid id) : AggregateRoot<Guid>(id)
    {
        public Result Change(string name) => Record(new Raised(name));

        public Result Record(Raised raised)
        {
            Raise(raised);
            return Result.Success();
        }
    }

    private sealed record ImmutableSample : ImmutableAggregateRoot<ImmutableSample, Guid>
    {
        public ImmutableSample(Guid id) => Id = id;

        public override Guid Id { get; }

        public ImmutableSample Change(string name) => Raise(new Raised(name));

        public bool Equals(ImmutableSample? other) => base.Equals(other);

        public override int GetHashCode() => base.GetHashCode();
    }

    private sealed class RecordingHandler : IDomainEventHandler<Raised>
    {
        // Refuses past this many calls, so a save that repeats its events fails instead of hanging.
        private const int MaxCalls = 5;

        public List<string> Handled { get; } = [];

        public Dictionary<string, Action> Reactions { get; } = [];

        public Task<Result> Handle(Raised domainEvent, CancellationToken ct)
        {
            Handled.Add(domainEvent.Name);
            if (Handled.Count > MaxCalls)
            {
                return Task.FromResult<Result>(Error.Validation("test.repeated-events", "The save repeats its events."));
            }

            if (Reactions.TryGetValue(domainEvent.Name, out var react))
            {
                react();
            }

            return Task.FromResult(Result.Success());
        }
    }
}
