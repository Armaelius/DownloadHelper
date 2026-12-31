using System;
using System.Security.Cryptography;

namespace DownloadHelper
{
    internal enum QueueItemState
    {
        Queued,
        Downloading,
        Succeeded,
        Failed,
        Cancelled,
        Skipped
    }

    internal sealed class QueueItem
    {
        public int Number { get; set; }
        public DownloadRequest Request { get; set; }
        public QueueItemState State { get; set; }
        public string Phase { get; set; }
        public int? Percent { get; set; }
        public string Error { get; set; }
        public string FinalPath { get; set; }
        public string LogPath { get; set; }
        public DateTime AddedAt { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
    }

    internal static class QueuePolicy
    {
        public const int MinDelaySeconds = 10;
        public const int MaxDelaySeconds = 30;

        public static int NextDelaySeconds()
        {
            var bytes = new byte[4];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            uint value = BitConverter.ToUInt32(bytes, 0);
            return MinDelaySeconds + (int)(value % (uint)(MaxDelaySeconds - MinDelaySeconds + 1));
        }
    }
}
