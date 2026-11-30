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

            // Tech trees: per-tree checks plus node ids unique across all trees (saves key on node id).
            HashSet<string> nodeIds = new HashSet<string>();
            foreach (GameDefinition d in definitions)
            {
                if (!(d is TechTreeDef tree)) continue;
                errors.AddRange(tree.Validate());
                HashSet<string> own = new HashSet<string>();
                foreach (TechNode n in tree.Nodes)
                    if (n != null && !string.IsNullOrEmpty(n.id) && own.Add(n.id) && !nodeIds.Add(n.id))
                        errors.Add($"Tech node id '{n.id}' is used in more than one tree.");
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
