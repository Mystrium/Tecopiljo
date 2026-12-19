using System.Collections.Generic;
using UnityEngine;
using System;

public class MainDispatcher : MonoBehaviour {
    static readonly Queue<Action> _actions = new Queue<Action>();
    static readonly List<Action> _batch = new List<Action>();
    static MainDispatcher _instance;

    void Awake() {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Update() {
        // Take actions out under the lock and run them outside of it, so network threads
        // are never blocked and one failing action does not drop the rest of the queue.
        lock (_actions) {
            while (_actions.Count > 0) _batch.Add(_actions.Dequeue());
        }

        for (int i = 0; i < _batch.Count; i++) {
            try { _batch[i].Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
        _batch.Clear();
    }

    public static void Enqueue(Action a) {
        lock (_actions) _actions.Enqueue(a);
    }
}