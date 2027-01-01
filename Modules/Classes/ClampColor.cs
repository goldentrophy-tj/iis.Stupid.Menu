/*
 * ii's Stupid Menu  Modules/Classes/ClampColor.cs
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

using iiMenu.Frontend.Colors;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    public class ClampColor : MonoBehaviour
    {
        public void Start()
        {
            targetRenderer.gameObject.GetComponent<ObjectColors>()?.Start();

            gameObjectRenderer = GetComponent<Renderer>();
            Update();
        }

        public void Update()
        {
            if (!readTransparency)
            {
                // Missing while a button is mid-click, so it is looked up again next frame until the colors are attached
                ObjectColors source = targetRenderer.GetComponent<ObjectColors>();
                if (source != null && source.colors != null)
                {
                    themeTransparent = source.colors.transparent;
                    readTransparency = true;
                }
            }

            if (gameObjectRenderer.enabled == themeTransparent)
                gameObjectRenderer.enabled = !themeTransparent;

            Material sourceMaterial = targetRenderer.sharedMaterial, ownMaterial = gameObjectRenderer.sharedMaterial;
            if (ownMaterial.shader != sourceMaterial.shader || ownMaterial.renderQueue != sourceMaterial.renderQueue)
            {
                if (copy != null)
                    Destroy(copy);

                gameObjectRenderer.sharedMaterial = ownMaterial = copy = new Material(sourceMaterial);
            }

            Texture texture = sourceMaterial.mainTexture, ownTexture = ownMaterial.mainTexture;
            if (texture != null && ownTexture != texture)
                ownMaterial.mainTexture = ownTexture = texture;

            if (ownTexture != null)
            {
                ownMaterial.mainTextureOffset = sourceMaterial.mainTextureOffset;
                ownMaterial.mainTextureScale = sourceMaterial.mainTextureScale;
            }

            ownMaterial.color = sourceMaterial.color;
        }

        public void OnDestroy()
        {
            if (copy != null)
                Destroy(copy);
        }

        private bool readTransparency, themeTransparent;
        private Material copy;

        public Renderer gameObjectRenderer;
        public Renderer targetRenderer;
    }
}
