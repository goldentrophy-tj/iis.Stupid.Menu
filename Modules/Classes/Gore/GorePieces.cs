/*
 * ii's Stupid Menu  Modules/Classes/Gore/GorePieces.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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
using UnityEngine;
using iiMenu.Core;
using iiMenu.Extensions;

namespace iiMenu.Modules.Classes.Gore
{
    public static class Pieces
    {
        const int Gone = MeshSplit.Gone, ArmL = 0, ArmR = 1, TorsoUpper = 2, TorsoLower = 3, ForeL = 4, ForeR = 5, HeadG = 6, Joint = 7;
        const float CutKeepSeconds = 3f;
        const int MostPieces = 40;
        static readonly Color Flesh = new Color(0.3f, 0.0f, 0.01f);
        static readonly GameObject[] None = new GameObject[0];

        sealed class Cut { public Vector3 At, Axis; public float Time; }

        static Material capMaterial;
        static readonly Dictionary<VRRig, Cut> cuts = new Dictionary<VRRig, Cut>();
        static readonly Queue<GameObject> alive = new Queue<GameObject>();
        static readonly Dictionary<VRRig, List<Renderer>> hiddenBodies = new Dictionary<VRRig, List<Renderer>>();

        public static Material FleshMaterial => Looks.Flesh ?? Cap;

        static Material Cap
        {
            get
            {
                if (capMaterial != null) return capMaterial;
                capMaterial = new Material(GameObj.FindShader("Universal Render Pipeline/Lit"));
                capMaterial.SetColor("_BaseColor", Flesh);
                capMaterial.SetFloat("_Smoothness", 0.35f);
                return capMaterial;
            }
        }

        static int Walk => ToyPlayer.MapMask;

        public static void CutAt(VRRig rig, Vector3 at, Vector3 axis)
        {
            if (rig != null) cuts[rig] = new Cut { At = at, Axis = axis, Time = Time.time };
        }

        public static GameObject[] Spawn(VRRig rig, Part part, bool wholeBody = false)
        {
            SkinnedMeshRenderer skin = rig.mainSkin;
            Mesh source = skin != null ? skin.sharedMesh : null;
            if (source == null || !source.isReadable) { return None; }

            var baked = new Mesh();
            ArmUtilities.ShowHidden(true);
            skin.BakeMesh(baked, true);
            ArmUtilities.ShowHidden(false);
            Vector3[] positions = baked.vertices;
            Vector3[] normals = baked.normals;
            Vector2[] uv = source.uv;
            BoneWeight[] weights = source.boneWeights;
            var submeshes = new int[source.subMeshCount][];
            for (int s = 0; s < submeshes.Length; s++) submeshes[s] = source.GetTriangles(s);
            Object.Destroy(baked);
            bool[] cuttable; Vector3 cutPoint, cutNormal;
            int[] group = Groups(skin, source, positions, rig, part, out cuttable, out cutPoint, out cutNormal);
            if (wholeBody)
            {
                // No plane fits between the head and the hunched shoulders, so without a normal the cut runs through the middle of the edges
                for (int i = 0; i < group.Length; i++) if (group[i] != Gone && group[i] != HeadG) group[i] = TorsoUpper;
                cuttable = part == Part.Head ? System.Array.ConvertAll(group, g => g != Gone) : null;
            }
            if (cuttable != null) MeshSplit.Clip(ref positions, ref normals, ref uv, ref weights, ref group, submeshes, cuttable, cutPoint, cutNormal);

            Vector3 velocity = Vector3.ClampMagnitude(rig.isOfflineVRRig && ToyPlayer.Ready ? References.Player.RigidbodyVelocity : Vector3.zero, Tuning.MaxPieceSpeed);
            float k = ArmUtilities.Scale(rig);
            Color fur = Looks.FurOf(skin);
            if (part == Part.Body)
            {
                float half = Tuning.BodyMass * (wholeBody ? 1f : Tuning.HalfMass);
                var halves = new List<GameObject>();
                foreach (int g in wholeBody ? new[] { TorsoUpper } : new[] { TorsoUpper, TorsoLower })
                {
                    GameObject p = MakeHalf(rig, group, g, submeshes, positions, normals, uv, weights, skin.bones, velocity, half, fur);
                    if (p != null) halves.Add(p);
                }
                return halves.ToArray();
            }
            if (part == Part.Head)
            {
                GameObject head = Make(rig, MeshSplit.Build(positions, submeshes, group, HeadG, true), positions, normals, uv, velocity,
                    Tuning.BodyMass * Tuning.HeadMass, Tuning.HeadBox, false, wholeBody);
                if (head == null) return None;
                Face(rig, head.transform);
                Wounds.Carry(ArmUtilities.ActorOf(rig), w => w == Part.Head, head, new[] { head.GetComponent<Rigidbody>() });
                if (!wholeBody) return new[] { head };
                GameObject rest = MakeHalf(rig, group, TorsoUpper, submeshes, positions, normals, uv, weights, skin.bones, velocity, Tuning.BodyMass * (1f - Tuning.HeadMass), fur);
                return rest == null ? new[] { head } : new[] { head, rest };
            }

            bool left = BodyState.IsLeft(part), fore = BodyState.IsForearm(part);
            int which = fore ? (left ? ForeL : ForeR) : (left ? ArmL : ArmR);
            SplitPiece piece = MeshSplit.Build(positions, submeshes, group, which, true);
            if (piece.Empty) return None;
            GameObject[] links = MakeLimp(rig, part, piece, positions, normals, uv, weights, skin.bones, velocity,
                Tuning.BodyMass * (fore ? Tuning.ForearmMass : Tuning.ArmMass), fur);
            return links;
        }

        static void Face(VRRig rig, Transform on)
        {
            MeshRenderer face = rig.faceSkin;
            if (face == null || !face.enabled) return;
            var go = new GameObject("iiMenu_Gore face") { layer = on.gameObject.layer };
            go.transform.SetPositionAndRotation(face.transform.position, face.transform.rotation);
            go.transform.localScale = face.transform.lossyScale;
            go.transform.SetParent(on, true);
            go.AddComponent<MeshFilter>().sharedMesh = face.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = face.sharedMaterials;
        }

        static void Fur(Renderer r, int submesh, Color fur)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block, submesh);
            block.SetColor("_FurColor", new Color(fur.r * 0.72f, fur.g * 0.72f, fur.b * 0.72f, 1f));
            r.SetPropertyBlock(block, submesh);
        }

        static int[] Groups(SkinnedMeshRenderer skin, Mesh source, Vector3[] positions, VRRig rig, Part part, out bool[] cuttable, out Vector3 point, out Vector3 normal)
        {
            cuttable = null;
            point = normal = Vector3.zero;
            BoneWeight[] weights = source.boneWeights;
            Transform[] bones = skin.bones;
            var group = new int[positions.Length];
            Quaternion toLocal = Quaternion.Inverse(skin.transform.rotation);
            Vector3 origin = skin.transform.position, up = (toLocal * rig.transform.up).normalized;
            bool wholeArms = !BodyState.IsForearm(part);
            float low = float.MaxValue, high = float.MinValue;
            var gone = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++) gone[b] = ArmUtilities.Gone(bones[b]);
            for (int i = 0; i < group.Length; i++)
            {
                int heaviest = ArmUtilities.Heaviest(weights[i]);
                if (heaviest >= 0 && heaviest < gone.Length && gone[heaviest]) { group[i] = Gone; continue; }
                string name = BoneName(bones, heaviest);
                if (part == Part.Head && name == "head_new") { group[i] = HeadG; continue; }
                bool upper = wholeArms || name.StartsWith("shoulder") || name.StartsWith("upper_arm");
                group[i] = name.Contains(".L") ? (upper ? ArmL : ForeL) : name.Contains(".R") ? (upper ? ArmR : ForeR) : TorsoUpper;
                if (group[i] != TorsoUpper) continue;
                float h = Vector3.Dot(positions[i], up);
                if (h < low) low = h;
                if (h > high) high = h;
            }
            if (part == Part.Left || part == Part.Right)
            {
                // The arm is a closed shape of its own in the mesh, so its round shoulder end is cut off to show the flesh
                bool left = part == Part.Left;
                Transform upper, fore, hand;
                ArmUtilities.ArmBones(rig, left, out upper, out fore, out hand);
                if (upper == null || fore == null) return group;
                normal = toLocal * (fore.position - upper.position);
                float length = normal.magnitude, start = float.MaxValue;
                normal = normal.normalized;
                int arm = left ? ArmL : ArmR;
                cuttable = new bool[group.Length];
                for (int i = 0; i < group.Length; i++) if (group[i] == arm) start = Mathf.Min(start, Vector3.Dot(positions[i], normal));
                point = normal * (start + length * Tuning.ShoulderCut);
                for (int i = 0; i < group.Length; i++)
                {
                    if (group[i] != arm) continue;
                    cuttable[i] = true;
                    string name = BoneName(bones, ArmUtilities.Heaviest(weights[i]));
                    if ((name.StartsWith("shoulder") || name.StartsWith("upper_arm")) && !Cuts.Above(positions[i], point, normal)) group[i] = Joint;
                }
                return group;
            }
            if (part != Part.Body) return group;

            Cut c;
            bool given = cuts.TryGetValue(rig, out c) && Time.time - c.Time < CutKeepSeconds;
            cuts.Remove(rig);
            Cuts.Plane(given ? toLocal * (c.At - origin) : up * (low + (high - low) * 0.45f), given ? toLocal * c.Axis : Vector3.zero, up, low, high, out point, out normal);
            bool leftUp = Cuts.Above(toLocal * (UpperArmMiddle(rig, true) - origin), point, normal);
            bool rightUp = Cuts.Above(toLocal * (UpperArmMiddle(rig, false) - origin), point, normal);
            cuttable = new bool[group.Length];
            for (int i = 0; i < group.Length; i++)
            {
                if (group[i] == Gone) continue;
                cuttable[i] = group[i] != ArmL && group[i] != ArmR;
                bool above = group[i] == ArmL ? leftUp : group[i] == ArmR ? rightUp : Cuts.Above(positions[i], point, normal);
                group[i] = above ? TorsoUpper : TorsoLower;
            }
            return group;
        }

        static Vector3 UpperArmMiddle(VRRig rig, bool left)
        {
            Transform upper, fore, hand;
            ArmUtilities.ArmBones(rig, left, out upper, out fore, out hand);
            return upper != null && fore != null ? (upper.position + fore.position) * 0.5f : ArmUtilities.Shoulder(rig, left);
        }

        static string BoneName(Transform[] bones, int i) => i >= 0 && i < bones.Length && bones[i] != null ? bones[i].name : "";

        static Mesh BuildMesh(SkinnedMeshRenderer skin, SplitPiece piece, Vector3[] positions, Vector3[] normals, Vector2[] uv, out Material[] materials)
        {
            int n = piece.Vertices.Length, total = n + piece.CapVertices.Length;
            var v = new Vector3[total];
            var nr = new Vector3[total];
            var u = new Vector2[total];
            for (int i = 0; i < n; i++)
            {
                int src = piece.Vertices[i];
                v[i] = positions[src];
                nr[i] = src < normals.Length ? normals[src] : Vector3.up;
                u[i] = src < uv.Length ? uv[src] : Vector2.zero;
            }
            var look = new List<Vector2>(new Vector2[total]);
            var spot = new List<Vector3>(new Vector3[total]);
            for (int i = 0; i < piece.CapVertices.Length; i++)
            {
                v[n + i] = piece.CapVertices[i];
                nr[n + i] = piece.CapNormals[i];
                look[n + i] = piece.CapFlesh[i];
                spot[n + i] = piece.CapVertices[i];
            }
            var capTris = new int[piece.CapTriangles.Length];
            for (int i = 0; i < capTris.Length; i++) capTris[i] = piece.CapTriangles[i] + n;

            var mesh = new Mesh { name = "iiMenu_Gore piece" };
            if (total > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v; mesh.normals = nr; mesh.uv = u;
            mesh.SetUVs(1, look);
            mesh.SetUVs(2, spot);
            mesh.subMeshCount = piece.Triangles.Length + 1;
            for (int s = 0; s < piece.Triangles.Length; s++) mesh.SetTriangles(piece.Triangles[s], s);
            mesh.SetTriangles(capTris, piece.Triangles.Length);
            mesh.RecalculateBounds();

            materials = new Material[mesh.subMeshCount];
            Material[] skinMats = skin.sharedMaterials;
            for (int s = 0; s < piece.Triangles.Length; s++) materials[s] = skinMats.Length > 0 ? skinMats[Mathf.Min(s, skinMats.Length - 1)] : Cap;
            materials[materials.Length - 1] = FleshMaterial;
            return mesh;
        }

        static GameObject Make(VRRig rig, SplitPiece piece, Vector3[] positions, Vector3[] normals, Vector2[] uv, Vector3 velocity, float mass, float boxSize, bool liesDown, bool round = false)
        {
            if (piece.Empty) return null;
            SkinnedMeshRenderer skin = rig.mainSkin;
            Material[] materials;
            Mesh mesh = BuildMesh(skin, piece, positions, normals, uv, out materials);

            var go = new GameObject("iiMenu_Gore piece") { layer = ToyPlayer.PropLayer };
            go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterials = materials;
            Tint(skin, look);
            Fur(look, materials.Length - 1, Looks.FurOf(skin));
            Stains.Share(rig, go, mesh);

            Collider box;
            if (round)
            {
                var ball = go.AddComponent<SphereCollider>();
                ball.center = mesh.bounds.center;
                ball.radius = Mathf.Max(0.04f, ArmUtilities.HeadSize(rig));
                box = ball;
            }
            else
            {
                var cube = go.AddComponent<BoxCollider>();
                cube.center = mesh.bounds.center;
                cube.size = Vector3.Max(mesh.bounds.size * boxSize, Vector3.one * 0.04f);
                box = cube;
            }
            Ground.Setup(box, Walk);

            var body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = Tuning.MaxSpin;
            body.solverIterations = Tuning.SolverIterations;
            body.linearVelocity = velocity;

            Keep(go, mesh, new[] { body }, null);
            Ground.Arrive(new[] { box });
            PieceLife life = go.GetComponent<PieceLife>();
            Quaternion toLocal = Quaternion.Inverse(go.transform.rotation);
            if (liesDown) life.LiesDown(toLocal * rig.transform.up, toLocal * rig.transform.forward);
            life.FallFlat(velocity);
            return go;
        }

        static GameObject[] MakeLimp(VRRig rig, Part part, SplitPiece piece, Vector3[] positions, Vector3[] normals, Vector2[] uv,
            BoneWeight[] weights, Transform[] bones, Vector3 velocity, float mass, Color fur)
        {
            bool whole = !BodyState.IsForearm(part);
            float bent;
            Rigidbody[] links = ArmLinks(rig, BodyState.IsLeft(part), whole, mass, out bent);
            if (links == null) return null;
            int count = links.Length;
            var linkOfBone = new int[bones.Length];
            for (int b = 0; b < bones.Length; b++) linkOfBone[b] = Mathf.Min(count - 1, Limp.LinkOf(bones[b] != null ? bones[b].name : "", whole));
            GameObject root = SkinTo(rig, piece, positions, normals, uv, weights, linkOfBone, links, fur);
            foreach (var l in links) l.linearVelocity = velocity;
            Keep(root, root.GetComponent<MeshFilter>().sharedMesh, links, links);
            Ground.Arrive(CollidersOf(links));
            bool leftArm = BodyState.IsLeft(part);
            Wounds.Carry(ArmUtilities.ActorOf(rig), w => BodyState.IsArm(w) && BodyState.IsLeft(w) == leftArm && (whole || BodyState.IsForearm(w)), root, links);
            var result = new GameObject[count];
            for (int l = 0; l < count; l++) result[l] = links[l].gameObject;
            return result;
        }

        static GameObject MakeHalf(VRRig rig, int[] group, int wanted, int[][] submeshes, Vector3[] positions, Vector3[] normals, Vector2[] uv,
            BoneWeight[] weights, Transform[] bones, Vector3 velocity, float mass, Color fur)
        {
            const int Torso = 0, Head = 1, LeftArm = 2, RightArm = 3;
            Transform headBone = ArmUtilities.HeadBone(rig);
            bool headShown = headBone != null && headBone.lossyScale.x > 0.01f;
            var armShown = new bool[2];
            for (int s = 0; s < 2; s++)
            {
                Transform shoulderBone = ArmUtilities.ShoulderBone(rig, s == 0), foreBone = ArmUtilities.ForearmBone(rig, s == 0);
                armShown[s] = !((shoulderBone != null && shoulderBone.lossyScale.x < 0.01f) || (foreBone != null && foreBone.lossyScale.x < 0.01f));
            }
            var sub = new int[group.Length];
            var on = new bool[4];
            var torso = new Bounds();
            bool any = false;
            Vector3 headSum = Vector3.zero;
            int headHere = 0, headAll = 0;
            for (int i = 0; i < group.Length; i++)
            {
                string n = BoneName(bones, ArmUtilities.Heaviest(weights[i]));
                bool isHead = n.StartsWith("head");
                if (isHead) headAll++;
                if (group[i] != wanted) { sub[i] = group[i] == Gone ? Gone : -1; continue; }
                int s = Torso;
                if (OnArm(n)) { if (armShown[n.Contains(".L") ? 0 : 1]) s = n.Contains(".L") ? LeftArm : RightArm; }
                else if (isHead && headShown) { s = Head; headSum += positions[i]; headHere++; }
                sub[i] = s;
                on[s] = true;
                if (s != Torso) continue;
                if (!any) { torso = new Bounds(positions[i], Vector3.zero); any = true; } else torso.Encapsulate(positions[i]);
            }
            if (!any) return null;
            if (headHere < 8) { on[Head] = false; for (int i = 0; i < sub.Length; i++) if (sub[i] == Head) sub[i] = Torso; }

            SkinnedMeshRenderer skin = rig.mainSkin;
            float k = ArmUtilities.Scale(rig);
            var half = new GameObject("iiMenu_Gore piece half") { layer = ToyPlayer.PropLayer };
            half.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            var box = half.AddComponent<BoxCollider>();
            box.center = torso.center;
            box.size = Vector3.Max(torso.size * 0.85f, Vector3.one * 0.04f);
            Ground.Setup(box, Walk);
            float armMass = Tuning.DummyUpperArmMass + Tuning.DummyForearmMass;
            float headMass = on[Head] ? Mathf.Max(0.5f, Tuning.DummyHeadMass * headHere / Mathf.Max(1f, headAll)) : 0f;
            int armCount = (on[LeftArm] ? 1 : 0) + (on[RightArm] ? 1 : 0);
            var body = half.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(5f, mass - armMass * armCount - headMass);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = Tuning.MaxSpin;
            body.solverIterations = Tuning.SolverIterations;
            body.solverVelocityIterations = Tuning.SolverVelocityIterations;

            SplitPiece torsoPiece = MeshSplit.Build(positions, submeshes, sub, Torso);
            GameObject root = SkinTo(rig, torsoPiece, positions, normals, uv, weights, new int[bones.Length], new[] { body }, fur);
            var all = new List<Rigidbody> { body };
            var limbs = new List<Limb>();
            int actor = ArmUtilities.ActorOf(rig);

            if (on[Head])
            {
                Vector3 centre = headSum / headHere;
                float reach = 0f;
                for (int i = 0; i < sub.Length; i++) if (sub[i] == Head) reach += (positions[i] - centre).magnitude;
                reach /= headHere;
                Rigidbody head = Ball(half.transform.TransformPoint(centre), 0.9f * reach, headMass);
                var neck = head.gameObject.AddComponent<CharacterJoint>();
                neck.connectedBody = body;
                neck.anchor = head.transform.InverseTransformPoint(ArmUtilities.Neck(rig));
                neck.axis = head.transform.InverseTransformDirection(rig.transform.up);
                neck.lowTwistLimit = new SoftJointLimit { limit = -Tuning.NeckTwist };
                neck.highTwistLimit = new SoftJointLimit { limit = Tuning.NeckTwist };
                neck.swing1Limit = neck.swing2Limit = new SoftJointLimit { limit = Tuning.NeckSwing };
                neck.enableProjection = true;
                Physics.IgnoreCollision(head.GetComponent<Collider>(), box, true);
                GameObject headRoot = SkinTo(rig, MeshSplit.Build(positions, submeshes, sub, Head), positions, normals, uv, weights, new int[bones.Length], new[] { head }, fur);
                headRoot.AddComponent<OwnedMesh>().Mesh = headRoot.GetComponent<MeshFilter>().sharedMesh;
                limbs.Add(new Limb { Root = headRoot, Links = new[] { head }, Joint = neck, Head = true, OnTorso = body.transform.InverseTransformPoint(ArmUtilities.Neck(rig)) });
                all.Add(head);
                if (headHere * 2 > headAll) Face(rig, head.transform);
                Wounds.Carry(actor, w => w == Part.Head, headRoot, new[] { head });
            }
            for (int s = 0; s < 2; s++)
            {
                if (!on[LeftArm + s]) continue;
                bool left = s == 0;
                float bent;
                Rigidbody[] arm = ArmLinks(rig, left, true, armMass, out bent);
                if (arm == null) continue;
                Transform upperBone, foreBone, handBone;
                ArmUtilities.ArmBones(rig, left, out upperBone, out foreBone, out handBone);
                var shoulder = arm[0].gameObject.AddComponent<CharacterJoint>();
                shoulder.connectedBody = body;
                shoulder.anchor = arm[0].transform.InverseTransformPoint(upperBone.position);
                shoulder.swing1Limit = shoulder.swing2Limit = new SoftJointLimit { limit = 80f };
                shoulder.lowTwistLimit = new SoftJointLimit { limit = -30f };
                shoulder.highTwistLimit = new SoftJointLimit { limit = 30f };
                shoulder.enableProjection = true;
                foreach (var l in arm) foreach (var o in all) Physics.IgnoreCollision(l.GetComponent<Collider>(), o.GetComponent<Collider>(), true);
                var linkOfBone = new int[bones.Length];
                for (int b = 0; b < bones.Length; b++) linkOfBone[b] = Limp.LinkOf(bones[b] != null ? bones[b].name : "", true);
                GameObject armRoot = SkinTo(rig, MeshSplit.Build(positions, submeshes, sub, LeftArm + s), positions, normals, uv, weights, linkOfBone, arm, fur);
                armRoot.AddComponent<OwnedMesh>().Mesh = armRoot.GetComponent<MeshFilter>().sharedMesh;
                limbs.Add(new Limb { Root = armRoot, Links = arm, Joint = shoulder, Left = left, OnTorso = body.transform.InverseTransformPoint(upperBone.position) });
                all.AddRange(arm);
                Wounds.Carry(actor, w => BodyState.IsArm(w) && BodyState.IsLeft(w) == left, armRoot, arm);
            }
            Wounds.Carry(actor, w => true, root, new[] { body });

            Rigidbody[] links = all.ToArray();
            foreach (var l in links) l.linearVelocity = velocity;
            Keep(root, root.GetComponent<MeshFilter>().sharedMesh, links, new[] { body });
            Ground.Arrive(CollidersOf(links));
            PieceLife life = root.GetComponent<PieceLife>();
            life.Limbs.AddRange(limbs);
            life.Fur = fur;
            life.Scale = k;
            Quaternion toLocal = Quaternion.Inverse(half.transform.rotation);
            life.LiesDown(toLocal * rig.transform.up, toLocal * rig.transform.forward);
            life.FallFlat(velocity);
            return half;
        }

        public sealed class Limb { public GameObject Root; public Rigidbody[] Links; public Joint Joint; public bool Head, Left; public Vector3 OnTorso; }

        public static bool TearLimb(Rigidbody held, out Vector3 at, out Part what)
        {
            at = held != null ? held.position : Vector3.zero;
            what = Part.Left;
            PieceLife half = LifeOf(held);
            Limb limb = half != null ? half.LimbOf(held) : null;
            if (limb == null) return false;
            Rigidbody torso = half.Bodies[0];
            at = limb.Joint != null ? limb.Joint.transform.TransformPoint(limb.Joint.anchor) : limb.Links[0].position;
            what = limb.Head ? Part.Head : BodyState.Arm(limb.Left);
            if (limb.Joint != null) Object.Destroy(limb.Joint);
            half.Limbs.Remove(limb);
            half.Drop(limb.Links);
            var life = limb.Root.AddComponent<PieceLife>();
            life.Init(limb.Root.GetComponent<MeshFilter>().sharedMesh, limb.Links, limb.Links);
            life.Fur = half.Fur;
            life.Scale = half.Scale;
            life.Victim = half.Victim;
            foreach (var b in limb.Links)
            {
                b.GetComponent<PieceLink>().Life = life;
                b.GetComponent<Impact>().Piece = life;
            }
            Add(limb.Root);
            half.Wake();

            float k = half.Scale;
            Vector3 outOfHalf = (torso.transform.TransformPoint(limb.OnTorso) - torso.worldCenterOfMass).normalized;
            Blood.TornLoose(torso.transform, limb.Links[0].transform, at, outOfHalf, k);
            return true;
        }

        public static int LimbPull(Rigidbody left, Rigidbody right)
        {
            PieceLife a = LifeOf(left), b = LifeOf(right);
            if (a == null || a != b) return -1;
            if (a.IsTorso(left) && a.LimbOf(right) != null) return 1;
            if (a.IsTorso(right) && a.LimbOf(left) != null) return 0;
            return -1;
        }

        static PieceLife LifeOf(Rigidbody body)
        {
            PieceLink link = body != null ? body.GetComponent<PieceLink>() : null;
            return link != null ? link.Life : null;
        }

        static Rigidbody Ball(Vector3 at, float radius, float mass)
        {
            var go = new GameObject("iiMenu_Gore piece head") { layer = ToyPlayer.PropLayer };
            go.transform.position = at;
            var c = go.AddComponent<SphereCollider>();
            c.radius = Mathf.Max(0.02f, radius);
            Ground.Setup(c, Walk);
            var r = go.AddComponent<Rigidbody>();
            r.mass = mass;
            r.solverIterations = Tuning.SolverIterations;
            r.solverVelocityIterations = Tuning.SolverVelocityIterations;
            r.linearDamping = 0.05f;
            r.angularDamping = 0.6f;
            r.maxAngularVelocity = Tuning.MaxSpin;
            r.maxDepenetrationVelocity = 1f;
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return r;
        }

        static bool OnArm(string bone) => (bone.Contains(".L") || bone.Contains(".R")) && !bone.StartsWith("shoulder");

        static Collider[] CollidersOf(Rigidbody[] bodies)
        {
            var c = new Collider[bodies.Length];
            for (int i = 0; i < c.Length; i++) c[i] = bodies[i].GetComponent<Collider>();
            return c;
        }

        static Rigidbody[] ArmLinks(VRRig rig, bool left, bool whole, float mass, out float bent)
        {
            bent = 0f;
            Transform upperBone, foreBone, handBone;
            ArmUtilities.ArmBones(rig, left, out upperBone, out foreBone, out handBone);
            if (upperBone == null || foreBone == null || handBone == null) return null;
            float k = ArmUtilities.Scale(rig);
            Vector3 u = upperBone.position, f = foreBone.position, h = handBone.position;
            Vector3 tip = h + (h - f).normalized * (Tuning.HandLength * k);
            Vector3[] points = whole ? new[] { u, f, h, tip } : new[] { f, h, tip };
            float[] share = whole ? new[] { Tuning.UpperShare, Tuning.ForeShare, Tuning.HandShare }
                                  : new[] { Tuning.ForeShare / (Tuning.ForeShare + Tuning.HandShare), Tuning.HandShare / (Tuning.ForeShare + Tuning.HandShare) };
            float[] radius = whole ? new[] { Tuning.UpperArmRadius, Tuning.ForearmRadius, Tuning.ForearmRadius * 0.8f }
                                   : new[] { Tuning.ForearmRadius, Tuning.ForearmRadius * 0.8f };
            int count = points.Length - 1;
            var links = new Rigidbody[count];
            for (int i = 0; i < count; i++) links[i] = Link(points[i], points[i + 1], radius[i] * k, mass * share[i]);
            for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                    Physics.IgnoreCollision(links[i].GetComponent<Collider>(), links[j].GetComponent<Collider>(), true);

            if (whole)
            {
                Vector3 upperDir = f - u, foreDir = h - f, axis = Vector3.Cross(upperDir, foreDir);
                bent = Vector3.Angle(upperDir, foreDir);
                if (bent < 10f || axis.sqrMagnitude < 1e-8f) { axis = Vector3.Cross(upperDir, rig.transform.forward); bent = 0f; }
                if (axis.sqrMagnitude < 1e-8f) axis = rig.transform.right;
                float low, high;
                Limp.ElbowLimits(bent, out low, out high);
                JoinLinks(links[1], links[0], f, -axis.normalized, low, high, 3f);
                JoinLinks(links[2], links[1], h, (h - f).normalized, -Tuning.WristTwist, Tuning.WristTwist, Tuning.WristSwing);
            }
            else JoinLinks(links[1], links[0], h, (h - f).normalized, -Tuning.WristTwist, Tuning.WristTwist, Tuning.WristSwing);
            return links;
        }

        static GameObject SkinTo(VRRig rig, SplitPiece piece, Vector3[] positions, Vector3[] normals, Vector2[] uv, BoneWeight[] weights, int[] linkOfBone, Rigidbody[] links, Color fur)
        {
            SkinnedMeshRenderer skin = rig.mainSkin;
            int count = links.Length;
            Material[] materials;
            Mesh mesh = BuildMesh(skin, piece, positions, normals, uv, out materials);
            var root = new GameObject("iiMenu_Gore piece") { layer = ToyPlayer.PropLayer };
            root.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            foreach (var l in links) l.transform.SetParent(root.transform, true);

            var skinWeights = new BoneWeight[mesh.vertexCount];
            for (int i = 0; i < piece.Vertices.Length; i++) skinWeights[i] = Merge(weights[piece.Vertices[i]], linkOfBone, count);
            for (int i = piece.Vertices.Length; i < skinWeights.Length; i++)
            {
                Vector3 p = root.transform.TransformPoint(piece.CapVertices[i - piece.Vertices.Length]);
                int best = 0;
                for (int l = 1; l < count; l++)
                    if ((links[l].position - p).sqrMagnitude < (links[best].position - p).sqrMagnitude) best = l;
                skinWeights[i] = new BoneWeight { boneIndex0 = best, weight0 = 1f };
            }
            var binds = new Matrix4x4[count];
            var linkTransforms = new Transform[count];
            for (int l = 0; l < count; l++)
            {
                linkTransforms[l] = links[l].transform;
                binds[l] = links[l].transform.worldToLocalMatrix * root.transform.localToWorldMatrix;
            }
            mesh.boneWeights = skinWeights;
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            Tint(skin, renderer);
            Fur(renderer, materials.Length - 1, fur);
            root.AddComponent<LimpSkin>().Init(mesh, linkTransforms, skinWeights, binds);
            Stains.Share(rig, root, mesh);
            return root;
        }

        static Rigidbody Link(Vector3 from, Vector3 to, float radius, float mass)
        {
            var go = new GameObject("iiMenu_Gore piece link") { layer = ToyPlayer.PropLayer };
            Vector3 axis = to - from;
            go.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector3.down));
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = Mathf.Max(radius * 2f, axis.magnitude + radius);
            Ground.Setup(c, Walk);
            var r = go.AddComponent<Rigidbody>();
            r.mass = Mathf.Max(0.05f, mass);
            r.solverIterations = Tuning.SolverIterations;
            r.solverVelocityIterations = Tuning.SolverVelocityIterations;
            r.linearDamping = 0.05f;
            r.angularDamping = 0.6f;
            r.maxAngularVelocity = Tuning.MaxSpin;
            r.maxDepenetrationVelocity = 1f;
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return r;
        }

        static void JoinLinks(Rigidbody child, Rigidbody parent, Vector3 at, Vector3 axis, float low, float high, float swing)
        {
            var j = child.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.anchor = child.transform.InverseTransformPoint(at);
            j.axis = child.transform.InverseTransformDirection(axis);
            Vector3 side = Vector3.Cross(axis, child.transform.up);
            j.swingAxis = child.transform.InverseTransformDirection(side.sqrMagnitude > 1e-8f ? side.normalized : child.transform.right);
            j.lowTwistLimit = new SoftJointLimit { limit = low };
            j.highTwistLimit = new SoftJointLimit { limit = high };
            j.swing1Limit = new SoftJointLimit { limit = swing };
            j.swing2Limit = new SoftJointLimit { limit = swing };
            j.enableProjection = true;
        }

        static float[] mergeSum = new float[8];
        static readonly int[] mergeOrder = new int[3];

        static BoneWeight Merge(BoneWeight w, int[] linkOfBone, int count)
        {
            if (mergeSum.Length < count) mergeSum = new float[count];
            float[] sum = mergeSum;
            System.Array.Clear(sum, 0, count);
            Add(sum, linkOfBone, w.boneIndex0, w.weight0);
            Add(sum, linkOfBone, w.boneIndex1, w.weight1);
            Add(sum, linkOfBone, w.boneIndex2, w.weight2);
            Add(sum, linkOfBone, w.boneIndex3, w.weight3);
            int kept = 0;
            float total = 0f;
            for (int l = 0; l < count; l++)
            {
                if (sum[l] <= 0f) continue;
                int at = kept < 3 ? kept++ : 3;
                while (at > 0 && sum[mergeOrder[at - 1]] < sum[l]) { if (at < 3) mergeOrder[at] = mergeOrder[at - 1]; at--; }
                if (at < 3) mergeOrder[at] = l;
            }
            for (int i = 0; i < kept; i++) total += sum[mergeOrder[i]];
            if (kept == 0 || total <= 0f) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            var r = new BoneWeight { boneIndex0 = mergeOrder[0], weight0 = sum[mergeOrder[0]] / total };
            if (kept > 1) { r.boneIndex1 = mergeOrder[1]; r.weight1 = sum[mergeOrder[1]] / total; }
            if (kept > 2) { r.boneIndex2 = mergeOrder[2]; r.weight2 = sum[mergeOrder[2]] / total; }
            return r;
        }

        static void Add(float[] sum, int[] linkOfBone, int bone, float weight)
        {
            if (weight > 0f && bone >= 0 && bone < linkOfBone.Length) sum[linkOfBone[bone]] += weight;
        }

        public static void Tint(Renderer from, Renderer to)
        {
            if (from == null || !from.HasPropertyBlock()) return;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < from.sharedMaterials.Length && i < to.sharedMaterials.Length; i++)
            {
                from.GetPropertyBlock(block, i);
                if (!block.isEmpty) to.SetPropertyBlock(block, i);
            }
        }

        static void Keep(GameObject root, Mesh mesh, Rigidbody[] bodies, Rigidbody[] links)
        {
            var life = root.AddComponent<PieceLife>();
            life.Init(mesh, bodies, links);
            foreach (var b in bodies)
            {
                b.gameObject.AddComponent<PieceLink>().Life = life;
                b.gameObject.AddComponent<Impact>().Piece = life;
                b.gameObject.AddComponent<GroundDrag>();
            }
            Add(root);
        }

        static void Add(GameObject root)
        {
            alive.Enqueue(root);
            for (int i = alive.Count; i > 0 && alive.Count > MostPieces; i--)
            {
                GameObject oldest = alive.Dequeue();
                if (oldest == null) continue;
                if (oldest.GetComponent<PieceLife>().Held()) alive.Enqueue(oldest);
                else Object.Destroy(oldest);
            }
        }

        public static void ClearPieces()
        {
            while (alive.Count > 0) { var go = alive.Dequeue(); if (go != null) Object.Destroy(go); }
        }

        public static void Own(GameObject piece, int victim)
        {
            PieceLife life = piece.GetComponentInParent<PieceLife>();
            if (life != null) life.Victim = victim;
        }

        public static void ClearOf(int victim)
        {
            for (int i = alive.Count; i > 0; i--)
            {
                GameObject root = alive.Dequeue();
                if (root == null) continue;
                if (root.GetComponent<PieceLife>().Victim == victim) Object.Destroy(root);
                else alive.Enqueue(root);
            }
        }

        public static bool Nearest(Vector3 a, Vector3 b, float reach, out Rigidbody body, out Vector3 at, out bool second)
        {
            body = null; at = a; second = false;
            float best = reach;
            foreach (var root in alive)
            {
                PieceLife life = root != null ? root.GetComponent<PieceLife>() : null;
                if (life == null) continue;
                foreach (var r in life.Bodies)
                {
                    Collider c = r != null ? r.GetComponent<Collider>() : null;
                    if (c == null) continue;
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 p = i == 0 ? a : b, q = c.ClosestPoint(p);
                        float d = Vector3.Distance(p, q);
                        if (d < best) { best = d; body = r; at = q; second = i == 1; }
                    }
                }
            }
            return body != null;
        }

        public static Rigidbody[] BodiesOf(Rigidbody body)
        {
            PieceLink link = body != null ? body.GetComponent<PieceLink>() : null;
            return link != null && link.Life != null ? link.Life.Bodies : new[] { body };
        }

        public static float MassOf(Rigidbody body)
        {
            float m = 0f;
            foreach (var r in BodiesOf(body)) if (r != null) m += r.mass;
            return m;
        }

        public static void Wake(Rigidbody body)
        {
            PieceLink link = body != null ? body.GetComponent<PieceLink>() : null;
            if (link != null && link.Life != null) link.Life.Wake();
        }

        public static Vector3 Throw(Rigidbody body, Vector3 hand)
        {
            PieceLink link = body != null ? body.GetComponent<PieceLink>() : null;
            if (link == null || link.Life == null) return Vector3.zero;
            link.Life.Wake();
            RaycastHit hit;
            Vector3 centre = body.worldCenterOfMass, shift = Vector3.zero;
            if (Physics.Linecast(hand, centre, out hit, Walk, QueryTriggerInteraction.Ignore)) shift = hit.point + hit.normal * Tuning.WallGap - centre;
            foreach (var r in link.Life.Bodies)
            {
                if (r == null) continue;
                r.position += shift;
                r.linearVelocity = Limp.Throw(r.linearVelocity);
            }
            Vector3 v = body.linearVelocity;
            link.Life.FallFlat(v);
            return v;
        }

        public static void SetBodyHidden(VRRig rig, bool hide)
        {
            List<Renderer> list;
            bool has = hiddenBodies.TryGetValue(rig, out list);
            if (hide == has) return;
            if (hide)
            {
                list = new List<Renderer>();
                Transform body = rig.mainSkin != null ? rig.mainSkin.transform.parent : rig.transform;
                foreach (var r in body.GetComponentsInChildren<Renderer>(false))
                    if (!r.forceRenderingOff) { r.forceRenderingOff = true; list.Add(r); }
                hiddenBodies[rig] = list;
            }
            else
            {
                foreach (var r in list) if (r != null) r.forceRenderingOff = false;
                hiddenBodies.Remove(rig);
            }
        }

        public static void Forget(VRRig rig)
        {
            cuts.Remove(rig);
            hiddenBodies.Remove(rig);
        }

        public static void Clear()
        {
            cuts.Clear();
            foreach (var kv in hiddenBodies) foreach (var r in kv.Value) if (r != null) r.forceRenderingOff = false;
            hiddenBodies.Clear();
            while (alive.Count > 0) { var go = alive.Dequeue(); if (go != null) Object.Destroy(go); }
        }
    }

    public sealed class PieceLink : MonoBehaviour { public PieceLife Life; }

    public sealed class LimpSkin : MonoBehaviour
    {
        public Transform[] Links;
        Mesh mesh;
        Vector3[] rest, restNormals, now, nowNormals;
        BoneWeight[] weights;
        Matrix4x4[] binds, m;
        Vector3[] lastPos;
        Quaternion[] lastRot;

        public void Init(Mesh target, Transform[] links, BoneWeight[] w, Matrix4x4[] bindposes)
        {
            mesh = target; Links = links; weights = w; binds = bindposes;
            rest = mesh.vertices; restNormals = mesh.normals;
            now = new Vector3[rest.Length]; nowNormals = new Vector3[rest.Length];
            m = new Matrix4x4[links.Length];
            lastPos = new Vector3[links.Length]; lastRot = new Quaternion[links.Length];
            for (int l = 0; l < links.Length; l++) lastPos[l] = new Vector3(float.NaN, 0f, 0f);
        }

        bool Moved()
        {
            bool moved = false;
            for (int l = 0; l < Links.Length; l++)
            {
                if (Links[l] == null) continue;
                Vector3 p = Links[l].position; Quaternion q = Links[l].rotation;
                if (!((p - lastPos[l]).sqrMagnitude < 1e-8f) || Quaternion.Angle(q, lastRot[l]) > 0.05f) { moved = true; lastPos[l] = p; lastRot[l] = q; }
            }
            return moved;
        }

        void LateUpdate()
        {
            if (!Moved()) return;
            Matrix4x4 toRoot = transform.worldToLocalMatrix;
            for (int l = 0; l < Links.Length; l++) m[l] = Links[l] != null ? toRoot * Links[l].localToWorldMatrix * binds[l] : Matrix4x4.identity;
            for (int i = 0; i < rest.Length; i++)
            {
                BoneWeight w = weights[i];
                Vector3 v = rest[i], n = restNormals[i];
                Vector3 p = m[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0, d = m[w.boneIndex0].MultiplyVector(n) * w.weight0;
                if (w.weight1 > 0f) { p += m[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1; d += m[w.boneIndex1].MultiplyVector(n) * w.weight1; }
                if (w.weight2 > 0f) { p += m[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2; d += m[w.boneIndex2].MultiplyVector(n) * w.weight2; }
                now[i] = p;
                nowNormals[i] = d;
            }
            mesh.vertices = now;
            mesh.normals = nowNormals;
            mesh.RecalculateBounds();
        }
    }

    public sealed class PieceLife : MonoBehaviour
    {
        const float SampleEvery = 0.5f;

        public Rigidbody[] Bodies { get; private set; }
        public readonly List<Pieces.Limb> Limbs = new List<Pieces.Limb>();
        public Color Fur;
        public float Scale = 1f;
        public int Victim;
        Rigidbody[] links;

        public bool IsTorso(Rigidbody b) => b != null && Limbs.Count > 0 && Bodies.Length > 0 && b == Bodies[0];

        public Pieces.Limb LimbOf(Rigidbody b)
        {
            foreach (var l in Limbs) if (System.Array.IndexOf(l.Links, b) >= 0) return l;
            return null;
        }

        public void Drop(Rigidbody[] gone)
        {
            var kept = new List<Rigidbody>();
            foreach (var b in Bodies) if (System.Array.IndexOf(gone, b) < 0) kept.Add(b);
            Bodies = kept.ToArray();
            positions.Clear();
            turns.Clear();
        }
        Mesh mesh;
        float nextSample, born;
        bool frozen;
        readonly Queue<Vector3[]> positions = new Queue<Vector3[]>();
        readonly Queue<Quaternion[]> turns = new Queue<Quaternion[]>();

        public void Init(Mesh m, Rigidbody[] bodies, Rigidbody[] separate)
        {
            mesh = m;
            Bodies = bodies;
            links = separate;
            born = Time.time;
        }

        Vector3 along, facing, pushed;
        float flatUntil = -1f;

        public void LiesDown(Vector3 localAlong, Vector3 localFacing) { along = localAlong; facing = localFacing; }

        public void FallFlat(Vector3 push)
        {
            if (along == Vector3.zero) return;
            pushed = push;
            flatUntil = Time.time + Tuning.FlatSeconds;
        }

        public bool Held()
        {
            foreach (var b in Bodies) if (HandHold.Holds(b)) return true;
            return false;
        }

        void FixedUpdate()
        {
            if (flatUntil < 0f) return;
            Rigidbody b = Bodies[0];
            if (Time.time > flatUntil || b == null || b.isKinematic) { flatUntil = -1f; return; }
            if (Held()) return;
            b.angularVelocity = Limp.FlatSpin(b.rotation * along, pushed, b.rotation * facing);
        }

        public void Wake()
        {
            positions.Clear();
            turns.Clear();
            if (!frozen) return;
            frozen = false;
            foreach (var b in Bodies) if (b != null) b.isKinematic = false;
        }

        void Update()
        {
            float now = Time.time;
            if (Held()) Wake();
            else if (!frozen && now >= nextSample) Sample(now);
        }

        void Sample(float now)
        {
            nextSample = now + SampleEvery;
            if (Bodies[0] != null && ToyPlayer.Ready && ToyPlayer.Head.y - Bodies[0].position.y > Tuning.LostBelow) { Destroy(gameObject); return; }
            var p = new Vector3[Bodies.Length];
            var q = new Quaternion[Bodies.Length];
            for (int i = 0; i < Bodies.Length; i++) if (Bodies[i] != null) { p[i] = Bodies[i].position; q[i] = Bodies[i].rotation; }
            positions.Enqueue(p);
            turns.Enqueue(q);
            int span = Mathf.RoundToInt(Tuning.SettleSeconds / SampleEvery);
            if (positions.Count <= span) return;
            Vector3[] p0 = positions.Dequeue();
            Quaternion[] q0 = turns.Dequeue();
            for (int i = 0; i < Bodies.Length; i++)
                if (Bodies[i] != null && !Limp.Still(Vector3.Distance(p0[i], p[i]), Quaternion.Angle(q0[i], q[i]))) return;
            frozen = true;
            foreach (var b in Bodies) if (b != null) b.isKinematic = true;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (links != null) foreach (var l in links) if (l != null) Destroy(l.gameObject);
            foreach (var l in Limbs) if (l.Root != null) Destroy(l.Root);
        }
    }

    public sealed class OwnedMesh : MonoBehaviour
    {
        public Mesh Mesh;
        void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }
}
