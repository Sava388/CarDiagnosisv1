using System;
using System.Collections.Generic;
using UnityEngine;

namespace Diagnoz
{
    // Mark II: словарь «имя узла модели → Transform». Заполняет Editor-скрипт Build MarkII Prefab по именам из FBX.
    // Заказы обращаются к деталям строковыми id (nodes[].parts, observations[].part, tireService.*).
    [DefaultExecutionOrder(-200), DisallowMultipleComponent]
    public sealed class CarPartRegistry : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public string name;
            public Transform part;
        }

        [SerializeField] private string modelName = "MarkII_X100";
        [SerializeField] private Entry[] entries = new Entry[0];
        private Dictionary<string, Transform> map;
        private readonly Dictionary<string, Renderer[]> renderers = new Dictionary<string, Renderer[]>();

        public static CarPartRegistry Active { get; private set; }
        public string ModelName => modelName;
        public int Count => entries != null ? entries.Length : 0;

        public void Configure(string model, IDictionary<string, Transform> parts)
        {
            modelName = model;
            var list = new List<Entry>();
            foreach (KeyValuePair<string, Transform> kv in parts) list.Add(new Entry { name = kv.Key, part = kv.Value });
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            entries = list.ToArray();
            map = null; renderers.Clear();
        }

        public IEnumerable<string> Names
        {
            get { if (entries != null) foreach (Entry e in entries) yield return e.name; }
        }

        public Transform Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (map == null)
            {
                map = new Dictionary<string, Transform>(StringComparer.Ordinal);
                if (entries != null)
                    foreach (Entry e in entries)
                        if (!string.IsNullOrEmpty(e.name) && e.part != null && !map.ContainsKey(e.name)) map.Add(e.name, e.part);
            }
            return map.TryGetValue(name, out Transform t) ? t : null;
        }

        public bool Has(string name) => Find(name) != null;

        // Мировые границы видимых мешей детали (для рамки на экране).
        public bool TryBounds(string name, out Bounds bounds)
        {
            bounds = default;
            Transform t = Find(name);
            if (t == null) return false;
            if (!renderers.TryGetValue(name, out Renderer[] list)) { list = t.GetComponentsInChildren<Renderer>(true); renderers[name] = list; }
            bool any = false;
            foreach (Renderer r in list)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        private void OnEnable() { Active = this; }
        private void OnDisable() { if (Active == this) Active = null; }
    }
}
