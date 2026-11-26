namespace SystemGameManager.AudioManager.Service;

public static class AudioOverrideRegistry
{
    private static int activeOverrides;

    public static bool HasActiveOverride => Volatile.Read(ref activeOverrides) > 0;

    public static IDisposable Acquire()
    {
        Interlocked.Increment(ref activeOverrides);
        return new AudioOverrideLease();
    }

    private sealed class AudioOverrideLease : IDisposable
    {
        private int isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref isDisposed, 1) == 0)
            {
                Interlocked.Decrement(ref activeOverrides);
            }
        }
    }
}
