using System;
using System.Collections.Generic;
using UnityEngine;

namespace Conquerror.Interaction
{
    public class KeyRing : MonoBehaviour
    {
        readonly HashSet<string> keys = new HashSet<string>();

        public event Action<string> KeyAdded;
        public event Action<string> KeyRemoved;

        public IReadOnlyCollection<string> Keys => keys;

        public bool Has(string id)
        {
            return !string.IsNullOrEmpty(id) && keys.Contains(id);
        }

        public bool Add(string id)
        {
            if (string.IsNullOrEmpty(id) || !keys.Add(id)) return false;
            KeyAdded?.Invoke(id);
            return true;
        }

        public bool Remove(string id)
        {
            if (string.IsNullOrEmpty(id) || !keys.Remove(id)) return false;
            KeyRemoved?.Invoke(id);
            return true;
        }

        public void GiveKey(string id)
        {
            Add(id);
        }

        public void Clear()
        {
            if (keys.Count == 0) return;
            var removed = new List<string>(keys);
            keys.Clear();
            for (int i = 0; i < removed.Count; i++)
            {
                KeyRemoved?.Invoke(removed[i]);
            }
        }
    }
}
