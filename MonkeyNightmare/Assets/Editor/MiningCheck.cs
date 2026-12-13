using System;
using System.Collections;
using UnityEngine;

namespace Mines
{
    // The caller provides an isolated fresh profile with Game.Update suspended.
    // Only poses and buttons are injected. The production sweeps, linecasts, drop
    // bodies, cooldowns, recovery accounting, XP grants and sales all run normally.
    public static class MiningCheck
    {
        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Mining check failed. " + detail);
        }

        public static IEnumerator Check(Game g)
        {
            Require(g.p.money == 0 && g.p.level == 1 && g.p.Count == 0 && g.p.pick == 0,
                "Run with a fresh test profile.");
            Require(!g.ui.Blocking, "Close the menu before running this check.");
            var left = g.rig.left;
            var right = g.rig.right;
            var mining = g.mining;
            var savedDesktop = g.rig.Desktop;
            var desktop = typeof(Rig).GetProperty(nameof(Rig.Desktop));
            try
            {
                // Suppress the editor mouse shortcut so the genuine VR swing path runs.
                desktop.SetValue(g.rig, false);
                mining.Reset();
                foreach (var hand in g.rig.hands)
                {
                    hand.tracked = true;
                    hand.primaryDown = hand.grip = hand.gripDown = hand.gripUp = hand.triggerDown = false;
                }
                int index = g.world.deposits.FindIndex(d => d.ore == 0 && g.world.At(d.pos).safe);
                Require(index >= 0, "No starter seam.");
                var foot = g.world.deposits[index].pos;
                g.rig.Teleport(foot - Vector3.forward);
                Physics.SyncTransforms();
                var start = foot + new Vector3(0,1,-.65f);
                right.palm.SetPositionAndRotation(start, Quaternion.identity);
                mining.Equip();
                Require(right.busy && mining.HeldPick, "Wooden pick failed to equip.");
                for (int strike = 0; strike < 2; ++strike)
                {
                    right.palm.position = start;
                    mining.Tick();
                    float ready = Time.time + .32f;
                    while (Time.time < ready) yield return null;
                    for (int step = 1; step <= 7; ++step)
                    {
                        right.palm.position = start - Vector3.up * (.1f * step);
                        mining.Tick();
                        if (g.p.pending[0] != 0) break;
                        yield return null;
                    }
                    Require(g.p.pending[0] == strike, "Expected exactly two wooden-pick swings per stone.");
                }
                Require(g.p.xp == Catalog.OreXP[0], "Breaking a stone should award ore XP.");
                var loose = GameObject.Find("Stone sample");
                Require(loose != null, "No physical sample appeared.");
                left.palm.position = loose.transform.position;
                left.grip = left.gripDown = true;
                mining.Tick();
                Require(mining.HeldGem(0) == loose.transform, "Grip did not grab the sample.");
                left.gripDown = false;
                left.palm.position = g.rig.Backpack;
                mining.Tick();
                left.grip = false;
                Require(g.p.pending[0] == 0 && g.p.ores[0] == 1 && !left.busy,
                    "Backpack transfer lost or duplicated ore.");
                left.palm.position = g.world.chute + Vector3.up;
                Require(mining.Withdraw(0), "Withdrawing a sample failed.");
                float placeAt = Time.time + .22f;
                while (Time.time < placeAt) yield return null;
                mining.Tick();
                Require(g.p.Count == 0 && g.p.money == Catalog.Price[0] && !left.busy,
                    "The physical hopper did not clear the reservation and pay out.");
                right.grip = right.gripDown = true;
                mining.Tick();
                right.grip = right.gripDown = false;
                right.gripUp = true;
                mining.Tick();
                right.gripUp = false;
                Require(!right.busy && !mining.HeldPick, "Grip release failed to drop the pick.");

                mining.Spawn(1);
                mining.Reset();
                Require(g.p.pending[1] == 1, "Unclaimed coal disappeared across a reset.");
                var locker = GameObject.Find("Recovery locker");
                Require(locker != null, "No recovery locker.");
                left.palm.position = locker.transform.TransformPoint(0,.88f,-.24f);
                left.grip = left.gripDown = true;
                mining.Tick();
                left.grip = left.gripDown = false;
                Require(g.p.pending[1] == 0 && g.p.ores[1] == 1, "Locker recovery failed.");
                mining.SellAll();
                Require(g.p.Count == 0 && g.p.money == Catalog.Price[0] + Catalog.Price[1] && g.p.Valid(),
                    "Sell All or profile accounting failed.");
            }
            finally
            {
                desktop.SetValue(g.rig, savedDesktop);
                mining.Reset();
                g.rig.Teleport(g.world.rooms[0].spawn);
            }
        }
    }
}
