namespace TaskManagementApi.Application.TaskDetails
{
    // Limits how many external calls run at the same time.
    // Register as a singleton: all requests must share the same limit.
    public sealed class ExternalCallLimiter
    {
        private readonly SemaphoreSlim _gate;

        public ExternalCallLimiter(int maxConcurrentCalls)
        {
            _gate = new SemaphoreSlim(maxConcurrentCalls, maxConcurrentCalls);
        }

        public async Task<T> RunAsync<T>(Func<Task<T>> call, CancellationToken ct)
        {
            await _gate.WaitAsync(ct);
            try
            {
                return await call();
            }
            finally
            {
                _gate.Release();
            }
        }
    }
}
