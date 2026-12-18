using System.Collections.Generic;
using UnityEngine;

namespace WormArena.Utilities
{
    /// <summary>Minimal component pool to avoid per-frame allocations (segments, food, particles).</summary>
    public class ObjectPool<T> where T : Component
    {
        readonly Stack<T> free = new Stack<T>(); readonly System.Func<T> create; readonly Transform root;
        public ObjectPool(System.Func<T> create, Transform root) { this.create = create; this.root = root; }
        public T Get() { T t = free.Count > 0 ? free.Pop() : create(); t.gameObject.SetActive(true); return t; }
        public void Release(T t) { t.gameObject.SetActive(false); t.transform.SetParent(root, false); free.Push(t); }
    }
}
