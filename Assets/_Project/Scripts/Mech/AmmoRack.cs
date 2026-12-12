using UnityEngine;

namespace IronLiturgy.Mech
{
    /// <summary>
    /// The ammo rack beside the seat: four slots, five boxes. Four boxes start in the rack, full;
    /// the fifth is in reserve. A box whose slot it left for good (kicked out empty) leaves that
    /// slot free; a resupply pad calls <see cref="Deliver"/> to put a reserve box back into it.
    /// </summary>
    public class AmmoRack : MonoBehaviour
    {
        [SerializeField] AmmoBox[] boxes = new AmmoBox[5];
        [SerializeField] Transform[] slots = new Transform[4];
        [Tooltip("Rounds in a full box (the chain length): 12, or 4 in the Reload Drill.")]
        [SerializeField] int capacity = 12;
        [SerializeField] CockpitVolume cockpit;
        [SerializeField] MechHaptics haptics;
        [SerializeField] AudioSource sfx;
        [Tooltip("A chute, not a rack (cockpit move plan design 10a): Slot_0 is the mouth and the slots run up the " +
                 "chute; cans at home always fill the lowest slots, so taking the mouth can drops the rest down.")]
        [SerializeField] bool stacked;

        AudioClip _clank;
        bool _ready;

        public int Capacity => capacity;

        /// <summary>Free rack slots that a box in reserve (kicked out and faded) could fill.</summary>
        public int Missing
        {
            get
            {
                Init();
                int free = 0;
                for (int s = 0; s < slots.Length; s++)
                {
                    if (OwnerOf(slots[s]) == null)
                    {
                        free++;
                    }
                }

                int reserve = 0;
                for (int b = 0; b < boxes.Length; b++)
                {
                    if (boxes[b] != null && boxes[b].Item.IsGone)
                    {
                        reserve++;
                    }
                }

                return Mathf.Min(free, reserve);
            }
        }

        /// <summary>Rack slots with no box calling them home (a mounted box keeps its slot until kicked out).</summary>
        public int FreeSlots
        {
            get
            {
                Init();
                int free = 0;
                for (int s = 0; s < slots.Length; s++)
                {
                    if (OwnerOf(slots[s]) == null)
                    {
                        free++;
                    }
                }

                return free;
            }
        }

        /// <summary>Every slot has its box (the pad lamp's green). Boxes still fading do not count as delivered.</summary>
        public bool Full => FreeSlots == 0;

        void Awake() => Init();

        void Update()
        {
            if (stacked) Settle();
        }

        /// <summary>
        /// A chute's cans drop down: those at home fill the lowest slots in their order, and each can that is
        /// away (held, loose, seated in the feed) takes a slot above them as its home, so a can taken out goes
        /// back in at the top. Does nothing for a rack.
        /// </summary>
        public void Settle()
        {
            if (!stacked) return;
            Init();
            var home = new AmmoBox[slots.Length];
            var away = new AmmoBox[slots.Length];
            int nHome = 0, nAway = 0;
            for (int s = 0; s < slots.Length; s++)
            {
                AmmoBox box = OwnerOf(slots[s]);
                if (box == null) continue;
                if (AtHome(box)) home[nHome++] = box;
                else away[nAway++] = box;
            }

            int next = 0;
            bool dropped = false;
            for (int i = 0; i < nHome; i++, next++)
            {
                if (home[i].Item.Home == slots[next]) continue;
                home[i].Item.SetHome(slots[next], cockpit);
                home[i].Item.GoHome();
                dropped = true;
            }

            for (int i = 0; i < nAway; i++, next++)
            {
                away[i].Item.SetHome(slots[next], cockpit);
            }

            if (dropped && sfx != null && Application.isPlaying)
            {
                sfx.PlayOneShot(_clank);
            }
        }

        static bool AtHome(AmmoBox box) =>
            box.transform.parent == box.Item.Home && !box.Item.IsLoose && !box.Item.Grab.isSelected;

        public void Init()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 1f;
                sfx.minDistance = 1f;
            }

            _clank = MechSounds.BoxClank();
            ResetRack();
        }

        /// <summary>Sets the chain length and resets the rack. Plan 4 hook.</summary>
        public void SetCapacity(int rounds)
        {
            capacity = Mathf.Max(1, rounds);
            if (!_ready)
            {
                Init();   // Init resets the rack
                return;
            }

            ResetRack();
        }

        /// <summary>Four boxes home and full, one in reserve. Plan 4 hook.</summary>
        public void ResetRack()
        {
            for (int b = 0; b < boxes.Length; b++)
            {
                AmmoBox box = boxes[b];
                if (box == null)
                {
                    continue;
                }

                box.Item.Init();
                box.Rounds = capacity;
                if (b < slots.Length)
                {
                    box.Item.SetHome(slots[b], cockpit);
                    box.Item.GoHome();
                }
                else
                {
                    box.Item.SetHome(transform, cockpit);
                    box.Item.Stash();
                }
            }
        }

        /// <summary>
        /// Puts one reserve box, full, into the first free slot, with a clank and a pulse in both
        /// hands. False if nothing is missing.
        /// </summary>
        public bool Deliver()
        {
            Init();
            if (Missing <= 0)
            {
                return false;
            }

            Transform slot = null;
            for (int s = 0; s < slots.Length && slot == null; s++)
            {
                if (OwnerOf(slots[s]) == null)
                {
                    slot = slots[s];
                }
            }

            AmmoBox box = null;
            for (int b = 0; b < boxes.Length && box == null; b++)
            {
                if (boxes[b] != null && boxes[b].Item.IsGone)
                {
                    box = boxes[b];
                }
            }

            box.Rounds = capacity;
            box.Item.SetHome(slot, cockpit);
            box.Item.GoHome();
            if (sfx != null)
            {
                sfx.PlayOneShot(_clank);
            }

            if (haptics != null)
            {
                haptics.Pulse(Hand.Left, 0.4f, 0.08f);
                haptics.Pulse(Hand.Right, 0.4f, 0.08f);
            }

            return true;
        }

        /// <summary>A full box (all <see cref="Capacity"/> rounds) sitting in its slot, for <c>FeedMechanism.LoadReady</c>; null if none.</summary>
        public AmmoBox TakeFull()
        {
            Init();
            for (int s = 0; s < slots.Length; s++)
            {
                AmmoBox box = OwnerOf(slots[s]);
                if (box != null && box.Rounds >= capacity && box.transform.parent == slots[s] && !box.Item.IsLoose && !box.Item.Grab.isSelected)
                {
                    return box;
                }
            }

            return null;
        }

        // The box that calls this slot home and has not been thrown out.
        AmmoBox OwnerOf(Transform slot)
        {
            for (int b = 0; b < boxes.Length; b++)
            {
                AmmoBox box = boxes[b];
                if (box != null && box.Item.Home == slot && !box.Item.IsDiscarded)
                {
                    return box;
                }
            }

            return null;
        }
    }
}
