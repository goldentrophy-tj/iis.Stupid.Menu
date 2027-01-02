/*
 * ii's Stupid Menu  Modules/Classes/Props/ToolPlan.cs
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
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Props
{
    // Sent and saved as numbers, so only add new ones at the end
    public enum ToolKind : byte { Plank, Beam, Plate, Block, Pole, Ramp, Wheel, Thruster, Balloon, Seat }

    /// <summary>What a machine is made of. The same bytes are sent to others and saved to a file.</summary>
    public sealed class ToolPlan
    {
        public const int MostParts = 30, MostRopes = 12, LargestSize = 4000;
        public const byte World = 255;
        private const byte Version = 1;
        private const float Widest = 60f, Reach = 20f;

        /// <summary>Parts that are welded together are one body.</summary>
        public sealed class Body
        {
            public Vector3 position, velocity, spin;
            public Quaternion rotation = Quaternion.identity;
            public bool frozen;
        }

        public sealed class Part
        {
            public ToolKind kind;
            public byte body;
            public Vector3 position;
            public Quaternion rotation = Quaternion.identity;
        }

        /// <summary>A rope, or the axle that holds a wheel. b is the wheel, and World for a rope to the map.</summary>
        public sealed class Link
        {
            public bool rope;
            public byte a, b;
            public Vector3 atA, atB;
            public float length;
        }

        public readonly List<Body> bodies = new List<Body>();
        public readonly List<Part> parts = new List<Part>();
        public readonly List<Link> links = new List<Link>();

        public int Ropes => links.Count(link => link.rope);
        public bool IsWheel(int body) => links.Any(link => !link.rope && link.b == body);

        public void Write(BinaryWriter writer)
        {
            writer.Write(Version);
            writer.Write((byte)bodies.Count);
            foreach (Body body in bodies)
            {
                ToyNet.Write(writer, body.position);
                ToyNet.Write(writer, body.rotation);
                writer.Write(body.frozen);
            }
            writer.Write((byte)parts.Count);
            foreach (Part part in parts)
            {
                writer.Write((byte)part.kind);
                writer.Write(part.body);
                ToyNet.SmallVector(writer, part.position);
                ToyNet.Write(writer, part.rotation);
            }
            writer.Write((byte)links.Count);
            foreach (Link link in links)
            {
                writer.Write(link.rope);
                writer.Write(link.a);
                writer.Write(link.b);
                ToyNet.SmallVector(writer, link.atA);
                ToyNet.Write(writer, link.atB);
                ToyNet.Small(writer, link.length);
            }
        }

        private static InvalidDataException Bad(string what) => new InvalidDataException($"Bad {what} in a machine");

        private static Vector3 Close(Vector3 point, float reach) => point.sqrMagnitude <= reach * reach ? point : throw Bad("place");

        /// <summary>Reads one from a friend or a file. Throws when anything in it can not be.</summary>
        public static ToolPlan Read(BinaryReader reader)
        {
            if (reader.ReadByte() != Version)
                throw Bad("version");
            ToolPlan plan = new ToolPlan();
            int count = reader.ReadByte();
            if (count > MostParts)
                throw Bad("body count");
            for (int i = 0; i < count; i++)
            {
                Body body = new Body { position = ToyNet.ReadPoint(reader), rotation = ToyNet.ReadRotation(reader), frozen = reader.ReadBoolean() };
                if (i > 0)
                    Close(body.position - plan.bodies[0].position, Widest);
                plan.bodies.Add(body);
            }

            count = reader.ReadByte();
            if (count > MostParts || count < plan.bodies.Count)
                throw Bad("part count");
            bool[] used = new bool[plan.bodies.Count];
            for (int i = 0; i < count; i++)
            {
                Part part = new Part { kind = (ToolKind)reader.ReadByte(), body = reader.ReadByte(), position = Close(ToyNet.ReadSmall(reader), Reach), rotation = ToyNet.ReadRotation(reader) };
                if (part.kind > ToolKind.Seat || part.body >= plan.bodies.Count)
                    throw Bad("part");
                used[part.body] = true;
                plan.parts.Add(part);
            }
            if (used.Contains(false))
                throw Bad("empty body");

            count = reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                Link link = new Link { rope = reader.ReadBoolean(), a = reader.ReadByte(), b = reader.ReadByte(), atA = Close(ToyNet.ReadSmall(reader), Reach), atB = ToyNet.ReadPoint(reader), length = ToyNet.ReadNumber(reader, 0f, Widest) };
                if (link.a >= plan.bodies.Count || link.a == link.b || link.b >= plan.bodies.Count && !(link.rope && link.b == World) || !link.rope && plan.IsWheel(link.b))
                    throw Bad("link");
                if (link.b != World)
                    Close(link.atB, Reach);
                plan.links.Add(link);
            }
            if (plan.Ropes > MostRopes)
                throw Bad("rope count");
            return plan;
        }

        public Vector3 PointA(Link link) => bodies[link.a].position + bodies[link.a].rotation * link.atA;
        public Vector3 PointB(Link link) => link.b == World ? link.atB : bodies[link.b].position + bodies[link.b].rotation * link.atB;

        /// <summary>Every body that hangs together with this one.</summary>
        public HashSet<int> Together(int body)
        {
            HashSet<int> found = new HashSet<int> { body };
            bool more = true;
            while (more)
            {
                more = false;
                foreach (Link link in links)
                    if (link.b != World && found.Contains(link.a) != found.Contains(link.b))
                        more = found.Add(link.a) | found.Add(link.b);
            }
            return found;
        }

        // Removing one from the middle does not split the rest: what was welded stays one body
        public void RemovePart(int index)
        {
            Part part = parts[index];
            float reach = ToolMachine.Size(part.kind).magnitude * 0.5f + 0.03f;
            parts.RemoveAt(index);
            bool empty = parts.All(one => one.body != part.body);
            links.RemoveAll(link => (link.a == part.body && (empty || (link.atA - part.position).magnitude < reach && !parts.Any(one => one.body == part.body && ToolMachine.Inside(one, link.atA))))
                || (link.b == part.body && (empty || part.kind == ToolKind.Wheel && !link.rope || (link.atB - part.position).magnitude < reach && !parts.Any(one => one.body == part.body && ToolMachine.Inside(one, link.atB)))));
            if (empty)
                RemoveBody(part.body);
        }

        private void RemoveBody(int index)
        {
            bodies.RemoveAt(index);
            foreach (Part part in parts)
                if (part.body > index)
                    part.body--;
            foreach (Link link in links)
            {
                if (link.a > index)
                    link.a--;
                if (link.b > index && link.b != World)
                    link.b--;
            }
        }

        /// <summary>Makes two bodies one, as they stand. A wheel has to keep turning, so it can not be welded into something else.</summary>
        public bool Weld(int a, int b)
        {
            if (a == b)
                return false;
            if (IsWheel(b))
                (a, b) = (b, a);
            if (IsWheel(b))
                return false;
            Body to = bodies[a], from = bodies[b];
            Quaternion back = Quaternion.Inverse(to.rotation);
            Vector3 Place(Vector3 local) => back * (from.position + from.rotation * local - to.position);
            if (parts.Any(part => part.body == b && Place(part.position).magnitude > Reach))
                return false;
            foreach (Part part in parts)
                if (part.body == b)
                    (part.position, part.rotation, part.body) = (Place(part.position), back * from.rotation * part.rotation, (byte)a);
            foreach (Link link in links)
            {
                if (link.a == b)
                    (link.a, link.atA) = ((byte)a, Place(link.atA));
                if (link.b == b)
                    (link.b, link.atB) = ((byte)a, Place(link.atB));
            }
            links.RemoveAll(link => link.a == link.b);
            to.frozen |= from.frozen;
            RemoveBody(b);
            return true;
        }

        /// <summary>Moves all of it, like for loading it in front of you.</summary>
        public void Shift(Vector3 from, Vector3 to, Quaternion turn)
        {
            foreach (Body body in bodies)
            {
                body.position = to + turn * (body.position - from);
                body.rotation = turn * body.rotation;
            }
            foreach (Link link in links)
                if (link.b == World)
                    link.atB = to + turn * (link.atB - from);
        }
    }
}
