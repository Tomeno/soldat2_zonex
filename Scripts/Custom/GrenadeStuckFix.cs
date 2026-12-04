using System.Collections.Generic;
using UnityEngine;
using Teal;

/*
 * GrenadeStuckFix - un-sticks players frozen in the grenade-throw state
 * (can't shoot / melee / switch / throw again, can only move, until death).
 *
 * Root cause (game 0.8.71.A, GostekGrenade):
 *   - The client runs the grenade steps Take -> Took -> Aim -> Throw on its own
 *     timers and sends RPC_StartTakeGrenade, then RPC_StartThrowGrenade.
 *   - The SERVER only spawns the grenade object in FixedUpdate, and only while it
 *     sees step == Take. RPC_StartThrowGrenade sets step = Throw unconditionally.
 *   - If both RPCs are processed in the same server frame (lag spike, packet loss
 *     + reliable resend, server hitch/GC pause), the server never sees Take, never
 *     spawns the grenade, and the client never receives one.
 *   - In Throw, RPC_ThrowGrenade is sent every tick but returns early when
 *     grenade == null, so step never returns to Nothing. IsThrowingGrenade() stays
 *     true, which blocks shooting, melee and weapon changes.
 *
 * Fix: on server and clients (scripts are sent to clients too), any GostekGrenade
 * that has been in a non-Nothing step with no grenade object for StuckSecs is
 * reset via its public NullGrenade() (which, with no grenade object, only sets
 * step = Nothing), and a reload paused by taking the grenade is resumed.
 * A normal throw never stays in that state longer than
 * takeGrenadeSecs + throwGrenadeSecs + one round trip (~0.5 s + ping).
 *
 * Enable by adding  "GrenadeStuckFix": {}  to the Rules of a modifier (e.g. BotsX.json).
 */

[DisallowMultipleComponent]
public class GrenadeStuckFix : MonoBehaviour {
    public float StuckSecs = 3.0f;
    public float CheckIntervalSecs = 0.25f;

    readonly Dictionary<GostekGrenade, float> since = new Dictionary<GostekGrenade, float>();
    readonly List<GostekGrenade> gone = new List<GostekGrenade>();
    float nextCheck;

    void Update () {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckIntervalSecs;

        GostekGrenade[] all = FindObjectsOfType<GostekGrenade>();
        for (int i = 0; i < all.Length; i++) {
            GostekGrenade g = all[i];
            bool suspicious = g.step != GostekGrenade.Step.Nothing && g.grenade == null;
            if (!suspicious) { since.Remove(g); continue; }

            float t;
            if (!since.TryGetValue(g, out t)) { since[g] = Time.unscaledTime; continue; }
            if (Time.unscaledTime - t < StuckSecs) continue;

            Debug.LogWarning("[GrenadeStuckFix] Reset stuck grenade state " + g.step + " on " + g.gameObject.name
                + (Net.IsServer ? " (server)" : " (client)"));
            g.NullGrenade();
            // NullGrenade only resumes a paused reload when a grenade object exists;
            // here there is none, so do it ourselves or the reload stays paused.
            GostekWeapon gw = g.GetComponent<GostekWeapon>();
            if (gw != null && gw.weapon != null) gw.weapon.ResumeReload();
            since.Remove(g);
        }

        // forget destroyed gosteks
        gone.Clear();
        foreach (KeyValuePair<GostekGrenade, float> kv in since)
            if (kv.Key == null) gone.Add(kv.Key);
        for (int i = 0; i < gone.Count; i++) since.Remove(gone[i]);
    }
}
