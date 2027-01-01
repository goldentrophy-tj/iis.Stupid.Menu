/*
 * ii's Stupid Menu  Modules/Classes/OwnedAssets.cs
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

using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    // Unity never frees materials, meshes or render textures with the object that used them
    public class OwnedAssets : MonoBehaviour
    {
        private readonly List<Object> assets = new List<Object>();

        // Private so that an Instantiate copy never destroys materials it shares with the original
        private bool primitive;

        public static void Track(GameObject owner, Object asset)
        {
            if (!owner.TryGetComponent(out OwnedAssets owned))
                owned = owner.AddComponent<OwnedAssets>();

            if (!owned.assets.Contains(asset))
                owned.assets.Add(asset);
        }

        public static void TrackPrimitive(GameObject owner)
        {
            Track(owner, owner.GetComponent<Renderer>().sharedMaterial);
            owner.GetComponent<OwnedAssets>().primitive = true;
        }

        public void OnDestroy()
        {
            // A primitive given a shared material gets a fresh copy the next time .material is read
            if (primitive && TryGetComponent(out Renderer renderer))
                foreach (Material material in renderer.sharedMaterials)
                    if (material != null && material.name.EndsWith("(Instance)"))
                        Destroy(material);

            foreach (Object asset in assets)
                if (asset != null)
                    Destroy(asset);
        }
    }
}
