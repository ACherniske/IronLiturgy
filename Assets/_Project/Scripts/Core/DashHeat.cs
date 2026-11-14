namespace IronLiturgy.Core
{
    /// <summary>
    /// Dash heat meter. TEMPORARY STUB for Plan 1 Task 2: every dash is allowed and heat
    /// never changes. Task 3 replaces this with the real meter (cost per dash, cooling,
    /// coolant purge with cooldown) behind the same members.
    /// </summary>
    public sealed class DashHeat
    {
        /// <summary>Ask to start a dash. The stub always allows it.</summary>
        public bool TryStartDash()
        {
            return true;
        }

        /// <summary>Advance time. The stub does nothing.</summary>
        /// <param name="dt">Seconds elapsed.</param>
        /// <param name="dashing">Whether a dash is in progress (heat doesn't cool while dashing).</param>
        public void Tick(float dt, bool dashing)
        {
        }
    }
}
