using Microsoft.Extensions.Logging.Abstractions;
using TaskFlow.Application.Processing;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Repositories;

namespace TaskFlow.Tests;

public class JobProcessorTests
{
    [Fact]
    public async Task ProcessAsync_DeliveredAgainAfterCompletion_ExecutesAndCompletesOnlyOnce()
    {
        var job = new Job("example", "\"test payload\"", typeof(string).FullName!);
        var repository = new RecordingRepository(job);
        var handler = new RecordingHandler();
        var processor = new JobProcessor(repository, new UnusedQueue(), handler, NullLogger<JobProcessor>.Instance);

        await processor.ProcessAsync(job.Id);

        Assert.Equal(JobState.Completed, job.State);

        await processor.ProcessAsync(job.Id);

        Assert.Equal(new[] { "test payload" }, handler.ReceivedPayloads);
        Assert.Equal(new[] { JobState.Processing, JobState.Completed }, repository.SavedStates);
    }

    private sealed class RecordingRepository(Job job) : IJobRepository
    {
        public List<JobState> SavedStates { get; } = [];

        public Task<Job?> GetByIdAsync(Guid jobId, CancellationToken cancellationToken)
        {
            return Task.FromResult<Job?>(jobId == job.Id ? job : null);
        }

        public Task UpdateAsync(Job updatedJob, CancellationToken cancellationToken)
        {
            SavedStates.Add(updatedJob.State);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingHandler : IHandlerResolver, IJobHandler<string>
    {
        public List<string> ReceivedPayloads { get; } = [];

        public Type ResolvePayloadType(string payloadType) => typeof(string);

        public IJobHandler ResolveHandler(string payloadType) => this;

        public Task ExecuteAsync(string payload, CancellationToken cancellationToken)
        {
            ReceivedPayloads.Add(payload);
            return Task.CompletedTask;
        }
    }

    private sealed class UnusedQueue : IJobQueue
    {
        public Task EnqueueAsync(Guid jobId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Guid> DequeueAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
