using System;

namespace Lithium.Optimizations
{
    internal abstract class Optimization
    {
        private string failure;

        public abstract string Id { get; }
        public abstract string Name { get; }
        public abstract string Description { get; }

        public abstract string Evidence { get; }

        public bool IsActive { get; private set; }

        // shown under the switch, can be null
        public string Note { get; private set; }

        // null = good to go
        protected abstract string FindBlocker();

        protected abstract void Apply();
        protected abstract void Revert();

        // ~1/s while active
        protected virtual void Maintain() { }

        // user turned it off
        protected virtual void Reset() { }

        protected virtual string ActiveNote => null;

        public void Sync(bool wanted)
        {
            if (!wanted)
            {
                failure = null;
                Note = null;
                Stop();
                Reset();
                return;
            }

            if (failure != null)
                return;

            try
            {
                if (IsActive)
                    Maintain();

                string blocker = FindBlocker();
                if (blocker != null)
                {
                    Stop();
                    Note = blocker;
                    return;
                }

                if (!IsActive)
                {
                    // set first so a half finished Apply still gets reverted
                    IsActive = true;
                    Apply();
                    Plugin.Log.LogInfo($"{Name}: on");
                }

                Note = ActiveNote;
            }
            catch (Exception e)
            {
                failure = e.Message;
                Note = "Stopped after an error: " + e.Message;
                Plugin.Log.LogError($"{Name} failed and was switched off for this session. {e}");
                Stop();
            }
        }

        private void Stop()
        {
            if (!IsActive)
                return;

            IsActive = false;
            try
            {
                Revert();
                Plugin.Log.LogInfo($"{Name}: off");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"{Name} could not be fully undone. Restart the game to reset it. {e}");
            }
        }
    }
}
