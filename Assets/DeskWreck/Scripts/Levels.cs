using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeskWreck
{
    public enum LevelType { OneShot, WreckIt, BinIt, Tinker }
    public enum GoalKind { Wreck, Bin, Lamp }

    public class LevelDef
    {
        public string name;
        public string objective;
        public LevelType type;
        public GoalKind goal;
        public float[] stars = { 0.4f, 0.7f, 0.95f };   // wreck thresholds for 1, 2, 3 stars
        public readonly List<KeyValuePair<ProjectileType, int>> ammo = new List<KeyValuePair<ProjectileType, int>>();
        public readonly List<KeyValuePair<PieceKind, int>> tinker = new List<KeyValuePair<PieceKind, int>>();
        public Action<LevelKit> build;

        public LevelDef Ammo(ProjectileType t, int n) { ammo.Add(new KeyValuePair<ProjectileType, int>(t, n)); return this; }

        public static string TypeName(LevelType t) =>
            t == LevelType.OneShot ? "One Shot" : t == LevelType.WreckIt ? "Wreck It" : t == LevelType.BinIt ? "Bin It" : "Tinker";

        public static string TypeIcon(LevelType t) =>
            t == LevelType.OneShot ? "type_oneshot" : t == LevelType.WreckIt ? "type_wreck" : t == LevelType.BinIt ? "type_bin" : "type_tinker";

        public static Color TypeColor(LevelType t) =>
            t == LevelType.OneShot ? Palette.Coral : t == LevelType.WreckIt ? Palette.Orange : t == LevelType.BinIt ? Palette.Teal : Palette.Purple;
    }

    /// <summary>
    /// The eight levels, grouped by type: Wreck It (1-3), Bin It (4-6), One Shot (7-8).
    /// Built only from pieces that behave reliably: cans, dominoes, block towers, glassware, books, a ramp and bins.
    /// Mat space: x right, z away from you, mat is 55 x 40 cm.
    /// </summary>
    public static class Levels
    {
        static List<LevelDef> all;

        public static List<LevelDef> All => all ?? (all = new List<LevelDef>
        {
            CanAlley(), GlassShop(), TowerTopple(),
            BinToss(), OverTheWall(), RollCall(),
            DominoDash(), OneShotWonder()
        });

        // ============================================================ WRECK IT

        static LevelDef CanAlley() => new LevelDef
        {
            name = "Can Alley",
            objective = "Knock down the can pyramids!",
            type = LevelType.WreckIt,
            goal = GoalKind.Wreck,
            stars = new[] { 0.3f, 0.6f, 0.85f },
            build = k =>
            {
                k.CanPyramid(new Vector3(-0.1f, 0f, 0.04f));
                k.CanPyramid(new Vector3(0.1f, 0f, 0.04f));
            }
        }.Ammo(ProjectileType.Paper, 3);

        static LevelDef GlassShop() => new LevelDef
        {
            name = "Glass Shop",
            objective = "Smash the glasses off their stands",
            type = LevelType.WreckIt,
            goal = GoalKind.Wreck,
            stars = new[] { 0.4f, 0.8f, 1f },
            build = k =>
            {
                float[] xs = { -0.18f, -0.09f, 0f, 0.09f, 0.18f };
                for (int i = 0; i < xs.Length; i++)
                {
                    var p = new Vector3(xs[i], 0f, 0.06f + (i % 2) * 0.05f);
                    k.Book(p, new Vector3(0.06f, 0.04f, 0.06f), Palette.Books[i % Palette.Books.Length]);
                    k.Glass(p + new Vector3(0f, 0.04f, 0f), 0.02f, 0.075f);
                }
            }
        }.Ammo(ProjectileType.Rubber, 4);

        static LevelDef TowerTopple() => new LevelDef
        {
            name = "Tower Topple",
            objective = "Use the heavy erasers to bring the tower down",
            type = LevelType.WreckIt,
            goal = GoalKind.Wreck,
            stars = new[] { 0.3f, 0.55f, 0.8f },
            build = k =>
            {
                k.BlockTower(new Vector3(0f, 0f, 0.04f), 7, 300f);
            }
        }.Ammo(ProjectileType.Eraser, 3);

        // ============================================================ BIN IT

        static LevelDef BinToss() => new LevelDef
        {
            name = "Bin Toss",
            objective = "Throw a paper ball into the bin",
            type = LevelType.BinIt,
            goal = GoalKind.Bin,
            build = k =>
            {
                k.Bin(new Vector3(0f, 0f, 0.06f), 0.08f, 0.07f, BinFilter.Projectile, Palette.Teal);
            }
        }.Ammo(ProjectileType.Paper, 5);

        static LevelDef OverTheWall() => new LevelDef
        {
            name = "Over the Wall",
            objective = "Lob a paper ball over the books into the bin",
            type = LevelType.BinIt,
            goal = GoalKind.Bin,
            build = k =>
            {
                // a row of books standing on end forms the wall
                for (int i = 0; i < 5; i++)
                    k.Book(new Vector3(-0.12f + i * 0.06f, 0f, -0.01f), new Vector3(0.056f, 0.13f, 0.03f), Palette.Books[i % Palette.Books.Length]);
                k.Bin(new Vector3(0f, 0f, 0.11f), 0.075f, 0.07f, BinFilter.Projectile, Palette.Coral);
            }
        }.Ammo(ProjectileType.Paper, 5);

        static LevelDef RollCall() => new LevelDef
        {
            name = "Roll Call",
            objective = "Knock the can off the book so it rolls down into the bin",
            type = LevelType.BinIt,
            goal = GoalKind.Bin,
            build = k =>
            {
                const float topY = 0.10f;
                k.Book(new Vector3(0f, 0f, -0.08f), new Vector3(0.13f, topY, 0.09f), Palette.Blue);
                var can = k.Can(new Vector3(0f, topY, -0.095f), Palette.Coral, lying: true, target: false);
                can.AddComponent<BinItem>();
                k.Ramp(new Vector3(0f, topY, -0.0355f), new Vector3(0f, 0.062f, 0.085f), 0.075f);
                k.Bin(new Vector3(0f, 0f, 0.142f), 0.058f, 0.05f, BinFilter.Item, Palette.Teal);
            }
        }.Ammo(ProjectileType.Paper, 3);

        // ============================================================ ONE SHOT

        public static float FinaleOffset = 0.6f;   // gap from the last domino to the first can, as a fraction of its height

        static LevelDef DominoDash() => new LevelDef
        {
            name = "Domino Dash",
            objective = "One throw: tip the first domino and flatten every can",
            type = LevelType.OneShot,
            goal = GoalKind.Wreck,
            stars = new[] { 0.5f, 0.8f, 1f },
            build = k =>
            {
                var last = k.DominoRun(new Vector3(0f, 0f, -0.165f), 7, 0.04f);
                k.chainEnd = last.GetComponent<Rigidbody>();
                k.CanPyramid(new Vector3(0f, 0f, last.localPosition.z + 0.079f * FinaleOffset + LevelKit.CanR), 2);
            }
        }.Ammo(ProjectileType.Paper, 1);

        static LevelDef OneShotWonder() => new LevelDef
        {
            name = "One Shot Wonder",
            objective = "One throw: knock the wide domino to start BOTH runs and drop both glasses",
            type = LevelType.OneShot,
            goal = GoalKind.Wreck,
            stars = new[] { 0.5f, 0.8f, 1f },
            build = k =>
            {
                // one wide starter domino falls onto the first domino of two parallel runs
                const float sh = 0.045f, startZ = -0.19f;
                k.Box("Starter", new Vector3(0f, sh * 0.5f, startZ), new Vector3(0.25f, sh, 0.008f), Palette.Yellow, 800f, LevelKit.Slick);
                foreach (float x in new[] { -0.1f, 0.1f })
                {
                    var last = k.DominoRun(new Vector3(x, 0f, startZ + sh * 0.6f), 6, 0.04f);
                    if (x > 0f) k.chainEnd = last.GetComponent<Rigidbody>();
                    float z = last.localPosition.z + 0.0705f * FinaleOffset + LevelKit.CanR;
                    k.CanPyramid(new Vector3(x, 0f, z), 2);
                    k.Glass(new Vector3(x, 2 * LevelKit.CanH, z), 0.016f, 0.055f);
                }
            }
        }.Ammo(ProjectileType.Paper, 1);
    }
}
