namespace degra_parser_api.Services
{
    /// <summary>
    /// Lets <see cref="ScheduleSyncService"/> wait for the first round of <see cref="SourceDiscoveryService"/> at
    /// startup. Hosted services start in registration order but then run side by side, so without this the first sync
    /// round reads the sources before discovery has saved them, and new schedules wait a whole sync interval.
    /// Singleton, shared by both services.
    /// </summary>
    public class SourceDiscoveryGate
    {
        private readonly TaskCompletionSource _firstRound = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Called after the first discovery round, whether it saved sources or failed.</summary>
        public void FirstRoundFinished() => _firstRound.TrySetResult();

        /// <summary>
        /// Completes when the first discovery round has finished, or returns false after <paramref name="timeout"/>,
        /// so a hanging discovery does not stop the sync for good.
        /// </summary>
        public async Task<bool> WaitForFirstRoundAsync(TimeSpan timeout, TimeProvider time, CancellationToken ct)
        {
            try
            {
                await _firstRound.Task.WaitAsync(timeout, time, ct);
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }
    }
}
