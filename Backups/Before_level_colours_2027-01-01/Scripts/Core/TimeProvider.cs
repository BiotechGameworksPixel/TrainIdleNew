using System;

namespace TrainIdle.Core
{
    /// <summary>Wall-clock abstraction so save/offline logic can be unit tested.</summary>
    public interface ITimeProvider
    {
        DateTime UtcNow { get; }
    }

    public sealed class SystemTimeProvider : ITimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
