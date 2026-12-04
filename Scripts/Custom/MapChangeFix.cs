using System.Collections.Generic;
using UnityEngine;
using Teal;

/*
 * MapChangeFix - prevents the "server stuck on one map, joining players get
 * the wrong map and are kicked (BadAuth 13)" bug.
 *
 * Root cause (game 0.8.71.A, GamesCycle):
 *   - When a player finishes loading, GamesCycle publishes Level_Loaded while a
 *     private "players still loading" counter is incremented.
 *   - Its handler runs the SyncWhenTheyLoaded coroutine, which loops over
 *     NetworkObject.objs and calls objs.Remove() INSIDE the foreach when it
 *     finds a destroyed object (typically a pickup destroyed in the same tick,
 *     e.g. MedkitDrop / GrenadesPack). That throws "Collection was modified".
 *   - The exception unwinds past the counter decrement, so the counter stays
 *     at 1 forever and every later map load is refused
 *     ("Can't load map when still loading and waiting for all to join... 1 False").
 *   - Master_LoadGame has already set GamesCycle.game to the voted map, so new
 *     clients are told to load that map while the server is still on the old one.
 *
 * Fix:
 *   1. Prevention: a Level_Loaded listener registered FIRST (before GamesCycle's)
 *      removes stale/destroyed entries from NetworkObject.objs, so the game's
 *      loop never hits the Remove-during-foreach. Also swept every FixedUpdate.
 *   2. Safety net: if the server is ever stuck anyway (announced map !=
 *      loaded map for StuckSecs), point GamesCycle.game back at the map that is
 *      really loaded so players can join, and log "[MapChangeFix] STUCK" so an
 *      external watchdog can restart the server (a script cannot reset the
 *      private counter; reflection is blocked by script security).
 *
 * Enable by adding  "MapChangeFix": {}  to the Rules of a modifier (e.g. BotsX.json).
 */

[DisallowMultipleComponent]
public class MapChangeFix : MonoBehaviour {
    public float StuckSecs = 30.0f;

    readonly List<ushort> stale = new List<ushort>();
    float mismatchSince = -1f;

    void Awake () {
        Eventor.AddListenerAsFirst(Events.Level_Loaded, OnLevelLoaded);
    }

    void OnDestroy () {
        Eventor.RemoveListener(Events.Level_Loaded, OnLevelLoaded);
    }

    void OnLevelLoaded (IGameEvent ev) {
        if (!Net.IsServer) return;
        PurgeStale("Level_Loaded");
    }

    void FixedUpdate () {
        if (!Net.IsServer) return;
        PurgeStale(null);
    }

    void Update () {
        if (!Net.IsServer) return;
        CheckStuck();
    }

    void PurgeStale (string reason) {
        stale.Clear();
        foreach (KeyValuePair<ushort, NetworkObject> kv in NetworkObject.objs) {
            // Unity's overloaded == treats destroyed objects as null
            if (kv.Value == null || kv.Value.gameObject == null) stale.Add(kv.Key);
        }
        if (stale.Count == 0) return;
        for (int i = 0; i < stale.Count; i++) NetworkObject.objs.Remove(stale[i]);
        if (reason != null)
            Debug.Log("[MapChangeFix] Purged " + stale.Count + " stale network object(s) before " + reason);
    }

    void CheckStuck () {
        GamesCycle gc = GamesCycle.instance;
        if (gc == null || gc.game == null || string.IsNullOrEmpty(gc.game.level)
            || Map.Get == null || GamesCycle.ChangingLevel) {
            mismatchSince = -1f;
            return;
        }

        string loaded = Map.GetLevelName();
        string announced = Map.GetLevelName(gc.game.level);
        if (string.IsNullOrEmpty(loaded) || string.IsNullOrEmpty(announced)
            || loaded.ToLower() == announced.ToLower()) {
            mismatchSince = -1f;
            return;
        }

        if (mismatchSince < 0f) { mismatchSince = Time.unscaledTime; return; }
        if (Time.unscaledTime - mismatchSince < StuckSecs) return;

        GameServer gs = MonoSingleton<GameServer>.Get;
        if (gs == null || string.IsNullOrEmpty(gs.level)) return;
        Debug.LogError("[MapChangeFix] STUCK: announced '" + gc.game.level + "' but loaded '" + loaded
            + "'. Re-pointing GamesCycle.game to the loaded map so players can join. Map changes stay blocked until restart.");
        GamesCycle.Game actual = new GamesCycle.Game();
        actual.level = gs.level;
        actual.rules = gs.rules;
        actual.modifiers = gs.modifiers != null ? new List<string>(gs.modifiers) : new List<string>();
        actual.condition = "";
        gc.game = actual;
        mismatchSince = -1f;
    }
}
