using System;

namespace SuperHotKey
{
    internal enum BreakState { Off, Waiting, Warning, Break }

    internal enum BreakEvent { None, ShowWarning, CloseWarning, StartBreak, EndBreak }

    // The eye-break schedule, without any windows (tested). Every few minutes a break; a warning
    // a few seconds before. Time away from the PC (no input for 5 minutes, locked, asleep)
    // counts as a rest: the count starts over on return. Times are milliseconds.
    internal sealed class EyeBreakSchedule
    {
        public const int AwaySeconds = 300;
        public const long PostponeMs = 5 * 60 * 1000;

        public bool Enabled;
        public int EveryMinutes = 20;
        public int LengthSeconds = 20;
        public int WarnSeconds = 10;

        public BreakState State = BreakState.Off;
        public long NextAt;   // when the next break starts
        public long EndsAt;   // when the current break ends
        public bool Away;

        // Starts the count again: the next break a full interval from now.
        public BreakEvent Reschedule(long now)
        {
            if (State == BreakState.Break) return BreakEvent.None; // the break in progress finishes first
            bool hadWarning = State == BreakState.Warning;
            if (Enabled)
            {
                State = BreakState.Waiting;
                NextAt = now + EveryMinutes * 60000L;
            }
            else
            {
                State = BreakState.Off;
                NextAt = 0;
            }
            return hadWarning ? BreakEvent.CloseWarning : BreakEvent.None;
        }

        // Called about once a second. idleSeconds: time since the last keyboard/mouse input.
        public BreakEvent Tick(long now, int idleSeconds, bool locked)
        {
            if (State == BreakState.Break)
                return now >= EndsAt ? EndNow(now) : BreakEvent.None;
            if (!Enabled)
                return State != BreakState.Off ? Reschedule(now) : BreakEvent.None;
            if (State == BreakState.Off)
                return Reschedule(now);

            if (locked || idleSeconds >= AwaySeconds)
            {
                if (Away) return BreakEvent.None;
                Away = true;
                bool hadWarning = State == BreakState.Warning;
                State = BreakState.Waiting;
                return hadWarning ? BreakEvent.CloseWarning : BreakEvent.None;
            }
            if (Away)
            {
                Away = false; // back from a rest: a full interval from now
                return Reschedule(now);
            }
            if (now >= NextAt) return StartNow(now);
            if (State == BreakState.Waiting && WarnSeconds > 0 && now >= NextAt - WarnSeconds * 1000L)
            {
                State = BreakState.Warning;
                return BreakEvent.ShowWarning;
            }
            return BreakEvent.None;
        }

        public BreakEvent StartNow(long now)
        {
            if (State == BreakState.Break) return BreakEvent.None;
            State = BreakState.Break;
            EndsAt = now + LengthSeconds * 1000L;
            return BreakEvent.StartBreak;
        }

        // The break ends (time up, or Skip): the next one a full interval after this one.
        public BreakEvent EndNow(long now)
        {
            if (State != BreakState.Break) return BreakEvent.None;
            State = BreakState.Off;
            EndsAt = 0;
            Reschedule(now);
            return BreakEvent.EndBreak;
        }

        public BreakEvent Postpone(long now)
        {
            if (State != BreakState.Warning && State != BreakState.Waiting) return BreakEvent.None;
            bool hadWarning = State == BreakState.Warning;
            State = BreakState.Waiting;
            NextAt = Math.Max(NextAt, now) + PostponeMs;
            return hadWarning ? BreakEvent.CloseWarning : BreakEvent.None;
        }

        // The PC is going to sleep: that counts as away.
        public BreakEvent Suspended()
        {
            Away = true;
            if (State != BreakState.Warning) return BreakEvent.None;
            State = BreakState.Waiting;
            return BreakEvent.CloseWarning;
        }
    }
}
