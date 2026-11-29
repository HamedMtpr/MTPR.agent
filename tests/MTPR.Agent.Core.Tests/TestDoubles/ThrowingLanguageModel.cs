using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class ThrowingLanguageModel : ILanguageModel
{
    public Task<LanguageModelResponse> CompleteAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken) =>
        throw new LanguageModelException("boom");

    public IAsyncEnumerable<LanguageModelChunk> StreamAsync(
        LanguageModelRequest request,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
