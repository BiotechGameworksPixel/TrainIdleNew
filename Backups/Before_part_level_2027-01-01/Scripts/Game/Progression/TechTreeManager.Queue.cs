using System;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>
    /// Projects waiting in line (GameBalance ▸ Research Queue). They are paid when they are put there and start by
    /// themselves when a slot is free; how long they take is decided then, with the know-how the player has by that time.
    /// </summary>
    public sealed partial class TechTreeManager
    {
        public int RunningResearch
        {
            get
            {
                int n = 0;
                foreach (ActiveResearch a in active) if (!a.waiting) n++;
                return n;
            }
        }

        /// <summary>All slots are busy, but there is room in the line.</summary>
        public bool CanQueueResearch =>
            FreeResearchSlots <= 0 && balance != null && active.Count - RunningResearch < Math.Max(0, balance.researchQueue);

        private void StartWaiting()
        {
            int free = ResearchSlotCount - RunningResearch;
            for (int i = 0; i < active.Count && free > 0; i++)
            {
                ActiveResearch a = active[i];
                if (!a.waiting) continue;
                float seconds;
                string title;
                if (a.isUpgrade && TryFindUpgrade(a.id, out _, out _, out TechUpgrade up)) { seconds = GetUpgradeResearchSeconds(up); title = up.displayName; }
                else if (!a.isUpgrade && TryFindSlot(a.id, out _, out TechSlot slot)) { seconds = GetSlotResearchSeconds(slot); title = slot.Title; }
                else continue;
                a.waiting = false;
                a.total = a.remaining = seconds;
                free--;
                EventBus.Publish(new ResearchChanged(a.id, false, title));
            }
        }
    }
}
