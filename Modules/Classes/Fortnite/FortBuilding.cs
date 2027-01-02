/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortBuilding.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>Building and editing with the controllers. The pieces themselves are in FortPieces.</summary>
    public static class FortBuilding
    {
        private const float Reach = 3.2f, EditReach = 6f, TurboDelay = 0.05f;
        private static readonly FortKind[] order = { FortKind.Wall, FortKind.Floor, FortKind.Stair, FortKind.Roof };

        public static bool Turbo = true, ConfirmOnRelease;

        private static FortKind kind, spotKind;
        private static FortMat mat;
        private static int spin;
        private static bool aWas, xWas, turnWas, gripWas, triggerWas, stickOut;

        private static readonly List<(Vector3Int cell, int turn, bool below)> spots = new List<(Vector3Int, int, bool)>();
        private static bool hasSpot, spotGood;
        private static Vector3Int spotCell;
        private static int spotTurn;
        private static float nextPlace, heldSince;

        private static GameObject ghost;
        private static MeshFilter ghostShape;
        private static MeshRenderer ghostLook;

        public static void Enable()
        {
            Fort.Set("Building", true);
            FortLooks.Load();
            FortAssets.Warm("Building/wood.ogg", "Building/stone.ogg", "Building/metal.ogg", "Building/select.ogg", "Building/cant.ogg", "Building/rotate.ogg", "Building/edit.ogg", "Building/tile.ogg", "Building/edit_done.ogg", "Building/wood_break.ogg", "Building/wood_done.ogg");
            if (Fort.Mode == FortMode.Combat)
                Fort.Mode = FortMode.Build;
        }

        public static void Disable()
        {
            StopEdit();
            if (Fort.Mode == FortMode.Build || Fort.Mode == FortMode.Edit)
                Fort.Mode = FortMode.Combat;
            FortPieces.Clear();
            foreach (GameObject made in new[] { ghost, hand, tileRoot })
                if (made != null)
                    Object.Destroy(made);
            ghost = hand = tileRoot = null;
            Fort.Set("Building", false);
        }

        public static void Update()
        {
            Fort.Tick();
            if (!ToyPlayer.Ready)
                return;

            bool a = Pressed(ToyPlayer.Primary(false), ref aWas), x = Pressed(ToyPlayer.Primary(true), ref xWas);
            bool turn = Pressed(ToyPlayer.Trigger(true), ref turnWas), grip = Pressed(ToyPlayer.Grip(true), ref gripWas);
            bool held = ToyPlayer.Trigger(false), trigger = Pressed(held, ref triggerWas);

            // The piece can also break while you edit it
            if (editing != null ? Fort.Mode != FortMode.Edit || !Fort.Alive : Fort.Mode == FortMode.Edit)
                StopEdit();
            if (a && Fort.Alive)
            {
                if (editing != null)
                    StopEdit();
                else if (Fort.Mode == FortMode.Combat || Fort.Mode == FortMode.Build)
                    Fort.Mode = Fort.Mode == FortMode.Combat ? FortMode.Build : FortMode.Combat;
                trigger = false;
                // A trigger that was already down belongs to what you did before
                heldSince = float.MaxValue;
            }

            bool building = Fort.Mode == FortMode.Build && Fort.Alive;
            if (Fort.Mode != FortMode.Build && Fort.Mode != FortMode.Edit)
            {
                ToyPlayer.Hand(true, out Vector3 left, out _);
                FortPieces.ShowDoors(left);
                if (grip && Fort.GripFree && FortPieces.UseDoor(left) && Fort.TakeGrip("Door"))
                    ToyPlayer.Vibrate(true, 0.5f, 0.05f);
            }

            ShowHand(building && FortLooks.Ready);
            if (editing != null)
            {
                Edit(turn, trigger, held);
                return;
            }
            if (!building || !FortLooks.Ready)
            {
                Ghost(false, null, default, 0, false);
                return;
            }

            Pick(x, turn);
            Fort.BuildPiece = (int)kind;
            Fort.BuildMat = mat;
            if (grip && StartEdit())
                return;

            if (trigger)
                heldSince = Time.time;
            Aim(held && heldSince <= Time.time);
            Ghost(hasSpot, FortGrid.Plain(kind), spotCell, spotTurn, spotGood);
            if (trigger || held && Turbo && heldSince <= Time.time && Time.time >= nextPlace)
                Place(trigger);
        }

        private static bool Pressed(bool now, ref bool was)
        {
            bool pressed = now && !was;
            was = now;
            return pressed;
        }

        private static void Say(string sound, float volume = 0.45f)
        {
            ToyPlayer.Hand(false, out Vector3 position, out _);
            FortAssets.Play($"Building/{sound}.ogg", position, volume);
        }

        private static void Pick(bool nextMat, bool rotate)
        {
            float stick = ToyPlayer.Stick(true).x;
            if (Mathf.Abs(stick) < 0.4f)
                stickOut = false;
            else if (!stickOut && Mathf.Abs(stick) > 0.75f)
            {
                stickOut = true;
                kind = order[((int)kind + (stick > 0f ? 1 : 3)) % 4];
                spin = 0;
                Say("select");
                ToyPlayer.Vibrate(true, 0.3f, 0.03f);
            }
            if (nextMat)
            {
                mat = (FortMat)(((int)mat + 1) % 3);
                Say(FortPieces.Name(mat));
                ToyPlayer.Vibrate(true, 0.3f, 0.03f);
            }
            if (rotate)
            {
                spin = (spin + 1) % 4;
                Say("rotate");
                ToyPlayer.Vibrate(true, 0.3f, 0.03f);
            }
        }

        private static void Place(bool pressed)
        {
            nextPlace = Time.time + TurboDelay;
            if (!hasSpot || !spotGood || !Fort.SpendMats(mat, 10))
            {
                if (pressed)
                    Say("cant");
                return;
            }
            FortPieces.PlaceMine(mat, kind, spotCell, spotTurn);
            hasSpot = false;
            ToyPlayer.Vibrate(false, 0.6f, 0.05f);
        }

        #region Where the next piece goes

        private static void Aim(bool holding)
        {
            if (!holding && kind == spotKind && Time.frameCount % 2 != 0)
                return;
            spotKind = kind;
            ToyPlayer.Hand(false, out Vector3 from, out Quaternion rotation);
            FindSpots(kind, from, rotation * Vector3.forward, spin);
            hasSpot = spotGood = false;
            FortShape shape = FortGrid.Plain(kind);
            bool taken = false;
            foreach ((Vector3Int cell, int turn, bool below) in spots)
            {
                if (below && taken)
                    continue;
                FortPiece there = FortPieces.At(FortGrid.Slot(kind, cell, turn));
                taken = there != null;
                if (taken)
                {
                    // Holding the trigger fills what you point at, not everything behind it
                    if (holding && there.Mine && there.placedAt >= heldSince)
                        break;
                    continue;
                }
                bool holds = FortPieces.Holds(shape, cell, turn);
                if (hasSpot && !holds)
                    continue;
                hasSpot = true;
                spotCell = cell;
                spotTurn = turn;
                if (!holds)
                    continue;
                spotGood = !FortPieces.Full && (Fort.FreeMats || Fort.Mats[(int)mat] >= 10);
                break;
            }
        }

        /// <summary>The place itself, and the one below it for when the ground is lower than the grid.</summary>
        private static void Try(Vector3Int cell, int turn, bool below = true)
        {
            if (spots.Contains((cell, turn, false)))
                return;
            spots.Add((cell, turn, false));
            if (below)
                spots.Add((cell + Vector3Int.down, turn, true));
        }

        /// <summary>Every place along the ray that could take the piece, best first.</summary>
        private static void FindSpots(FortKind kind, Vector3 from, Vector3 aim, int spin)
        {
            spots.Clear();
            Vector3 size = FortGrid.Cell, flat = new Vector3(aim.x, 0f, aim.z);
            Vector3Int own = FortGrid.CellOf(from);
            if (flat.sqrMagnitude < 0.0025f)
                flat = new Vector3(ToyPlayer.Forward.x, 0f, ToyPlayer.Forward.z);
            flat.Normalize();
            int way = FortGrid.TurnOf(flat), turn = (way + spin) % 4;

            if (kind == FortKind.Wall)
            {
                if (spin != 0)
                {
                    Try(own + FortGrid.Ways[turn], turn);
                    return;
                }
                Vector3Int cell = own;
                for (int i = 0; i < 4; i++)
                {
                    float acrossX = Mathf.Abs(aim.x) < 0.001f ? float.MaxValue : ((cell.x + (aim.x > 0f ? 1 : 0)) * size.x - from.x) / aim.x;
                    float acrossZ = Mathf.Abs(aim.z) < 0.001f ? float.MaxValue : ((cell.z + (aim.z > 0f ? 1 : 0)) * size.z - from.z) / aim.z;
                    float at = Mathf.Min(acrossX, acrossZ);
                    if (at > Reach)
                        break;
                    int through = acrossX < acrossZ ? aim.x > 0f ? 1 : 3 : aim.z > 0f ? 0 : 2;
                    cell += FortGrid.Ways[through];
                    cell.y = Mathf.FloorToInt((from.y + aim.y * at) / size.y);
                    Try(cell, through);
                }
                // Pointing nearly straight up or down, or along a wall far away: the wall you face
                if (spots.Count == 0)
                    Try(own + FortGrid.Ways[way], way);
                return;
            }

            if (kind == FortKind.Floor)
            {
                int level = aim.y > 0.35f ? own.y + 1 : own.y;
                float across = Mathf.Abs(aim.y) < 0.001f ? float.MaxValue : (level * size.y - from.y) / aim.y;
                Vector3 start = across > 0f && across < Reach ? from + aim * across : from + flat * (aim.y > 0.35f ? 0.3f : 1.6f);
                for (float along = 0f; along < Reach; along += 0.4f)
                {
                    Vector3Int cell = FortGrid.CellOf(start + flat * along);
                    cell.y = level;
                    Try(cell, turn, aim.y <= 0.35f);
                }
                return;
            }

            // Standing on a ramp and pointing up along it: the next one starts at its top
            FortPiece under = FortPieces.At(FortGrid.Slot(FortKind.Stair, own, 0)) ?? FortPieces.At(FortGrid.Slot(FortKind.Stair, own + Vector3Int.down, 0));
            bool climbing = under != null && under.shape.name == "StairW" && under.turn == way;
            if (climbing)
                Try(under.cell + FortGrid.Ways[way] + Vector3Int.up, turn);

            Vector3 middle = FortGrid.Position(FortKind.Floor, own, 0);
            bool behind = Vector3.Dot(from - middle, FortGrid.Ways[way]) < size.x * -0.15f;
            if (kind == FortKind.Stair ? behind && aim.y < 0.6f : aim.y > 0.5f)
                Try(own, turn);
            for (float along = 0.2f; along < Reach; along += 0.2f)
            {
                Vector3Int cell = FortGrid.CellOf(from + aim * along);
                if (cell.x == own.x && cell.z == own.z)
                    continue;
                Try(cell, turn);
            }
            if (spots.Count == 0)
                Try(own + FortGrid.Ways[way], turn);
        }

        private static void Ghost(bool shown, FortShape shape, Vector3Int cell, int turn, bool good)
        {
            if (ghost == null)
            {
                if (!shown)
                    return;
                ghost = new GameObject("Blueprint") { layer = ToyPlayer.PropLayer };
                ghost.transform.SetParent(ToyWorld.Root, false);
                ghost.transform.localScale = Vector3.one * (Fort.World * 1.004f);
                ghostShape = ghost.AddComponent<MeshFilter>();
                ghostLook = ghost.AddComponent<MeshRenderer>();
            }
            if (ghost.activeSelf != shown)
                ghost.SetActive(shown);
            if (!shown)
                return;
            FortMat look = editing != null ? editing.mat : mat;
            ghost.transform.SetPositionAndRotation(FortGrid.Position(shape.kind, cell, turn), FortGrid.Rotation(turn));
            ghostShape.sharedMesh = FortLooks.Whole(look, shape.part, shape.mirrored);
            ghostLook.sharedMaterial = FortLooks.Blueprint(look, good);
        }

        #endregion

        #region Editing

        private static FortPiece editing;
        private static readonly List<int> path = new List<int>();
        private static readonly char[] tiles = new char[9];
        private static readonly MeshRenderer[] tileLooks = new MeshRenderer[9];
        private static GameObject tileRoot;
        private static char painting;
        private static int lastTile;
        private static bool changed;
        private static FortShape result;
        private static Vector3Int resultCell;
        private static int resultTurn;

        private static bool StartEdit()
        {
            ToyPlayer.Hand(false, out Vector3 from, out Quaternion rotation);
            Vector3 aim = rotation * Vector3.forward;
            FortPiece piece = Physics.Raycast(from, aim, out RaycastHit hit, EditReach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.collider.GetComponentInParent<FortPiece>() : null;
            float far = hit.collider != null ? hit.distance : EditReach;
            if (piece == null || !piece.Mine)
                piece = Through(from, aim, far);
            if (piece == null)
            {
                Say("cant");
                return false;
            }

            editing = piece;
            Fort.Mode = FortMode.Edit;
            FortPieces.Hide(piece, true);
            for (int i = 0; i < piece.shape.tiles.Length; i++)
                tiles[i] = piece.shape.tiles[i];
            path.Clear();
            if (piece.shape.kind == FortKind.Stair && piece.shape.name != "StairW")
                for (char step = '1'; step <= '4'; step++)
                    if (piece.shape.tiles.IndexOf(step) >= 0)
                        path.Add(piece.shape.tiles.IndexOf(step));
            lastTile = -1;
            changed = false;
            LayTiles(piece);
            Solve();
            Say("edit");
            ToyPlayer.Vibrate(true, 0.5f, 0.05f);
            return true;
        }

        /// <summary>Your piece the ray goes through, when it went through a hole in it.</summary>
        private static FortPiece Through(Vector3 from, Vector3 aim, float far)
        {
            FortPiece best = null;
            foreach (FortPiece piece in FortPieces.All)
                if (piece.Mine && TileAt(piece, from, aim, out float distance) >= 0 && distance < far + 0.1f)
                {
                    far = distance;
                    best = piece;
                }
            return best;
        }

        private static float TileHeight(FortKind kind) => kind == FortKind.Floor ? 0.1f : 1.1f;

        /// <summary>The tile a ray hits, -1 for none. They lie in the wall, on the floor, or halfway up a stair or roof.</summary>
        private static int TileAt(FortPiece piece, Vector3 from, Vector3 aim, out float distance)
        {
            distance = 0f;
            Vector3 start = piece.transform.InverseTransformPoint(from), way = piece.transform.InverseTransformDirection(aim) / Fort.World;
            bool wall = piece.shape.kind == FortKind.Wall;
            float gap = wall ? -start.z : TileHeight(piece.shape.kind) - start.y, speed = wall ? way.z : way.y;
            if (Mathf.Abs(speed) < 0.001f)
                return -1;
            distance = gap / speed;
            if (distance <= 0f || distance > EditReach * 1.5f)
                return -1;
            Vector3 spot = start + way * distance;
            int across = wall ? 3 : 2;
            float x = (spot.x / 5.12f + 0.5f) * across, y = (wall ? 1f - spot.y / 3.84f : 0.5f - spot.z / 5.12f) * across;
            return x < 0f || y < 0f || x >= across || y >= across ? -1 : (int)y * across + (int)x;
        }

        private static void LayTiles(FortPiece piece)
        {
            if (tileRoot == null)
            {
                tileRoot = new GameObject("Edit Tiles");
                tileRoot.transform.SetParent(ToyWorld.Root, false);
                tileRoot.transform.localScale = Vector3.one * Fort.World;
                for (int i = 0; i < tileLooks.Length; i++)
                    tileLooks[i] = ToyKit.Quad("Tile", tileRoot.transform, FortLooks.Tile(0));
            }
            tileRoot.SetActive(true);
            tileRoot.transform.SetPositionAndRotation(piece.transform.position, piece.transform.rotation);
            bool wall = piece.shape.kind == FortKind.Wall;
            for (int i = 0; i < tileLooks.Length; i++)
            {
                Transform tile = tileLooks[i].transform;
                tileLooks[i].enabled = i < piece.shape.tiles.Length;
                tile.localPosition = wall ? new Vector3((i % 3 - 1) * 1.707f, 3.2f - i / 3 * 1.28f, 0f) : new Vector3((i % 2 - 0.5f) * 2.56f, TileHeight(piece.shape.kind), (0.5f - i / 2) * 2.56f);
                tile.localRotation = wall ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
                tile.localScale = wall ? new Vector3(1.62f, 1.19f, 1f) : new Vector3(2.46f, 2.46f, 1f);
            }
        }

        private static void Edit(bool reset, bool pressed, bool held)
        {
            if (editing.shape.kind == FortKind.Stair ? path.Count > 0 && reset : reset)
            {
                path.Clear();
                string plain = FortGrid.Plain(editing.shape.kind).tiles;
                for (int i = 0; i < plain.Length; i++)
                    tiles[i] = plain[i];
                changed = true;
                Solve();
                Say("edit_reset");
            }

            ToyPlayer.Hand(false, out Vector3 from, out Quaternion rotation);
            int tile = TileAt(editing, from, rotation * Vector3.forward, out _);
            if (!held)
                lastTile = -1;
            else if (tile >= 0 && (pressed || lastTile >= 0) && tile != lastTile)
            {
                if (Touch(tile, pressed || lastTile < 0))
                {
                    changed = true;
                    Solve();
                    Say("tile", 0.35f);
                    ToyPlayer.Vibrate(false, 0.4f, 0.03f);
                }
                lastTile = tile;
            }

            Ghost(result != null, result, resultCell, resultTurn, true);
            for (int i = 0; i < editing.shape.tiles.Length; i++)
            {
                int look = result == null ? 4 : Chosen(i) ? 2 : 0;
                tileLooks[i].sharedMaterial = FortLooks.Tile(i == tile ? look + 1 : look);
            }

            if (!ToyPlayer.Grip(true) || ConfirmOnRelease && changed && !held)
                Confirm();
        }

        /// <summary>Selected like in the game: taken out of a wall or floor, raised on a roof, part of the way on stairs.</summary>
        private static bool Chosen(int tile) => editing.shape.kind == FortKind.Stair ? path.Contains(tile) : tiles[tile] == (editing.shape.kind == FortKind.Roof ? '1' : '0');

        private static bool Touch(int tile, bool first)
        {
            if (editing.shape.kind == FortKind.Stair)
            {
                if (first)
                    path.Clear();
                // The way goes from one tile to the one next to it
                if (path.Contains(tile) || path.Count > 0 && path[path.Count - 1] + tile == 3)
                    return false;
                path.Add(tile);
                return true;
            }
            if (first)
                painting = tiles[tile] == '1' ? '0' : '1';
            if (tiles[tile] == painting)
                return false;
            tiles[tile] = painting;
            return true;
        }

        private static void Solve()
        {
            FortKind kind = editing.shape.kind;
            resultCell = editing.cell;
            resultTurn = editing.turn;
            string wanted = kind == FortKind.Stair ? FortGrid.Path(path) : new string(tiles, 0, editing.shape.tiles.Length);
            FortGrid.Match(kind, wanted, ref resultCell, ref resultTurn, out result);
        }

        private static void Confirm()
        {
            FortPiece piece = editing;
            bool different = result != null && (result != piece.shape || resultTurn != piece.turn);
            if (changed && result == null)
                Say("cant");
            FortShape shape = result;
            StopEdit();
            if (!different)
                return;
            FortPieces.EditMine(piece, shape, resultCell, resultTurn);
            ToyPlayer.Vibrate(false, 0.7f, 0.06f);
        }

        private static void StopEdit()
        {
            if (editing != null)
                FortPieces.Hide(editing, false);
            editing = null;
            heldSince = float.MaxValue;
            if (tileRoot != null)
                tileRoot.SetActive(false);
            Ghost(false, null, default, 0, false);
            if (Fort.Mode == FortMode.Edit)
                Fort.Mode = FortMode.Build;
        }

        #endregion

        #region What is in the left hand

        private static GameObject hand;
        private static readonly MeshFilter[] icons = new MeshFilter[4];
        private static readonly MeshRenderer[] iconLooks = new MeshRenderer[4];
        private static TextMeshPro label;
        private static int labelShows;

        private static void ShowHand(bool shown)
        {
            if (hand == null)
            {
                if (!shown)
                    return;
                hand = new GameObject("Build Pieces");
                hand.transform.SetParent(ToyWorld.Root, false);
                for (int i = 0; i < 4; i++)
                {
                    GameObject icon = new GameObject("Piece") { layer = ToyPlayer.PropLayer };
                    icon.transform.SetParent(hand.transform, false);
                    icons[i] = icon.AddComponent<MeshFilter>();
                    iconLooks[i] = icon.AddComponent<MeshRenderer>();
                }
                GameObject text = new GameObject("Material");
                text.transform.SetParent(hand.transform, false);
                text.transform.localPosition = new Vector3(0f, -0.045f, 0f);
                label = text.AddComponent<TextMeshPro>();
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.sizeDelta = new Vector2(1f, 0.1f);
                label.fontSize = 0.3f;
                labelShows = -1;
            }
            if (hand.activeSelf != shown)
                hand.SetActive(shown);
            if (!shown)
                return;

            ToyPlayer.Hand(true, out Vector3 position, out _);
            position += Vector3.up * (0.14f * ToyPlayer.Scale);
            hand.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - ToyPlayer.Camera.position));
            hand.transform.localScale = Vector3.one * ToyPlayer.Scale;
            for (int i = 0; i < 4; i++)
            {
                FortShape shape = FortGrid.Plain(order[i]);
                bool chosen = order[i] == kind;
                float size = chosen ? 0.012f : 0.008f;
                icons[i].sharedMesh = FortLooks.Whole(mat, shape.part, false);
                iconLooks[i].sharedMaterial = chosen ? FortLooks.Paint(mat, shape.part, 0, 0) : FortLooks.Blueprint(mat, true);
                icons[i].transform.localPosition = new Vector3((i - 1.5f) * 0.065f, shape.kind == FortKind.Wall ? -1.9f * size : shape.kind == FortKind.Stair ? -1.5f * size : 0f, 0f);
                icons[i].transform.localRotation = Quaternion.Euler(shape.kind == FortKind.Wall ? 0f : -20f, 30f, 0f);
                icons[i].transform.localScale = Vector3.one * size;
            }

            bool full = FortPieces.Full;
            int shows = full ? -2 : Fort.FreeMats ? (int)mat : (int)mat + 3 + Fort.Mats[(int)mat] * 6;
            if (shows == labelShows)
                return;
            labelShows = shows;
            string name = mat == FortMat.Wood ? "Wood" : mat == FortMat.Stone ? "Stone" : "Metal";
            label.color = !full && (Fort.FreeMats || Fort.Mats[(int)mat] >= 10) ? Color.white : new Color(1f, 0.35f, 0.3f);
            ToyPlayer.StyleText(label, full ? $"{FortPieces.Most} pieces is the limit" : Fort.FreeMats ? name : $"{name} {Fort.Mats[(int)mat]}");
        }

        #endregion
    }
}
