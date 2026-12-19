using System.ClientModel;
using System.Runtime.CompilerServices;

namespace HoneyDrunk.AI.Providers.OpenAI;

/// <summary>Discard SDK exception graphs, including errors thrown while creating or disposing streams.</summary>
internal static class SecretRedaction
{
    internal static async Task<T> InvokeAsync<T>(Func<Task<T>> send, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await send().ConfigureAwait(false);
        }
        catch (Exception error) when (Translate(error, ct) is { } replacement)
        {
            throw replacement;
        }
    }

    internal static async IAsyncEnumerable<T> Stream<T>(Func<IAsyncEnumerable<T>> create, [EnumeratorCancellation] CancellationToken ct)
        where T : class
    {
        var enumerator = await InvokeAsync(() => Task.FromResult(create().GetAsyncEnumerator(ct)), ct).ConfigureAwait(false);
        try
        {
            while (await ReadAsync(enumerator, ct).ConfigureAwait(false) is { } item)
            {
                ct.ThrowIfCancellationRequested();
                yield return item;
            }
        }
        finally
        {
            await DisposeAsync(enumerator, ct).ConfigureAwait(false);
        }
    }

    private static async ValueTask<T?> ReadAsync<T>(IAsyncEnumerator<T> enumerator, CancellationToken ct)
        where T : class
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await enumerator.MoveNextAsync().ConfigureAwait(false) ? enumerator.Current : null;
        }
        catch (Exception error) when (Translate(error, ct) is { } replacement)
        {
            throw replacement;
        }
    }

    private static async ValueTask DisposeAsync(IAsyncDisposable enumerator, CancellationToken ct)
    {
        try
        {
            await enumerator.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error) when (Translate(error, ct) is { } replacement)
        {
            throw replacement;
        }
    }

    private static Exception Translate(Exception error, CancellationToken ct) => error switch
    {
        OperationCanceledException when ct.IsCancellationRequested => new OperationCanceledException(ct),
        OperationCanceledException or TimeoutException => new TimeoutException("OpenAI request timed out."),
        ClientResultException failure => new OpenAIProviderException(failure.Status),
        _ => new OpenAIProviderException(),
    };
}
