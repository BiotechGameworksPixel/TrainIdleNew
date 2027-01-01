using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Single entry point to look up any definition by its stable id.
    /// Filled by the editor tool "TrainIdle/Definitions/Rebuild Database".
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Definition Database", fileName = "DefinitionDatabase")]
    public class DefinitionDatabase : ScriptableObject
    {
        [SerializeField] private List<GameDefinition> definitions = new List<GameDefinition>();

        private Dictionary<string, GameDefinition> lookup;

        public IReadOnlyList<GameDefinition> Definitions => definitions;

        /// <summary>Replaces the contents (used by the editor tool and tests).</summary>
        public void SetDefinitions(IEnumerable<GameDefinition> newDefinitions)
        {
            definitions = new List<GameDefinition>(newDefinitions);
            lookup = null;
        }

        public bool TryGet<T>(string id, out T definition) where T : GameDefinition
        {
            EnsureLookup();
            if (id != null && lookup.TryGetValue(id, out GameDefinition found) && found is T typed)
            {
                definition = typed;
                return true;
            }

            definition = null;
            return false;
        }

        public T Get<T>(string id) where T : GameDefinition
        {
            if (TryGet(id, out T definition)) return definition;
            throw new KeyNotFoundException($"No {typeof(T).Name} with id '{id}' in the definition database.");
        }

        public IEnumerable<T> All<T>() where T : GameDefinition
        {
            foreach (GameDefinition d in definitions)
                if (d is T typed) yield return typed;
        }

        /// <summary>Reports null entries, empty ids and duplicate ids.</summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            HashSet<string> seen = new HashSet<string>();

            for (int i = 0; i < definitions.Count; i++)
            {
                GameDefinition d = definitions[i];
                if (d == null) { errors.Add($"Entry {i} is null."); continue; }
                if (string.IsNullOrWhiteSpace(d.Id)) { errors.Add($"'{d.name}' has an empty id."); continue; }
                if (!seen.Add(d.Id)) errors.Add($"Duplicate id '{d.Id}' ('{d.name}').");
            }

            // Tech trees: per-tree checks plus slot / upgrade ids unique across all trees (saves key on them).
            HashSet<string> slotIds = new HashSet<string>();
            HashSet<string> upgradeIds = new HashSet<string>();
            foreach (GameDefinition d in definitions)
            {
                if (!(d is TechTreeDef tree)) continue;
                errors.AddRange(tree.Validate());
                HashSet<string> ownSlots = new HashSet<string>();
                HashSet<string> ownUpgrades = new HashSet<string>();
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null || string.IsNullOrEmpty(s.id)) continue;
                    if (ownSlots.Add(s.id) && !slotIds.Add(s.id))
                        errors.Add($"Tech slot id '{s.id}' is used in more than one tree.");
                    foreach (TechUpgrade u in s.upgrades)
                        if (u != null && !string.IsNullOrEmpty(u.id) && ownUpgrades.Add(u.id) && !upgradeIds.Add(u.id))
                            errors.Add($"Tech upgrade id '{u.id}' is used in more than one tree.");
                }
            }

            // Cross-tab references: era gates and SlotResearched requirements may point at another tab's slot.
            foreach (GameDefinition d in definitions)
            {
                if (!(d is TechTreeDef tree)) continue;
                foreach (TechEra e in tree.Eras)
                    if (e != null && !string.IsNullOrEmpty(e.gateSlotId) && !slotIds.Contains(e.gateSlotId))
                        errors.Add($"Tech tree '{tree.Id}': era '{e.id}' gate '{e.gateSlotId}' is not a slot in any tree.");
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null) continue;
                    foreach (TechRequirement r in s.requirements)
                        if (r != null && r.type == TechRequirementType.SlotResearched && !slotIds.Contains(r.text))
                            errors.Add($"Slot '{s.id}' requires unknown slot '{r.text}'.");
                    foreach (string o in s.obsoletes)
                        if (!string.IsNullOrEmpty(o) && !slotIds.Contains(o))
                            errors.Add($"Slot '{s.id}' obsoletes unknown slot '{o}'.");
                }
            }

            return errors;
        }

        private void OnEnable() => lookup = null;

        private void EnsureLookup()
        {
            if (lookup != null) return;

            lookup = new Dictionary<string, GameDefinition>();
            foreach (GameDefinition d in definitions)
            {
                if (d == null || string.IsNullOrEmpty(d.Id)) continue;
                if (!lookup.ContainsKey(d.Id)) lookup.Add(d.Id, d); // first wins; Validate() reports duplicates
            }
        }
    }
}
