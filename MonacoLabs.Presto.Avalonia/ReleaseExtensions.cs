namespace MonacoLabs.Presto;

internal static class ReleaseExtensions
{
    /// <summary>
    /// Runs <paramref name="release"/> once, told whether <paramref name="timer"/> was reverted, however the timer ends: from
    /// <see cref="Timer.WhenEnded"/> or <see cref="Timer.OnComplete"/>, whichever comes first, and at once when it already ended.
    /// </summary>
    /// <remarks>It follows an <see cref="Timer.OnComplete"/> already set, and one set later, which replaces it, does not keep it from running.</remarks>
    internal static void ReleaseWhenEnded(this Timer timer, Action<bool> release)
    {
        timer.OnComplete += Completed;
        timer.WhenEnded(Ended);

        void Completed(Timer completed) => Ended();

        void Ended()
        {
            timer.OnComplete -= Completed;
            timer.ForgetEnd(Ended);
            release(timer._reverting);
        }
    }
}
