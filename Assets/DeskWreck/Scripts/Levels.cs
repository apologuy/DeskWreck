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
    /// The eight levels, built only from pieces that behave reliably: cans, dominoes, block towers,
    /// glassware, file stacks, a ramp and a bin. Mat space: x right, z away from you, mat is 55 x 40 cm.
    /// </summary>
    public static class Levels
    {
        static List<LevelDef> all;

        public static List<LevelDef> All => all ?? (all = new List<LevelDef>
        {
            CanAlley(), BinToss(), DominoRun(), TowerTopple(), GlassShop(), RollCall(), OneShotWonder(), PaperworkTower()
        });

        // 1 ------------------------------------------------------------------------------------------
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

        // 2 ------------------------------------------------------------------------------------------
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

        // 3 ------------------------------------------------------------------------------------------
        static LevelDef DominoRun() => new LevelDef
        {
            name = "Domino Run",
            objective = "Tip the first domino to topple the cans",
            type = LevelType.WreckIt,
            goal = GoalKind.Wreck,
            stars = new[] { 0.3f, 0.6f, 0.9f },
            build = k =>
            {
                var last = k.DominoRun(new Vector3(0f, 0f, -0.165f), 7, 0.04f);
                k.chainEnd = last.GetComponent<Rigidbody>();
                k.CanPyramid(new Vector3(0f, 0f, last.localPosition.z + 0.079f * 0.6f + LevelKit.CanR));
            }
        }.Ammo(ProjectileType.Paper, 3);

        // 4 ------------------------------------------------------------------------------------------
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

        // 5 ------------------------------------------------------------------------------------------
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

        // 6 ------------------------------------------------------------------------------------------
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

        // 7 ------------------------------------------------------------------------------------------
        static LevelDef OneShotWonder() => new LevelDef
        {
            name = "One Shot Wonder",
            objective = "Just one throw! Start the dominoes and drop the glass",
            type = LevelType.OneShot,
            goal = GoalKind.Wreck,
            stars = new[] { 0.3f, 0.6f, 0.9f },
            build = k =>
            {
                var last = k.DominoRun(new Vector3(0f, 0f, -0.165f), 7, 0.04f);
                k.chainEnd = last.GetComponent<Rigidbody>();
                float z = last.localPosition.z + 0.079f * 0.6f + LevelKit.CanR;
                k.CanPyramid(new Vector3(0f, 0f, z));
                k.Glass(new Vector3(0f, 3 * LevelKit.CanH, z), 0.018f, 0.06f);
            }
        }.Ammo(ProjectileType.Paper, 1);

        // 8 ------------------------------------------------------------------------------------------
        static LevelDef PaperworkTower() => new LevelDef
        {
            name = "Paperwork Tower",
            objective = "Boss level! Flatten the paperwork with everything you've got",
            type = LevelType.WreckIt,
            goal = GoalKind.Wreck,
            stars = new[] { 0.25f, 0.5f, 0.75f },
            build = k =>
            {
                k.FileStack(new Vector3(-0.15f, 0f, 0.08f), 7);
                k.FileStack(new Vector3(0f, 0f, 0.1f), 9);
                k.FileStack(new Vector3(0.15f, 0f, 0.08f), 7);
                k.Glass(new Vector3(-0.15f, 7 * 0.012f, 0.08f), 0.018f, 0.06f);
                k.Glass(new Vector3(0f, 9 * 0.012f, 0.1f));
                k.Glass(new Vector3(0.15f, 7 * 0.012f, 0.08f), 0.018f, 0.06f);
                k.CanPyramid(new Vector3(0f, 0f, -0.09f), 2);
            }
        }.Ammo(ProjectileType.Paper, 2).Ammo(ProjectileType.Rubber, 2).Ammo(ProjectileType.Eraser, 2);
    }
}
