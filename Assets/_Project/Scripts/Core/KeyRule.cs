namespace IronLiturgy.Core
{
    public enum KeyState
    {
        Out,
        Seated,
        On,
    }

    /// <summary>
    /// K7 key and keyhole (control kit Task 7): a key goes in (Seated, which is OFF), turns to ON and
    /// back, and comes out only at OFF. Each call returns true when it changed the state.
    /// </summary>
    public sealed class KeyRule
    {
        public KeyState State { get; private set; } = KeyState.Out;

        /// <summary>The key goes into the keyhole (at OFF).</summary>
        public bool Seat()
        {
            if (State != KeyState.Out) return false;
            State = KeyState.Seated;
            return true;
        }

        /// <summary>The seated key turns to ON or back to OFF; with no key in, nothing turns.</summary>
        public bool Turn(bool on)
        {
            if (State == KeyState.Out) return false;
            KeyState next = on ? KeyState.On : KeyState.Seated;
            if (next == State) return false;
            State = next;
            return true;
        }

        /// <summary>The key comes out: only at OFF; while ON it's locked in.</summary>
        public bool TryRemove()
        {
            if (State != KeyState.Seated) return false;
            State = KeyState.Out;
            return true;
        }
    }
}
