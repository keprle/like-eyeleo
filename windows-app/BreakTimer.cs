using System;

namespace WangYuan
{
    internal enum BreakKind { Short, Long }
    internal enum Notice { None, Warning, Short, Long, SnoozedLong, Complete }

    internal sealed class BreakTimer
    {
        internal const int Round = 50 * 60;
        internal const int ShortLength = 20;
        internal const int PauseLength = 30 * 60;
        internal const int ShortCompletionLength = 3;
        internal const int LongCompletionLength = 8;
        internal int LongMinutes = 5;
        internal double Elapsed { get; private set; }
        internal double PauseRemaining { get; private set; }
        internal DateTimeOffset? PauseDeadline { get; private set; }
        internal BreakKind CompletedKind { get; private set; }
        internal int CompletedMinutes { get; private set; }
        internal double CompletionRemaining { get; private set; }
        internal double RestRemaining { get; private set; }
        internal double RestLength { get; private set; }
        internal int LongStarts { get; private set; }
        internal bool Paused { get { return PauseRemaining > 0; } }
        internal bool PausedManually { get { return double.IsPositiveInfinity(PauseRemaining); } }
        internal bool Locked;
        internal bool Sleeping;

        private double nextShort = 20 * 60;
        private double longDue = Round;
        private bool longDeferred;
        private BreakKind? active;

        internal double UntilShort { get { return nextShort - Elapsed; } }
        internal double UntilLong { get { return Math.Max(0, longDue - Elapsed); } }
        internal bool NextIsLong { get { return UntilLong <= UntilShort; } }
        internal double UntilNext { get { return Math.Max(0, Math.Min(UntilShort, UntilLong)); } }

        internal Notice Current
        {
            get
            {
                if (Locked || Sleeping || Paused) return Notice.None;
                if (active.HasValue) return active.Value == BreakKind.Short ? Notice.Short : Notice.Long;
                if (longDeferred) return Notice.SnoozedLong;
                if (UntilLong <= 60) return Notice.Warning;
                return CompletionRemaining > 0 ? Notice.Complete : Notice.None;
            }
        }

        internal void Advance(double seconds)
        {
            Advance(seconds, DateTimeOffset.Now);
        }

        internal void Advance(double seconds, DateTimeOffset now, double? longSeconds = null)
        {
            if (PausedManually) return;
            if (PauseDeadline.HasValue)
            {
                double until = (PauseDeadline.Value - now).TotalSeconds;
                PauseRemaining = Math.Max(0, until);
                if (until > 0) return;
                PauseDeadline = null;
                seconds = Math.Min(seconds, -until);
            }
            else if (Paused)
            {
                double step = Math.Min(seconds, PauseRemaining);
                PauseRemaining -= step;
                seconds -= step;
            }
            // A long break already in progress counts time away, including sleep.
            if (active == BreakKind.Long)
            {
                double step = Math.Min(longSeconds ?? seconds, RestRemaining);
                RestRemaining -= step;
                if (RestRemaining > 0) return;
                seconds = Math.Max(0, seconds - step);
                End(true);
            }
            // Keep any completion ready to show when the desktop is available again.
            if (Locked || Sleeping) return;
            while (seconds > 0)
            {
                if (active.HasValue)
                {
                    double step = Math.Min(seconds, RestRemaining);
                    RestRemaining -= step;
                    seconds -= step;
                    if (RestRemaining <= 0) End(true);
                    continue;
                }
                double work = Math.Min(seconds, UntilNext);
                Elapsed += work;
                seconds -= work;
                CompletionRemaining = Math.Max(0, CompletionRemaining - work);
                if (UntilLong < 0.00001) Start(BreakKind.Long);
                else if (UntilShort < 0.00001) Start(BreakKind.Short);
            }
        }

        internal void Start(BreakKind kind)
        {
            if (Locked || Sleeping || Paused || active == BreakKind.Long) return;
            if (kind == BreakKind.Short)
            {
                if (active.HasValue) return;
                while (Elapsed + 0.00001 >= nextShort) nextShort = nextShort == 1200 ? 2400 : double.PositiveInfinity;
            }
            else
            {
                longDeferred = false;
                LongStarts++;
            }
            CompletionRemaining = 0;
            active = kind;
            RestLength = kind == BreakKind.Short ? ShortLength : LongMinutes * 60;
            RestRemaining = RestLength;
        }

        internal void SnoozeLong()
        {
            if (active != BreakKind.Long && Current != Notice.Warning) return;
            longDue = Elapsed + 300;
            longDeferred = true;
            active = null;
            RestRemaining = 0;
            CompletionRemaining = 0;
        }

        internal void Skip() { if (active.HasValue) End(false); }
        internal void Pause(double seconds = PauseLength)
        {
            PauseDeadline = null;
            PauseRemaining = seconds;
            CompletionRemaining = 0;
        }

        internal void PauseUntil(DateTimeOffset deadline, DateTimeOffset now)
        {
            Pause(Math.Max(0, (deadline - now).TotalSeconds));
            if (Paused) PauseDeadline = deadline;
        }

        internal void Resume() { Pause(0); }
        internal void DismissCompletion() { CompletionRemaining = 0; }

        private void End(bool completed)
        {
            CompletedKind = active.Value;
            CompletedMinutes = (int)RestLength / 60;
            CompletionRemaining = completed ? (CompletedKind == BreakKind.Short ? ShortCompletionLength : LongCompletionLength) : 0;
            RestRemaining = 0;
            active = null;
            if (CompletedKind != BreakKind.Long) return;
            Elapsed = 0;
            nextShort = 1200;
            longDue = Round;
            longDeferred = false;
        }
    }
}
