namespace CnoEvil.Core
{
    /// <summary>
    /// Why a seeker has no return from its target (debug log only, no effect on guidance).
    /// </summary>
    public enum SeekerLoss
    {
        None,
        Unknown,
        TargetGone,
        SeekerOff,
        PathBlocked,
        SeekerAngle,
        ReacquireRange,
        Notch,
        MemoryCoast,
        LowSnr,
        IlluminatorOff,
        IlluminatorNoTrack,
        IlluminatorOnDecoy,
        SamGuidanceRule,
        EmitterOff,
        EmitterDestroyed,
        EmitterBlocked,
        OutsideSearchBasket
    }

    /// <summary>
    /// Return state of one missile for the log: a change is reported once, and only after the seeker had a return, so
    /// the midcourse and the search before the first lock give no lines.
    /// </summary>
    public struct SeekerReturnLog
    {
        public SeekerLoss Current;
        private SeekerLoss _logged;
        private bool _hadReturn;

        public void Report(SeekerLoss loss)
        {
            Current = loss;
            if (loss == SeekerLoss.None) _hadReturn = true;
        }

        /// <summary>True when the state changed since the last call that returned true.</summary>
        public bool TakeChange()
        {
            if (!_hadReturn || Current == _logged) return false;
            _logged = Current;
            return true;
        }

        public static string Text(SeekerLoss loss)
        {
            switch (loss)
            {
                case SeekerLoss.None: return "return";
                case SeekerLoss.TargetGone: return "target destroyed or gone";
                case SeekerLoss.SeekerOff: return "seeker off (outside the activation range)";
                case SeekerLoss.PathBlocked: return "path blocked (terrain, horizon or ship)";
                case SeekerLoss.SeekerAngle: return "target outside the seeker angle";
                case SeekerLoss.ReacquireRange: return "inside minReacquireRange without a return";
                case SeekerLoss.Notch: return "Doppler notch";
                case SeekerLoss.MemoryCoast: return "Doppler notch, memory coast";
                case SeekerLoss.LowSnr: return "SNR below the threshold";
                case SeekerLoss.IlluminatorOff: return "illuminator off or destroyed";
                case SeekerLoss.IlluminatorNoTrack: return "illuminator lost its track";
                case SeekerLoss.IlluminatorOnDecoy: return "illuminator on a decoy";
                case SeekerLoss.SamGuidanceRule: return "guidance rule of the SAM pack";
                case SeekerLoss.EmitterOff: return "radar stopped";
                case SeekerLoss.EmitterDestroyed: return "radar destroyed";
                case SeekerLoss.EmitterBlocked: return "radar emits, path blocked or outside the seeker angle";
                case SeekerLoss.OutsideSearchBasket: return "target outside the search radius of the datum";
                default: return "not known (vanilla check)";
            }
        }
    }
}
