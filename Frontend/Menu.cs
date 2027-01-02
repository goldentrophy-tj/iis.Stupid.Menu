/*
 * ii's Stupid Menu  Frontend/Menu.cs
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

using iiMenu.Modules.Classes;
using HarmonyLib;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.Random;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Modules.Manager;
using ButtonCollider = iiMenu.Frontend.Classes.ButtonCollider;
using MenuParticleNetwork = iiMenu.Frontend.Classes.Themes.MenuParticleNetwork;
using MenuCircleLayout = iiMenu.Frontend.Classes.Layouts.MenuCircleLayout;
using MenuRetroTheme = iiMenu.Frontend.Classes.Themes.MenuRetroTheme;
using RetroStyle = iiMenu.Frontend.Classes.Themes.RetroStyle;
using MenuSeasonalDecor = iiMenu.Frontend.Classes.Themes.MenuSeasonalDecor;
using MenuScrollbar = iiMenu.Frontend.Classes.MenuScrollbar;
using MenuSlider = iiMenu.Frontend.Classes.MenuSlider;
using MenuSnow = iiMenu.Frontend.Classes.Themes.MenuSnow;
using MenuTopographic = iiMenu.Frontend.Classes.Themes.MenuTopographic;
using Season = iiMenu.Frontend.Classes.Themes.Season;
using Random = UnityEngine.Random;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Frontend
{
    public static class Menu
    {
        public static GameObject CreateMenu()
        {
            Modules.Categories.Settings.EnsureRetroFont();

            lastRenderButtons = null;
            builtSignature = null;

            if (clickGUI)
            {
                menu = dropdownMenu ? Libraries.Interface.DropdownMenu.CreateMenuObject() : xboxGuideMenu ? Libraries.Interface.XboxGuide.CreateMenuObject() : imGuiMenu ? Libraries.Interface.ImGuiLoader.CreateMenuObject() : lmaoboxMenu ? Libraries.Interface.LmaoboxUI.CreateMenuObject() : gamesenseMenu ? Libraries.Interface.GameSenseUI.CreateMenuObject() : LoadObject<GameObject>("ClickGUI");
                menuLayout = null;
                menu.transform.localScale *= (menuScale * (scaleWithPlayer ? References.Player.scale : 1f));

                if (!imGuiMenu && !xboxGuideMenu && !dropdownMenu && !lmaoboxMenu && !gamesenseMenu)
                    Modules.Categories.Settings.InitializeClickGUI();

                RecenterMenu();

                return menu;
            }

            menu = GameObject.CreatePrimitive(PrimitiveType.Cube);

            UnityEngine.Object.Destroy(menu.GetComponent<BoxCollider>());
            UnityEngine.Object.Destroy(menu.GetComponent<Renderer>());

            menu.transform.localScale = Vector3.one;

            menuLayout = new GameObject("Layout").transform;
            menuLayout.SetParent(menu.transform, false);
            menuLayout.localRotation = MenuLayoutRotation;
            menuLayout.localScale = new Vector3(0.1f * menuThickness, 0.3f, 0.3825f);

            // Thickness scales the whole layout (background, buttons, outlines) about the front of the background, so the front stays put
            menuLayout.localPosition = MenuLayoutRotation * new Vector3(0.055f * (1f - menuThickness), 0f, 0f);

            if (annoyingMode)
            {
                menuLayout.localScale = new Vector3(0.1f * menuThickness, Random.Range(10f, 40f) / 100f, 0.3825f);
                backgroundColor = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };

                buttonColors[0] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
                buttonColors[1] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };

                textColors[0] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
                textColors[1] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
                textColors[2] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
            }

            /*
            if (themeType == 6)
            {
                GameObject coneBackground = LoadObject<GameObject>("Cone");

                coneBackground.transform.parent = menuLayout;
                coneBackground.transform.localPosition = Vector3.zero;
                coneBackground.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            }
            else
            {
            */
            menuBackground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(menuBackground.GetComponent<BoxCollider>());
            if (menuShape > 0)
                menuBackground.GetComponent<MeshFilter>().sharedMesh = GetMenuShapeMesh(menuShape);

            Mesh backdropMesh = templateBackdrop != null ? LoadBackdropMesh(templateBackdrop, templateBackdropFlip) : null;
            if (backdropMesh != null)
                menuBackground.GetComponent<MeshFilter>().sharedMesh = backdropMesh;

            menuBackground.transform.parent = menuLayout;
            menuBackground.transform.localPosition = new Vector3(0.50f, 0f, 0f);
            menuBackground.transform.localRotation = Quaternion.identity;

            menuBackground.transform.localScale = thinMenu ? new Vector3(0.1f, 1f, 1f) : new Vector3(0.1f, 1.5f, 1f);

            if (DoubleMenuActive)
                menuBackground.transform.localScale += new Vector3(0f, menuBackground.transform.localScale.y, 0f);

            menuBackground.transform.localScale = Vector3.Scale(menuBackground.transform.localScale, new Vector3(templateBackdropDepth, templateMenuWidth * templateBackdropScale * templateBackdropWidth, templateBackdropScale));
            menuBackground.transform.localPosition += new Vector3(-0.05f * (templateBackdropDepth - 1f), 0f, 0f);

            if (stretchMenuSize)
            {
                menuBackground.transform.localScale += new Vector3(0f, 0f, StretchLength);
                menuBackground.transform.localPosition += new Vector3(0f, 0f, -StretchLength / 2f);
            }

            if (QuickActive)
                SizeQuickBoard();

            if (MenuCircleLayout.Active)
                MenuCircleLayout.SizeBackground(menuBackground.transform);

            innerOutlineEnds.Clear();
            innerOutlineRing = null;

            if ((innerOutline || themeType == 32) && roundMenu && !MenuCircleLayout.Active)
            {
                // One rounded ring instead of four straight strips. Its mesh is built in FitInnerOutline, once the final size is known.
                innerOutlineRing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(innerOutlineRing.GetComponent<BoxCollider>());
                innerOutlineRing.transform.SetParent(menuLayout, false);
                innerOutlineRing.AddComponent<ObjectColors>().colors = buttonColors[1];
            }
            else if ((innerOutline || themeType == 32) && !MenuCircleLayout.Active)
            {
                GameObject innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                innerOutlineSegment.transform.parent = menuBackground.transform;
                innerOutlineSegment.transform.localRotation = Quaternion.identity;
                innerOutlineSegment.transform.localPosition = new Vector3(0f, -(0.4873125f - 0.00325f * menuOutlineAmount), 0f);
                innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.0065f * menuOutlineAmount, 0.98f);

                ObjectColors colorChanger = innerOutlineSegment.AddComponent<ObjectColors>();
                colorChanger.colors = buttonColors[1];

                innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                innerOutlineSegment.transform.parent = menuBackground.transform;
                innerOutlineSegment.transform.localRotation = Quaternion.identity;
                innerOutlineSegment.transform.localPosition = new Vector3(0f, 0.4873125f - 0.00325f * menuOutlineAmount, 0f);
                innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.0065f * menuOutlineAmount, 0.98f);

                colorChanger = innerOutlineSegment.AddComponent<ObjectColors>();
                colorChanger.colors = buttonColors[1];

                innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                innerOutlineSegment.transform.parent = menuBackground.transform;
                innerOutlineSegment.transform.localRotation = Quaternion.identity;
                innerOutlineSegment.transform.localPosition = new Vector3(0f, 0f, -0.4875f);
                innerOutlineEnds.Add(innerOutlineSegment.transform);
                innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.968125f, 0.005f);

                colorChanger = innerOutlineSegment.AddComponent<ObjectColors>();
                colorChanger.colors = buttonColors[1];

                innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                innerOutlineSegment.transform.parent = menuBackground.transform;
                innerOutlineSegment.transform.localRotation = Quaternion.identity;
                innerOutlineSegment.transform.localPosition = new Vector3(0f, 0f, 0.4875f);
                innerOutlineEnds.Add(innerOutlineSegment.transform);
                innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.968125f, 0.005f);

                colorChanger = innerOutlineSegment.AddComponent<ObjectColors>();
                colorChanger.colors = buttonColors[1];
            }

            if (themeType == 23 || themeType == 24 || themeType == 25 || themeType == 61)
            {
                Renderer menuBackgroundRenderer = menuBackground.GetComponent<Renderer>();
                switch (themeType)
                {
                    case 23:
                        if (pride == null)
                        {
                            pride = LoadServerTexture("Images/Themes/pride.png");
                            pride.filterMode = FilterMode.Point;
                            pride.wrapMode = TextureWrapMode.Clamp;
                        }
                        menuBackgroundRenderer.material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                        menuBackgroundRenderer.material.color = Color.white;
                        menuBackgroundRenderer.material.mainTexture = pride;
                        break;
                    case 24:
                        if (trans == null)
                        {
                            trans = LoadServerTexture("Images/Themes/trans.png");
                            trans.filterMode = FilterMode.Point;
                            trans.wrapMode = TextureWrapMode.Clamp;
                        }
                        menuBackgroundRenderer.material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                        menuBackgroundRenderer.material.color = Color.white;
                        menuBackgroundRenderer.material.mainTexture = trans;
                        break;
                    case 25:
                        if (gay == null)
                        {
                            gay = LoadServerTexture("Images/Themes/mlm.png");
                            gay.filterMode = FilterMode.Point;
                            gay.wrapMode = TextureWrapMode.Clamp;
                        }
                        menuBackgroundRenderer.material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                        menuBackgroundRenderer.material.color = Color.white;
                        menuBackgroundRenderer.material.mainTexture = gay;
                        break;
                    case 61:
                        if (videoPlayer == null)
                        {
                            videoPlayer = new GameObject("iiMenu_VideoPlayer").AddComponent<VideoPlayer>();
                            videoPlayer.playOnAwake = false;
                            videoPlayer.isLooping = true;

                            VideoPlayer pendingPlayer = videoPlayer;
                            LoadServerVideo("Videos/Themes/badapple.webm", path =>
                            {
                                if (pendingPlayer == null) return;
                                pendingPlayer.url = path;
                                pendingPlayer.time = badAppleTime;
                                pendingPlayer.Play();
                            });

                            RenderTexture rt = new RenderTexture(192, 144, 0);
                            rt.Create();

                            videoPlayer.targetTexture = rt;
                            OwnedAssets.Track(videoPlayer.gameObject, rt);
                        }

                        menuBackgroundRenderer.material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                        menuBackgroundRenderer.material.color = Color.white;
                        menuBackgroundRenderer.material.SetTexture("_BaseMap", videoPlayer.targetTexture);

                        videoPlayer.time = badAppleTime;

                        break;
                }
            }
            else
            {
                if (customMenuBackground)
                {
                    menuBackground.GetComponent<Renderer>().material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                    menuBackground.GetComponent<Renderer>().material.color = Color.white;
                    menuBackground.GetComponent<Renderer>().material.mainTexture = customMenuBackgroundImage;
                }
                else
                {
                    ObjectColors colorChanger = menuBackground.AddComponent<ObjectColors>();
                    colorChanger.colors = menuBackgroundColor;
                }
            }

            if (backdropMesh != null)
            {
                Renderer backdropRenderer = menuBackground.GetComponent<Renderer>();
                Texture2D outerTexture = templateBackdropTexture != null ? iiMenu.Libraries.Core.Assets.LoadAsset<Texture2D>(templateBackdropTexture) : null;
                if (outerTexture != null)
                {
                    ObjectColors backdropColors = menuBackground.GetComponent<ObjectColors>();
                    if (backdropColors != null)
                        UnityEngine.Object.Destroy(backdropColors);
                    backdropRenderer.material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                    backdropRenderer.material.color = Color.white;
                    outerTexture.filterMode = FilterMode.Point;
                    backdropRenderer.material.mainTexture = outerTexture;
                    backdropRenderer.material.SetTexture("_BaseMap", outerTexture);
                }

                if (backdropMesh.subMeshCount > 1)
                {
                    Material inner = new Material(backdropRenderer.material);
                    Texture2D innerTexture = templateBackdropInnerTexture != null ? iiMenu.Libraries.Core.Assets.LoadAsset<Texture2D>(templateBackdropInnerTexture) : null;
                    if (innerTexture != null)
                    {
                        inner.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                        inner.color = Color.white;
                        innerTexture.filterMode = FilterMode.Point;
                        inner.mainTexture = innerTexture;
                        inner.SetTexture("_BaseMap", innerTexture);
                    }
                    else if (templateBackdropInner.HasValue)
                        inner.color = templateBackdropInner.Value;
                    backdropRenderer.materials = new[] { backdropRenderer.material, inner };
                    OwnedAssets.Track(menuBackground, inner);
                }
            }

            FollowMenuSettings(menuBackground, false);

            Mesh ornamentMesh = templateOrnament != null ? LoadBackdropMesh(templateOrnament) : null;
            if (ornamentMesh != null)
            {
                GameObject ornament = new GameObject("MenuOrnament");
                ornament.AddComponent<MeshFilter>().sharedMesh = ornamentMesh;
                ornament.AddComponent<MeshRenderer>().material = new Material(menuBackground.GetComponent<Renderer>().material) { color = templateOrnamentColor ?? new Color32(60, 60, 60, 255) };
                OwnedAssets.Track(ornament, ornament.GetComponent<MeshRenderer>().sharedMaterial);
                ornament.transform.parent = menuLayout;
                ornament.transform.localRotation = Quaternion.identity;
                ornament.transform.localScale = new Vector3(0.1f, menuBackground.transform.localScale.y * 1.05f, 0.4f);
                ornament.transform.localPosition = new Vector3(menuBackground.transform.localPosition.x, menuBackground.transform.localPosition.y, menuBackground.transform.localPosition.z + menuBackground.transform.localScale.z / 2f + 0.17f);
            }

            canvasObj = new GameObject();
            canvasObj.transform.parent = menuLayout;

            canvasObj.transform.localRotation = Quaternion.identity;
            canvasObj.transform.localScale = new Vector3(1f / menuLayout.localScale.x, 1f / menuLayout.localScale.y, 1f / menuLayout.localScale.z);

            // The text sits just in front of the buttons, which move with the thickness
            canvasObj.transform.localPosition = new Vector3(0.605f * (menuThickness - 1f) / menuThickness, 0f, 0f);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            if (hideTextOnCamera)
                canvasObj.layer = 19;

            CanvasScaler canvasScaler = canvasObj.AddComponent<CanvasScaler>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasScaler.dynamicPixelsPerUnit = 2500f;

            canvasObj.AddComponent<GraphicRaycaster>();

            if (!hideTitle)
            {
                title = new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<TextMeshPro>();
                title.font = activeFont;
                title.text = translate ? "ii's Stupid Menu²" : "<b>ii's Stupid Menu²</b>";

                bool templateNamed = templateMenuName != null && !doCustomName;
                templateResolvedName = null;
                if (templateNamed)
                {
                    int pageIndex = pageScrolling ? pageOffset : pageNumber;
                    title.text = templateMenuName
                        .Replace("{v3}", string.Join(".", PluginInfo.Version.Split('.').Take(3))).Replace("{v}", (int.Parse(PluginInfo.Version.Replace(".", "")) / 1000f).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
                        .Replace("{fps}", lastDeltaTime.ToString())
                        .Replace("{p1}", (pageIndex + 1).ToString())
                        .Replace("{p}", pageIndex.ToString());
                }

                if (templateNamed)
                    templateResolvedName = NoRichtextTags(title.text);

                if (doCustomName)
                    title.text = FormatMenuName(customMenuName);

                if (annoyingMode)
                {
                    string[] randomMenuNames = {
                    "ModderX",
                    "ShibaGT Gold",
                    "Kman Menu",
                    "WM TROLLING MENU",
                    "ShibaGT Dark",
                    "ShibaGT-X v5.5",
                    "ii stupid",
                    "ii's <b>Stupid</b> Menu",
                    "bvunt menu",
                    "GorillaTaggingKid Menu",
                    "fart",
                    "steal.lol",
                    "Unttile menu"
                };

                    if (Random.Range(1, 5) == 2)
                        title.text = randomMenuNames[Random.Range(0, randomMenuNames.Length)] + " v" + Random.Range(8, 159);
                }

                title.text = Strings.FollowMenuSettings(title.text, !doCustomName, true);

                if (!noPageNumber && !(templateNamed && templateMenuName.Contains("{p")))
                    title.text += $" {Strings.Bracket("white", ((pageScrolling ? pageOffset : pageNumber) + 1).ToString())}";

                if (gradientTitle)
                    title.text = RichtextGradient(NoRichtextTags(title.text),
                        new[]
                        {
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 0f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0), 0.95f), 0.5f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 1f)
                        });

                else if (templateTitleGradient != null)
                    title.text = SpanGradient(NoRichtextTags(title.text), templateTitleGradient);

                if (templateNamed && templateMenuName.Contains("{fps}"))
                {
                    templateTitle = title;
                    templateTitleBase = title.text;
                    templateTitleToken = lastDeltaTime.ToString();
                }
                else
                    templateTitle = null;

                if (animatedTitle)
                {
                    string targetString = doCustomName ? NoRichtextTags(FormatMenuName(customMenuName)) : templateNamed ? NoRichtextTags(title.text) : "ii's Stupid Menu²";
                    int length = (int)Mathf.PingPong(Time.time / 0.25f, targetString.Length);
                    title.text = length > 0 ? targetString[..length] : "";
                }

                title.fontSize = 1;
                title.AddComponent<UIColors>().colors = textColors[0];

                title.richText = true;
                title.fontStyle = activeFontStyle;
                title.alignment = TextAlignmentOptions.Center;
                title.enableAutoSizing = true;
                title.fontSizeMin = 0;
                RectTransform component = title.GetComponent<RectTransform>();
                component.localPosition = Vector3.zero;
                component.sizeDelta = new Vector2(0.28f, 0.05f);
                if (noAutoSizeText)
                    component.sizeDelta = new Vector2(0.28f, 0.015f * overflowTextScale);

                if (hideTextOnCamera)
                    component.gameObject.layer = 19;

                component.localPosition = new Vector3(0.06f, 0f, 0.165f);
                component.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                FollowMenuSettings(title);
                if (templateHideHeader) title.gameObject.SetActive(false);
                MenuCircleLayout.Title = title;
            }

            if (!backgroundColor.transparent)
            {
                TextMeshPro buildLabel = new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<TextMeshPro>();
                buildLabel.font = activeFont;

#if LEGAL
                buildLabel.text = $"Build {PluginInfo.Version} Legal";
#elif DEBUG
                buildLabel.text = $"Build {PluginInfo.Version} Debug";
#elif LEGAL_DEBUG
                buildLabel.text = $"Build {PluginInfo.Version} Legal, Debug";
#else
                buildLabel.text = $"Build {PluginInfo.Version}";
#endif

                buildLabel.text = Strings.FollowMenuSettings(buildLabel.text);

                buildLabel.fontSize = 1;
                buildLabel.AddComponent<UIColors>().colors = textColors[0];
                buildLabel.richText = true;
                buildLabel.fontStyle = activeFontStyle;
                buildLabel.alignment = TextAlignmentOptions.Right;
                buildLabel.enableAutoSizing = true;
                buildLabel.fontSizeMin = 0;

                RectTransform component = buildLabel.GetComponent<RectTransform>();
                component.localPosition = Vector3.zero;
                component.sizeDelta = new Vector2(0.28f, 0.02f);
                // The build label and watermark face backwards, so they follow the back of the menu as it gets thicker
                float backShift = 0.0155f * (menuThickness - 1f);
                component.localPosition = thinMenu ? new Vector3(0.04f - backShift, 0f, -0.17f - StretchLength / 2.6f) : new Vector3(0.04f - backShift, 0.07f, -0.17f - StretchLength / 2.6f);
                component.localRotation = Quaternion.Euler(new Vector3(0f, 90f, 90f));

                FollowMenuSettings(buildLabel);

                if (!disableWatermark)
                {
                    watermarkImage = new GameObject
                    {
                        transform =
                        {
                            parent = canvasObj.transform
                        }
                    }.AddComponent<Image>();

                    if (watermarkMat == null)
                        watermarkMat = new Material(watermarkImage.material);

                    watermarkImage.material = watermarkMat;
                    watermarkImage.material.SetTexture("_MainTex", customWatermark ?? LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.icon.png"));

                    RectTransform imageTransform = watermarkImage.GetComponent<RectTransform>();
                    imageTransform.localPosition = Vector3.zero;
                    imageTransform.sizeDelta = new Vector2(.15f, .15f);

                    imageTransform.localPosition = new Vector3(0.04f - backShift, 0f, 0f);

                    FollowMenuSettings(watermarkImage);

                    imageTransform.localRotation = Quaternion.Euler(new Vector3(0f, 90f, 90f - (rockWatermark ? (Mathf.Sin(Time.time * 2f) * 10f) : 0f)));

                    if (customWatermark == null)
                        watermarkImage.AddComponent<UIColors>().colors = textColors[0];
                    else
                        watermarkImage.material.color = Color.white;
                }
            }

            if (!disableFpsCounter)
            {
                TextMeshPro fps = new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<TextMeshPro>();
                fps.font = activeFont;

                string textToSet = FpsLabelText();
                if (hideTitle && !noPageNumber) textToSet += "      ";
                if (hideTitle && !noPageNumber) textToSet += "Page " + (pageNumber + 1);

                fps.text = Strings.FollowMenuSettings(textToSet, false);

                fps.AddComponent<UIColors>().colors = textColors[0];
                fpsCount = fps;
                fps.fontSize = 1;
                fps.richText = true;
                fps.SafeSetFontStyle(activeFontStyle);
                fps.SafeSetAlignment(TextAlignmentOptions.Center);
                fps.SafeSetOverflowMode(TextOverflowModes.Overflow);
                fps.enableAutoSizing = true;
                fps.fontSizeMin = 0;
                RectTransform fpsTransform = fps.GetComponent<RectTransform>();
                fpsTransform.sizeDelta = noAutoSizeText ? new Vector2(9f, 0.015f * overflowTextScale) : new Vector2(0.28f, 0.02f);
                fpsTransform.localPosition = new Vector3(0.06f, 0f, hideTitle ? 0.175f : 0.135f);
                fpsTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                if (hideTextOnCamera)
                    fpsTransform.gameObject.layer = 19;

                FollowMenuSettings(fps);
                if (templateHideHeader) fps.gameObject.SetActive(false);
            }

            if (templateFooter != null)
            {
                TextMeshPro footer = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
                footer.font = activeFont;
                bool footerFlip = templateFooter.StartsWith("^");
                footer.text = (footerFlip ? templateFooter.Substring(1) : templateFooter).Replace("{v3}", string.Join(".", PluginInfo.Version.Split('.').Take(3))).Replace("{v}", (int.Parse(PluginInfo.Version.Replace(".", "")) / 1000f).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                footer.AddComponent<UIColors>().colors = textColors[0];
                footer.fontSize = 1;
                footer.SafeSetFontStyle(activeFontStyle);
                footer.SafeSetAlignment(TextAlignmentOptions.Center);
                footer.SafeSetOverflowMode(TextOverflowModes.Overflow);
                footer.enableAutoSizing = true;
                footer.fontSizeMin = 0;
                RectTransform footerTransform = footer.GetComponent<RectTransform>();
                footerTransform.sizeDelta = new Vector2(0.28f, 0.02f);
                footerTransform.localPosition = new Vector3(0.06f, 0f, -0.18f);
                footerTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, footerFlip ? 270f : 90f));

                if (hideTextOnCamera)
                    footerTransform.gameObject.layer = 19;

                FollowMenuSettings(footer);
            }

            float hkbStartTime = -0.3f;
            bool hideTopDisconnect = (templateQuirks & (QuirkCenterDisconnect | QuirkSearchTop)) != 0;
            if (!disableDisconnectButton && !hideTopDisconnect)
            {
                if ((templateQuirks & QuirkSideDisconnect) != 0)
                {
                    templateButtonColor = new ExtGradient { colors = ExtGradient.GetSolidGradient(new Color32(255, 0, 0, 255)) };
                    templateButtonHeight = 1.7f;
                    AddButton(((templateQuirks & QuirkDisconnectRow2) != 0 ? 1 : 2) * ButtonDistance, -1, Manager.GetIndex("Disconnect"), thinMenu ? -1.05f : -1.35f);
                    templateButtonHeight = 1f;
                    templateButtonColor = null;
                }
                else if ((templateQuirks & QuirkJokerTabs) != 0)
                {
                    templateButtonWidth = 0.4f;
                    AddButton(-0.3f, -1, Manager.GetIndex("Disconnect"), thinMenu ? 0.27f : 0.39f);
                    AddButton(-0.3f, -1, new Module { name = "Global Return", displayName = "Back", isTogglable = false, legal = true }, thinMenu ? -0.27f : -0.39f);
                    templateButtonWidth = 1f;
                    hkbStartTime -= ButtonDistance;
                }
                else
                {
                    if (pageButtonType == 10 || (templateQuirks & QuirkNarrowDisconnect) != 0)
                        templateButtonWidth = 0.5f;
                    templateButtonColor = templateDisconnectColor;
                    AddButton(-0.3f, -1, Manager.GetIndex("Disconnect"));
                    templateButtonColor = null;
                    templateButtonWidth = 1f;
                    hkbStartTime -= ButtonDistance;
                }
            }

            if ((templateQuirks & QuirkSearchTop) != 0 && !isSearching && !disableSearchButton)
            {
                searchBarModule ??= new Module { name = "Search", displayName = (templateQuirks & QuirkLeftRows) != 0 ? "<color=#8a8a99>search...</color>" : "Search...", method = Modules.Categories.Settings.Search, isTogglable = false, legal = true };
                searchBarModule.displayName = (templateQuirks & QuirkLeftRows) != 0 ? "<color=#8a8a99>search...</color>" : "Search...";
                AddButton(-0.3f, -1, searchBarModule);
                hkbStartTime -= ButtonDistance;
            }

            if (QuickActive)
                hkbStartTime = -0.36f;

            if (quickActions.Count > 0)
            {
                foreach (string action in quickActions.ToList())
                {
                    Module button = Manager.GetIndex(action);
                    if (button == null)
                    {
                        quickActions.Remove(action);
                        continue;
                    }

                    AddButton(hkbStartTime, -1, button);
                    hkbStartTime -= ButtonDistance;
                }
            }

            // Corner buttons. Order here is the order they stack in from the corner.
            leftCornerButtons = 0;
            rightCornerButtons = 0;

            if (!disableSearchButton && !QuickActive && !(((templateQuirks & QuirkSearchBar) != 0 || searchBarMode) && !isSearching))
                AddSearchButton();

            if (!disableReturnButton && !QuickActive && (Manager.CurrentCategoryName != "Main" || pageButtonType == 8))
            {
                bool centerDisconnect = pageButtonType == 8 && (templateQuirks & QuirkCenterDisconnect) != 0;
                AddReturnButton(false, centerDisconnect);
                if (centerDisconnect && leftExitButton && Manager.CurrentCategoryName != "Main")
                    AddReturnButton(false);
            }

            if (homeButton && !QuickActive && Manager.CurrentCategoryName != "Main")
                AddReturnButton(true);

            if (inTextInput && isKeyboardPc && !QuickActive)
                CreateIconButton("KeyboardMic", "mic", new Vector2(NextCornerY(false), -0.58f - StretchLength), 0f, new Vector3(0.09f, 0.102f, 0.08f),
                    iconColorIndex: dictating ? 2 : 1, colors: buttonColors[dictating ^ !swapButtonColors ? 0 : 1]);

            if (templateSettingsIconPos.HasValue)
                CreateIconButton("Settings", "settings", templateSettingsIconPos.Value, 0f, new Vector3(0.09f, 0.102f, 0.08f));

            if ((templateQuirks & QuirkSideIcons) != 0)
                AddTemplateSideIcons();

            if ((templateQuirks & QuirkIconRow) != 0)
                AddTemplateIconRow();

            if (QuickActive)
                AddQuickUI();

            if ((templateQuirks & QuirkBottomHome) != 0)
                AddButton((_pageSize - 1) * ButtonDistance, -1, new Module { name = HomeTarget, displayName = "Home", isTogglable = false, legal = true });

            if ((templateQuirks & QuirkSideHome) != 0)
            {
                templateButtonWidth = 0.45f;
                AddButton(0.95f, -1, new Module { name = HomeTarget, displayName = "Home", isTogglable = false, legal = true }, thinMenu ? -0.3f : -0.45f);
                templateButtonWidth = 1f;
            }

            if (QuickActive)
                AddQuickCorner();
            else if (enableDebugButton)
                AddDebugButton();
            else
            {
                if (!acceptedDonations)
                    AddDonateButton();
                else if (ServerData.OutdatedVersion)
                    AddUpdateButton();
            }

            if (!disablePageButtons && CurrentPrompt == null && !pageScrolling && !(QuickActive && (pageButtonType == 8 || pageButtonType == 13)))
                AddPageButtons();

            if (inTextInput && CurrentPrompt?.ColorChanged == null)
            {
                GameObject searchBoxObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                searchBoxObject.name = "SearchBox";
                if (!UI.IsKeyboardActive())
                    searchBoxObject.layer = 2;

                searchBoxObject.GetComponent<BoxCollider>().isTrigger = true;
                searchBoxObject.transform.parent = menuLayout;
                searchBoxObject.transform.localRotation = Quaternion.identity;

                searchBoxObject.transform.localScale = thinMenu ? new Vector3(0.09f, 0.9f, ButtonSize * 0.8f) : new Vector3(0.09f, 1.3f, ButtonSize * 0.8f);

                searchBoxObject.transform.localPosition = new Vector3(0.56f, 0f, 0.28f - buttonOffset * ButtonDistance);

                Rect quickField = new Rect(91f, 82f, quickWidth - 258f, 46f);
                bool quickSearch = QuickActive && CurrentPrompt == null;
                if (quickSearch)
                    PlaceQuickPanel(searchBoxObject, quickField);

                ObjectColors colorChanger = searchBoxObject.AddComponent<ObjectColors>();
                colorChanger.colors = buttonColors[0];

                searchBoxObject.AddComponent<Classes.MenuTextField>();
                FollowMenuSettings(searchBoxObject);

                keyboardInputObject = new GameObject
                {
                    transform =
                        {
                            parent = canvasObj.transform
                        }
                }.AddComponent<TextMeshPro>();

                keyboardInputObject.font = activeFont;
                keyboardInputObject.richText = true;
                keyboardInputObject.parseCtrlCharacters = false;
                keyboardInputObject.text = InputText();
                keyboardInputObject.fontSize = 1;

                if (joystickMenu && joystickButtonSelected == 0 && themeType == 29)
                    keyboardInputObject.color = Color.red;
                else
                    keyboardInputObject.AddComponent<UIColors>().colors = textColors[1];

                keyboardInputObject.alignment = TextAlignmentOptions.Center;
                keyboardInputObject.fontStyle = activeFontStyle;
                keyboardInputObject.enableAutoSizing = true;
                keyboardInputObject.fontSizeMin = 0;

                RectTransform textTransform = keyboardInputObject.GetComponent<RectTransform>();
                textTransform.localPosition = Vector3.zero;
                textTransform.sizeDelta = new Vector2(.2f, .03f * (ButtonSize / 0.1f));
                if (noAutoSizeText)
                    textTransform.sizeDelta = new Vector2(9f, 0.015f * overflowTextScale);

                if (hideTextOnCamera)
                    textTransform.gameObject.layer = 19;

                textTransform.localPosition = new Vector3(.064f, 0, .111f - buttonOffset * ButtonDistance / 2.6f);
                textTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                if (quickSearch)
                    PlaceQuickText(keyboardInputObject, quickField, 30f);

                FollowMenuSettings(keyboardInputObject);
            }

            if (promptVideoPlayer != null)
            {
                promptVideoPlayer.Stop();
                promptVideoPlayer.gameObject.Destroy();
                promptVideoPlayer = null;
            }

            if (CurrentPrompt != null)
            {
                Libraries.Networking.MenuNetworking.CapturePage(null);
                RenderPrompt();
            }
            else
            {
                // Button render code
                int buttonIndexOffset = 0;
                Module[] renderButtons;

                try
                {
                    if (isSearching)
                    {
                        buttonIndexOffset += 1;
                        renderButtons = SearchModules().ToArray();
                    }
                    else if (annoyingMode && Random.Range(1, 5) == 3)
                    {
                        Module disconnectButton = Manager.GetIndex("Disconnect");
                        renderButtons = Enumerable.Repeat(disconnectButton, 15).ToArray();
                    }
                    else switch (Manager.CurrentCategoryName)
                        {
                            case "Main":
                                {
                                    List<Module> buttons = new List<Module>();
                                    foreach (var button in Manager.modules[Manager.CurrentCategoryName])
                                    {
                                        if (!skipButtons.Contains(button.name))
                                            buttons.Add(button);
                                    }
                                    renderButtons = buttons.ToArray();
                                    break;
                                }
                            case "Favorite Mods":
                                {
                                    foreach (var favoriteMod in favorites.Where(favoriteMod => Manager.GetIndex(favoriteMod) == null).ToList())
                                        favorites.Remove(favoriteMod);

                                    renderButtons = Manager.FavoriteRows();
                                    break;
                                }
                            case "Enabled Mods":
                            case "Enabled Settings":
                                renderButtons = Manager.GetEnabledRows(Manager.CurrentCategoryName).ToArray();
                                break;
                            default:
                                renderButtons = Manager.modules[Manager.CurrentCategoryName];
                                break;
                        }

#if LEGAL || LEGAL_DEBUG
                    renderButtons = renderButtons.Where(b => b.legal || b.label).ToArray();
#endif

                    if (renderButtons.Length == 0 || (renderButtons.Length == 1 && renderButtons.FirstOrDefault().toolTip.Contains("Returns you back to the")))
                    {
                        renderButtons = renderButtons.AddToArray(
                            new Module
                            {
                                name = isSearching ? "No results found." : "This category seems to be empty.",
                                legal = true,
                                label = true
                            }
                        );
                    }

                    if (!isSearching && !TilesActive && Manager.GetIndex("Alphabetize Menu").enabled)
                        renderButtons = AlphabetizeModules(renderButtons);

                    bool searchBarRow = ((templateQuirks & QuirkSearchBar) != 0 || searchBarMode) && (templateQuirks & QuirkSearchTop) == 0 && !isSearching && !disableSearchButton && !TilesActive;
                    if (searchBarRow)
                        buttonIndexOffset += 1;

                    int perColumn = PageSize - buttonIndexOffset;
                    int pageSpan = QuickActive ? MenuPageSpan : perColumn * (DoubleMenuActive ? 2 : 1);

                    bool returnWorks = !isSearching && Manager.modules[Manager.CurrentCategoryName].FirstOrDefault()?.label == false;
                    bool stuck = !isSearching && Manager.CurrentCategoryName != "Main" && renderButtons.All(b => b.label) &&
                        !menuLayout.GetComponentsInChildren<ButtonCollider>().Any(b => b.relatedText == "Global Home" || returnWorks && b.relatedText == "Global Return");

                    if (!longMenu && !TilesActive && pageNumber * pageSpan + pageOffset >= renderButtons.Length)
                        pageNumber = pageOffset = 0;

                    if (TilesActive)
                        renderButtons = renderButtons.Take(TileHeader)
                            .Concat(renderButtons.Skip(TileHeader + pageNumber * MenuPageSpan + pageOffset).Take(MenuPageSpan))
                            .ToArray();
                    else if (!longMenu)
                        renderButtons = renderButtons
                            .Skip(pageNumber * pageSpan + pageOffset)
                            .Take(stuck ? pageSpan - 1 : pageSpan)
                            .ToArray();

                    Libraries.Networking.MenuNetworking.CapturePage(renderButtons);

                    if (TilesActive)
                        AddTiles(renderButtons);
                    else if (QuickActive)
                        AddQuickTiles(renderButtons);
                    else
                    for (int i = 0; i < renderButtons.Length; i++)
                    {
                        int column = DoubleMenuActive ? i / perColumn : 0;
                        int row = DoubleMenuActive ? i % perColumn : i;
                        float columnY = DoubleMenuActive ? (column == 0 ? DoubleMenuColumnY : -DoubleMenuColumnY) : 0f;
                        AddButton((row + buttonIndexOffset + buttonOffset) * ButtonDistance, i, renderButtons[i], columnY);
                    }

                    if (searchBarRow)
                    {
                        searchBarModule ??= new Module { name = "Search", displayName = "Search...", method = Modules.Categories.Settings.Search, isTogglable = false, legal = true };
                        searchBarModule.displayName = (templateQuirks & QuirkLeftRows) != 0 ? "<color=#8a8a99>search...</color>" : "Search...";
                        AddButton(buttonOffset * ButtonDistance, -1, searchBarModule);
                    }

                    if (stuck)
                    {
                        int lastSlot = longMenu ? Math.Max(PageSize, renderButtons.Length + buttonIndexOffset + 1) - 1 : PageSize - 1;
                        AddButton((lastSlot + buttonOffset) * ButtonDistance, lastSlot, new Module { name = "Global Home", displayName = "Return to Main", isTogglable = false, legal = true }, DoubleMenuActive ? -DoubleMenuColumnY : 0f);
                    }

                    lastRenderButtons = renderButtons;
                }
                catch (Exception ex)
                {
                    Logs.Log($"Menu draw is erroring, returning to home page\nException: {ex}");
                    Manager.CurrentCategoryName = "Main";
                }
            }

            FitInnerOutline();

            MenuCircleLayout.Apply();

            RecenterMenu();

            if (lastRenderButtons != null)
                builtSignature = MenuSignature();

            if (themeType == 48)
            {
                for (int i = 0; i < 15; i++)
                {
                    GameObject particle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    particle.transform.position = menuBackground.transform.position;
                    particle.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);

                    UnityEngine.Object.Destroy(particle.GetComponent<BoxCollider>());
                    UnityEngine.Object.Destroy(particle, 2f);

                    particle.GetComponent<Renderer>().material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                    particle.GetComponent<Renderer>().material.color = Color.white;

                    if (cannabisMat == null)
                    {
                        cannabisMat = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"))
                        {
                            color = Color.white
                        };

                        if (cann == null)
                            cann = LoadServerTexture("Images/Themes/cannabis.png");

                        cannabisMat.mainTexture = cann;

                        cannabisMat.SetFloat("_Surface", 1);
                        cannabisMat.SetFloat("_Blend", 0);
                        cannabisMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        cannabisMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        cannabisMat.SetFloat("_ZWrite", 0);
                        cannabisMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        cannabisMat.renderQueue = (int)RenderQueue.Transparent;
                    }
                    particle.GetComponent<Renderer>().material = cannabisMat;

                    Rigidbody comp = particle.AddComponent(typeof(Rigidbody)) as Rigidbody;
                    comp.position = menuBackground.transform.position;
                    comp.linearVelocity = new Vector3(Random.Range(-3f, 3f), Random.Range(3f, 5f), Random.Range(-3f, 3f));
                    comp.angularVelocity = new Vector3(Random.Range(-3f, 3f), Random.Range(-3f, 3f), Random.Range(-3f, 3f));
                }
            }

            MenuRetroTheme.Apply();
            iiMenu.Frontend.Classes.Themes.MenuScarfaceTheme.Attach(menuBackground);
            iiMenu.Frontend.Classes.Themes.MenuGameSenseTheme.Apply();

            if (particleNetwork)
                MenuParticleNetwork.Attach(menuBackground);

            if (menuSnow)
                MenuSnow.Attach(menuBackground);

            Season season = MenuSeasonalDecor.ActiveSeason;
            MenuSeasonalDecor seasonalDecor = season != Season.None
                ? MenuSeasonalDecor.Attach(menuBackground, season)
                : null;

            menuLayout.localScale = Vector3.Scale(menuLayout.localScale, new Vector3(1f, menuWidth, menuHeight));
            menu.transform.localScale *= scaleWithPlayer && XRSettings.isDeviceActive ? References.Player.scale * menuScale : menuScale;
            seasonalDecor?.Refresh();

            if (topographic)
                MenuTopographic.Attach(menuBackground);

            SortTransparentMenu();
            return menu;
        }

        // Transparent materials sort by distance to the camera, which flips the background, buttons, text and the back watermark around.
        // Sorting orders force back to front and put the whole menu after world transparents.
        private static void SortTransparentMenu()
        {
            if (!transparentMenu || menuLayout == null)
                return;

            if (watermarkImage != null && watermarkImage.GetComponent<Canvas>() == null)
                watermarkImage.gameObject.AddComponent<Canvas>();

            var entries = new List<(float depth, bool text, Renderer renderer, Canvas canvas)>();

            foreach (Renderer renderer in menu.GetComponentsInChildren<Renderer>(true))
                entries.Add((Mathf.Round(menuLayout.InverseTransformPoint(renderer.bounds.center).x * 500f), renderer is MeshRenderer && renderer.GetComponent<TMP_Text>() != null, renderer, null));

            foreach (Canvas canvas in menu.GetComponentsInChildren<Canvas>(true))
            {
                canvas.overrideSorting = true;
                entries.Add((Mathf.Round(menuLayout.InverseTransformPoint(canvas.transform.position).x * 500f), true, null, canvas));
            }

            int order = 1;
            foreach (var entry in entries.OrderBy(e => e.depth).ThenBy(e => e.text))
            {
                if (entry.renderer != null)
                    entry.renderer.sortingOrder = order++;
                else
                    entry.canvas.sortingOrder = order++;
            }
        }

        private static readonly List<Transform> innerOutlineEnds = new List<Transform>();
        private static GameObject innerOutlineRing;
        private static Mesh ringMesh;
        private static Vector3 ringMeshSize;
        private static float ringMeshAmount;

        // Rounded-rectangle corner points (y, z) in layout space. The radii match the corners RoundMenuObject gives the menu.
        public static List<Vector2> RoundedLoop(float halfY, float halfZ, float radiusY, float radiusZ)
        {
            const int steps = 6;
            radiusY = Mathf.Clamp(radiusY, 0.0001f, halfY);
            radiusZ = Mathf.Clamp(radiusZ, 0.0001f, halfZ);

            Vector2[] centers =
            {
                new Vector2(halfY - radiusY, halfZ - radiusZ),
                new Vector2(-(halfY - radiusY), halfZ - radiusZ),
                new Vector2(-(halfY - radiusY), -(halfZ - radiusZ)),
                new Vector2(halfY - radiusY, -(halfZ - radiusZ))
            };

            List<Vector2> points = new List<Vector2>();
            for (int corner = 0; corner < 4; corner++)
                for (int step = 0; step <= steps; step++)
                {
                    float angle = (corner * 90f + 90f * step / steps) * Mathf.Deg2Rad;
                    points.Add(centers[corner] + new Vector2(Mathf.Cos(angle) * radiusY, Mathf.Sin(angle) * radiusZ));
                }

            return points;
        }

        // A closed ring with rounded corners, both faces and both walls, drawn from both sides.
        internal static Mesh BuildRingMesh(float halfX, float halfY, float halfZ, float thickY, float thickZ)
        {
            float round = Settings.roundingAmount;
            List<Vector2> outer = RoundedLoop(halfY, halfZ, 0.0255f * round, 0.02f * round);
            List<Vector2> inner = RoundedLoop(halfY - thickY, halfZ - thickZ, Mathf.Max(0.001f, 0.0255f * round - thickY), Mathf.Max(0.001f, 0.02f * round - thickZ));

            List<Vector3> vertices = new List<Vector3>();
            foreach (List<Vector2> loop in new[] { outer, inner })
                foreach (Vector2 point in loop)
                {
                    vertices.Add(new Vector3(halfX, point.x, point.y));
                    vertices.Add(new Vector3(-halfX, point.x, point.y));
                }

            int count = outer.Count;
            int OuterFront(int i) => i * 2;
            int OuterBack(int i) => i * 2 + 1;
            int InnerFront(int i) => (count + i) * 2;
            int InnerBack(int i) => (count + i) * 2 + 1;

            List<int> triangles = new List<int>();
            void Quad(int a, int b, int c, int d)
            {
                triangles.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });
            }

            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                Quad(OuterFront(i), OuterFront(j), InnerFront(j), InnerFront(i));
                Quad(OuterBack(i), OuterBack(j), InnerBack(j), InnerBack(i));
                Quad(OuterFront(i), OuterFront(j), OuterBack(j), OuterBack(i));
                Quad(InnerFront(i), InnerFront(j), InnerBack(j), InnerBack(i));
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void FitInnerOutline()
        {
            if (menuBackground == null)
                return;

            if (innerOutlineRing != null)
            {
                // Same inset and thickness the straight strips use, taken from the background's final size.
                Vector3 size = menuBackground.transform.localScale;
                if (ringMesh == null || ringMeshSize != size || ringMeshAmount != menuOutlineAmount)
                {
                    if (ringMesh != null)
                        UnityEngine.Object.Destroy(ringMesh);

                    ringMesh = BuildRingMesh(size.x * 0.5125f, size.y * 0.4873f, size.z / 2f - 0.01f, 0.0065f * size.y * menuOutlineAmount, 0.005f * menuOutlineAmount);
                    ringMeshSize = size;
                    ringMeshAmount = menuOutlineAmount;
                }

                innerOutlineRing.transform.localPosition = menuBackground.transform.localPosition;
                innerOutlineRing.GetComponent<MeshFilter>().sharedMesh = ringMesh;
            }

            float length = menuBackground.transform.localScale.z;
            foreach (Transform end in innerOutlineEnds)
            {
                if (end == null)
                    continue;

                float side = Mathf.Sign(end.localPosition.z);
                end.localPosition = new Vector3(0f, 0f, side * (0.5f - (0.01f + 0.0025f * menuOutlineAmount) / length));
                end.localScale = new Vector3(end.localScale.x, end.localScale.y, 0.005f * menuOutlineAmount / length);
            }
        }

        private static bool addingTiles;

        private static void AddTiles(Module[] modules)
        {
            const float gap = 0.02f;
            float stretch = DoubleMenuActive ? 2f : 1f;
            float menuSide = (thinMenu ? 0.9f : 1.3f) * templateMenuWidth * stretch;
            float tileHeight = (PageSize - TileHeaderRows) / (float)TileRows;
            bool checkBoxes = checkMode;

            try
            {
                addingTiles = true;
                checkMode = false;

                for (int i = 0; i < modules.Length; i++)
                {
                    int tile = i - TileHeader;
                    int columns = tile >= 0 ? TileColumns : i < TileHeaderButtons ? TileHeaderButtons : 1;
                    int column = tile >= 0 ? tile % TileColumns : i < TileHeaderButtons ? i : 0;
                    float row = tile >= 0 ? TileHeaderRows - 0.5f + (tile / TileColumns + 0.5f) * tileHeight : i < TileHeaderButtons ? 0f : 1f;

                    float width = (1f - gap * (columns - 1)) / columns;
                    templateButtonWidth = width * stretch;
                    templateButtonHeight = tile >= 0 ? (tileHeight - 0.2f) / 0.8f * ButtonDistance / ButtonSize : 1f;
                    AddButton((row + buttonOffset) * ButtonDistance, i, modules[i], menuSide * (0.5f - width / 2f - column * (width + gap)));
                }
            }
            finally
            {
                addingTiles = false;
                checkMode = checkBoxes;
                templateButtonWidth = 1f;
                templateButtonHeight = 1f;
            }
        }

        public static void AddButton(float offset, int buttonIndex, Module method, float columnY = 0f)
        {
            bool shouldCreate = false;
            bool hasSettingsButton = false;
            bool sliderTrack = false;
#if LEGAL || LEGAL_DEBUG
            shouldCreate = method.legal;
#else
            shouldCreate = true;
#endif
            if (!shouldCreate)
                return;
            if (method != null && !method.label)
            {
                GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (!UI.IsKeyboardActive())
                    buttonObject.layer = 2;

                buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                buttonObject.transform.parent = menuLayout;
                buttonObject.transform.localRotation = Quaternion.identity;

                buttonObject.transform.localScale = thinMenu ? new Vector3(0.09f, 0.9f * templateButtonWidth * templateMenuWidth, ButtonSize * 0.8f * templateButtonHeight * templateRowHeight) : new Vector3(0.09f, 1.3f * templateButtonWidth * templateMenuWidth, ButtonSize * 0.8f * templateButtonHeight * templateRowHeight);

                if (longMenu && buttonIndex >= PageSize && !QuickActive)
                {
                    menuBackground.transform.localScale += new Vector3(0f, 0f, 0.1f);
                    menuBackground.transform.localPosition += new Vector3(0f, 0f, -0.05f);
                }

                buttonObject.transform.localPosition = new Vector3(0.56f, columnY, 0.28f - offset);
                if (checkMode && buttonIndex > -1)
                {
                    // The Checkbox Theorem ; TO BE THE SQUARE, YOU MUST circumvent the inconvenient menu localScale parameter
                    // Variable calculations: (menu scale y)0.3825 / (menu scale z)0.3 = 1.275 = Y
                    // 0.08 x Y = 0.102

                    buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
                    buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, 0.399f + columnY, 0.28f - offset) : new Vector3(0.56f, 0.599f + columnY, 0.28f - offset);
                }

                ButtonCollider Button = buttonObject.AddComponent<ButtonCollider>();
                Button.templateColors = templateButtonColor;
                Button.relatedText = method.name;
                Button.tracked = true;
                Button.buttonIndex = buttonIndex;

                bool quickTile = QuickActive && buttonIndex > -1;
                if (quickTile)
                    sliderTrack = AddQuickControls(buttonObject, Button, method, buttonIndex);
                else if (incrementalButtons)
                {
                    if (method.incremental && incrementalSliders && !checkMode && method.getSlider != null)
                    {
                        UnityEngine.Object.Destroy(Button);
                        Button = null;
                        sliderTrack = true;
                        AddSlider(buttonObject, method);
                    }
                    else if (method.incremental && incrementalDropdowns && !checkMode && method.getOptions != null)
                    {
                        buttonObject.transform.localScale -= new Vector3(0f, 0.127f, 0f);
                        buttonObject.transform.localPosition += new Vector3(0f, 0.0635f, 0f);
                        UnityEngine.Object.Destroy(Button);
                        Button = null;

                        RenderDropdownButton(false, offset, buttonIndex, method, columnY);
                    }
                    else if (method.incremental)
                    {
                        if (checkMode && buttonIndex > -1)
                        {
                            Button.incremental = true;
                            Button.positive = false;

                            RenderIncrementalText(false, offset, columnY: columnY);
                            RenderIncrementalButton(true, offset, buttonIndex, method, columnY);
                        }
                        else
                        {
                            buttonObject.transform.localScale -= new Vector3(0f, 0.254f, 0f);
                            UnityEngine.Object.Destroy(Button);

                            RenderIncrementalButton(false, offset, buttonIndex, method, columnY);
                            RenderIncrementalButton(true, offset, buttonIndex, method, columnY);
                        }
                    }
                }

                bool inDropdown = addingTiles || Manager.CurrentCategoryName == Modules.Categories.Settings.DropdownCategory;

                if (method.dropdownUp && buttonIndex > -1 && !checkMode && !quickTile)
                {
                    if (Button != null)
                    {
                        buttonObject.transform.localScale -= new Vector3(0f, 0.127f, 0f);
                        buttonObject.transform.localPosition += new Vector3(0f, 0.0635f, 0f);
                        UnityEngine.Object.Destroy(Button);
                        Button = null;
                    }

                    RenderDropdownButton(true, offset, buttonIndex, method, columnY);
                }

                bool showSettings = settingsButton && buttonIndex > -1 && !checkMode && !inDropdown && !(incrementalButtons && method.incremental) && Modules.Categories.Settings.TryGetSettingsFor(method, out _, out _);
                bool showFavorite = ((templateQuirks & QuirkHeart) != 0 || favoriteButton) && buttonIndex > -1 && !checkMode && !inDropdown && !showSettings && !(incrementalButtons && method.incremental) && (method.isTogglable || method.isSetting || method.method != null);
                bool showBind = bindButton && buttonIndex > -1 && !checkMode && !inDropdown && !(incrementalButtons && method.incremental) && (method.isTogglable || method.isSetting || method.method != null);

                if (quickTile)
                {
                    if (showSettings)
                        AddQuickTileIcon(buttonIndex, false, 6, method.name + " Settings").settingsFor = method.name;
                    else if (showFavorite)
                        AddQuickTileIcon(buttonIndex, false, 29, method.name + " Favorite", favorites.Contains(method.name)).favoriteFor = method.name;

                    if (showBind)
                        AddQuickTileIcon(buttonIndex, true, 32, method.name + " Bind", method.customBind != null || method.rebindKey != null).bindFor = method.name;

                    showSettings = showFavorite = showBind = false;
                }

                int iconCount = (showSettings ? 1 : 0) + (showFavorite ? 1 : 0) + (showBind ? 1 : 0);
                if (iconCount > 0)
                {
                    float iconShrink = 0.127f * iconCount;
                    buttonObject.transform.localScale -= new Vector3(0f, iconShrink, 0f);
                    buttonObject.transform.localPosition += new Vector3(0f, iconShrink * 0.5f, 0f);
                }

                float iconColumnY = showBind ? 0.1f : 0f;

                if (showSettings)
                {
                    RenderSettingsButton(method, offset, columnY + iconColumnY);
                    hasSettingsButton = true;
                }
                else if (showFavorite)
                    RenderFavoriteButton(method, offset, columnY + iconColumnY);

                if (showBind)
                    RenderBindButton(method, offset, columnY);

                bool shouldSwap = swapButtonColors && buttonIndex < 0;

                bool pinged = Modules.Categories.Settings.IsPingedSetting(method.name);

                if (pinged)
                    Coroutines.instance.StartCoroutine(RedFade(buttonObject.GetComponent<Renderer>(), buttonColors[shouldSwap ^ method.enabled ? 1 : 0], Modules.Categories.Settings.PingStartTime, 1f));
                else if (lastClickedName != method.name)
                {
                    ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
                    colorChanger.colors = sliderTrack ? buttonColors[0] : templateButtonColor ?? buttonColors[shouldSwap ^ method.enabled ? 1 : 0];
                    if (Button != null)
                        Button.appliedColors = colorChanger.colors;

                    if (joystickMenu && buttonIndex == joystickButtonSelected)
                    {
                        joystickSelectedButton = method.name;

                        if (!colorChanger.colors.transparent)
                        {
                            ExtGradient gradient = colorChanger.colors.Clone();
                            gradient.SetColor(0, Color.red);

                            colorChanger.colors = gradient;
                        }
                    }
                }
                else
                    Coroutines.instance.StartCoroutine(ButtonClick(buttonIndex, buttonObject.GetComponent<Renderer>()));

                FollowMenuSettings(buttonObject, shouldSwap ? method.enabled : !method.enabled);
            }
            TextMeshPro buttonText = new GameObject
            {
                transform = { parent = canvasObj.transform }
            }.AddComponent<TextMeshPro>();

            UpdateButtonText updater = buttonText.gameObject.AddComponent<UpdateButtonText>();
            updater.hasSettingsButton = hasSettingsButton;
            updater.widthScale = templateButtonWidth * templateMenuWidth;
            updater.Init(method, buttonIndex, offset, columnY);
            updater.UpdateText();

            if (addingTiles)
            {
                buttonText.rectTransform.sizeDelta = new Vector2((thinMenu ? 0.9f : 1.3f) * templateButtonWidth * templateMenuWidth * 0.3f * 0.92f, ButtonSize * 0.8f * templateButtonHeight * templateRowHeight * 0.3825f * 0.92f);
                buttonText.alignment = buttonIndex >= TileHeader ? TextAlignmentOptions.Midline : TextAlignmentOptions.Center;

                if (buttonIndex >= TileHeader)
                {
                    // One size for all pictures, and the menu's tight letters hide the colons at half size
                    buttonText.fontSizeMax = buttonText.rectTransform.sizeDelta.y * 5f;
                    buttonText.characterSpacing = 0f;

                    // Pictures reach above the line that gets centered
                    buttonText.rectTransform.localPosition += new Vector3(0f, 0f, buttonText.rectTransform.sizeDelta.y * -0.12f);
                }
            }
        }

        private static string HomeTarget => homeButton ? "Global Home" : "Global Return";
        private const float CornerIconScale = 0.2991453f;
        private static int leftCornerButtons;
        private static int rightCornerButtons;

        // Each side fills from its own corner towards the middle, so the buttons never share a spot
        public static float NextCornerY(bool left)
        {
            float inset = (thinMenu ? 0.45f : 0.7f) - 0.16f * (left ? leftCornerButtons++ : rightCornerButtons++);
            return left ? inset : -inset;
        }

        public static void AddDebugButton()
        {
            float cornerY = NextCornerY(true);
            bool infoScreenEnabled = Manager.GetIndex("Info Screen").enabled;

            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardActive())
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            buttonObject.transform.localPosition = new Vector3(0.56f, cornerY, -0.58f - StretchLength);

            buttonObject.AddComponent<ButtonCollider>().relatedText = "Info Screen";

            ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
            colorChanger.colors = buttonColors[infoScreenEnabled ^ swapButtonColors ? 0 : 1];

            FollowMenuSettings(buttonObject, infoScreenEnabled ^ swapButtonColors);

            Image debugImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (debugIcon == null)
                debugIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.debug.png");

            if (debugMat == null)
                debugMat = new Material(debugImage.material);

            debugImage.material = debugMat;
            debugImage.material.SetTexture("_MainTex", debugIcon);
            debugImage.AddComponent<UIColors>().colors = textColors[1];

            RectTransform imageTransform = debugImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = new Vector3(.064f, cornerY * CornerIconScale, (-0.58f - StretchLength) / 2.6f);

            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(debugImage);
        }

        public static void AddDonateButton()
        {
            float cornerY = NextCornerY(true);
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardActive())
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            buttonObject.transform.localPosition = new Vector3(0.56f, cornerY, -0.58f - StretchLength);

            buttonObject.AddComponent<ButtonCollider>().relatedText = "Donate Button";

            ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
            colorChanger.colors = buttonColors[swapButtonColors ? 1 : 0];

            FollowMenuSettings(buttonObject, !swapButtonColors);

            Image donateImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (donateIcon == null)
                donateIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.donate.png");

            if (donateMat == null)
                donateMat = new Material(donateImage.material);

            donateImage.material = donateMat;
            donateImage.material.SetTexture("_MainTex", donateIcon);
            donateImage.AddComponent<UIColors>().colors = textColors[1];

            RectTransform imageTransform = donateImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = new Vector3(.064f, cornerY * CornerIconScale, (-0.58f - StretchLength) / 2.6f);

            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(donateImage);
        }

        public static void AddUpdateButton()
        {
            float cornerY = NextCornerY(true);
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardActive())
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            buttonObject.transform.localPosition = new Vector3(0.56f, cornerY, -0.58f - StretchLength);

            buttonObject.AddComponent<ButtonCollider>().relatedText = "Update Button";

            ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
            colorChanger.colors = buttonColors[swapButtonColors ? 1 : 0];

            FollowMenuSettings(buttonObject, !swapButtonColors);

            Image updateImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (updateIcon == null)
                updateIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.update.png");

            if (updateMat == null)
                updateMat = new Material(updateImage.material);

            updateImage.material = updateMat;
            updateImage.material.SetTexture("_MainTex", updateIcon);
            updateImage.AddComponent<UIColors>().colors = textColors[1];

            RectTransform imageTransform = updateImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = new Vector3(.064f, cornerY * CornerIconScale, (-0.58f - StretchLength) / 2.6f);

            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(updateImage);
        }

        // Swapping only the mesh keeps the transform, outline segments and collision children working as they do for the cube.
        // Every shape fits the cube's -0.5..0.5 bounds, so the existing menu scale still sizes it.
        private static readonly Mesh[] menuShapeMeshes = new Mesh[6];
        private static readonly PrimitiveType[] menuShapeTypes = { PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Capsule, PrimitiveType.Cylinder, PrimitiveType.Cube };

        internal static Mesh GetMenuShapeMesh(int shape)
        {
            shape = Mathf.Clamp(shape, 0, menuShapeTypes.Length - 1);
            if (menuShapeMeshes[shape] != null)
                return menuShapeMeshes[shape];

            GameObject temp = GameObject.CreatePrimitive(menuShapeTypes[shape]);
            Mesh source = temp.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.Destroy(temp);

            Mesh mesh = new Mesh { name = "MenuShape" + shape, vertices = source.vertices, normals = source.normals, uv = source.uv, triangles = source.triangles };

            // Cylinders and capsules stand along Y; turn them to run through the menu's thin axis (X) so the face is round
            if (menuShapeTypes[shape] == PrimitiveType.Cylinder || menuShapeTypes[shape] == PrimitiveType.Capsule)
            {
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = new Vector3(-vertices[i].y * 0.5f, vertices[i].x, vertices[i].z);
                    normals[i] = new Vector3(-normals[i].y, normals[i].x, normals[i].z);
                }
                mesh.vertices = vertices;
                mesh.normals = normals;
            }

            mesh.RecalculateBounds();
            return menuShapeMeshes[shape] = mesh;
        }

        public static void AddReturnButton(bool home, bool centerDisconnect = false)
        {
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardActive())
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            bool left = home ? leftHomeButton : leftExitButton && !centerDisconnect;
            bool wideRow = pageButtonType == 8 && !home && !left;
            float cornerY = wideRow ? 0f : NextCornerY(left);
            buttonObject.transform.localPosition = new Vector3(0.56f, cornerY, -0.58f - StretchLength);

            if (wideRow)
            {
                float retRow = (_pageSize - 1) * ButtonDistance;
                buttonObject.transform.localScale = new Vector3(0.09f, (thinMenu ? 0.9f : 1.3f) * 0.34f, ButtonSize * 0.8f);
                buttonObject.transform.localPosition = new Vector3(0.56f, 0f, 0.28f - retRow);
            }

            string target = home ? "Global Home" : centerDisconnect ? "Disconnect" : "Global Return";
            buttonObject.AddComponent<ButtonCollider>().relatedText = target;

            if (lastClickedName != target)
            {
                ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
                colorChanger.colors = templateReturnColor ?? buttonColors[swapButtonColors ? 1 : 0];
            }
            else
                Coroutines.instance.StartCoroutine(ButtonClick(-99, buttonObject.GetComponent<Renderer>()));

            FollowMenuSettings(buttonObject, !swapButtonColors);

            Image returnImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();

            if (home)
            {
                if (homeIcon == null)
                    homeIcon = LoadIconTexture("home");

                if (homeMat == null)
                    homeMat = new Material(returnImage.material);
            }
            else
            {
                if (returnIcon == null)
                    returnIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.return.png");

                if (returnMat == null)
                    returnMat = new Material(returnImage.material);
            }

            returnImage.material = home ? homeMat : returnMat;
            returnImage.material.SetTexture("_MainTex", home ? homeIcon : returnIcon);
            returnImage.AddComponent<UIColors>().colors = textColors[1];

            RectTransform imageTransform = returnImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = new Vector3(.064f, cornerY * CornerIconScale, (-0.58f - StretchLength) / 2.6f);
            if (wideRow)
                imageTransform.localPosition = new Vector3(.064f, 0f, 0.109f - (_pageSize - 1) * ButtonDistance / 2.55f);

            if (MenuRetroTheme.Active != RetroStyle.None && !left)
            {
                // Retro themes move the Start (Search) button to the left end of the taskbar, so put the
                // return button just past the right edge of the taskbar instead of shifted toward the middle.
                float targetY = -(menuBackground.transform.localScale.y / 2f + (home ? 0.2f : 0.08f));
                float deltaY = targetY - buttonObject.transform.localPosition.y;
                buttonObject.transform.localPosition = new Vector3(buttonObject.transform.localPosition.x, targetY, buttonObject.transform.localPosition.z);
                imageTransform.localPosition += new Vector3(0f, deltaY * CornerIconScale, 0f);
            }

            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(returnImage);
        }

        private static float IncrementalEdge() =>
            templateButtonWidth < 1f
                ? (thinMenu ? 0.45f : 0.65f) * templateButtonWidth * templateMenuWidth - 0.051f
                : (thinMenu ? 0.399f : 0.599f) * templateMenuWidth;

        private static void AddSlider(GameObject track, Module method)
        {
            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(fill.GetComponent<BoxCollider>());
            fill.transform.parent = menuLayout;
            fill.transform.localRotation = Quaternion.identity;
            fill.transform.localScale = new Vector3(track.transform.localScale.x * 1.02f, track.transform.localScale.y, track.transform.localScale.z);
            fill.transform.localPosition = track.transform.localPosition;

            fill.AddComponent<ObjectColors>().colors = buttonColors[1];

            MenuSlider slider = track.AddComponent<MenuSlider>();
            slider.module = method;
            slider.fill = fill.transform;

            if (roundMenu)
            {
                slider.bevel = 0.02f * roundingAmount;
                slider.rounded = RoundMenuObject(fill);
            }
        }

        public static void RenderIncrementalButton(bool increment, float offset, int buttonIndex, Module method, float columnY = 0f)
        {
            if (!method.label)
            {
                GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (!UI.IsKeyboardActive())
                    buttonObject.layer = 2;

                buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                buttonObject.transform.parent = menuLayout;
                buttonObject.transform.localRotation = Quaternion.identity;

                buttonObject.transform.localScale = new Vector3(0.09f, 0.102f * Mathf.Clamp(templateMenuWidth * 1.6f, 0.5f, 1f), ButtonSize * 0.8f);
                buttonObject.transform.localPosition = new Vector3(0.56f, IncrementalEdge() + columnY, 0.28f - offset);

                ButtonCollider button = buttonObject.AddComponent<ButtonCollider>();
                button.relatedText = method.name;
                button.incremental = true;
                button.positive = increment;

                if (increment)
                    buttonObject.transform.localPosition = new Vector3(buttonObject.transform.localPosition.x, -buttonObject.transform.localPosition.y + 2f * columnY, buttonObject.transform.localPosition.z);

                if (lastClickedName != method.name + (increment ? "+" : "-"))
                {
                    ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
                    colorChanger.colors = buttonColors[0];
                }
                else
                    Coroutines.instance.StartCoroutine(ButtonClick(buttonIndex, buttonObject.GetComponent<Renderer>()));

                FollowMenuSettings(buttonObject);
            }

            RenderIncrementalText(increment, offset, columnY: columnY);
        }

        public static void RenderDropdownButton(bool up, float offset, int buttonIndex, Module method, float columnY = 0f)
        {
            if (!method.label)
            {
                GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (!UI.IsKeyboardActive())
                    buttonObject.layer = 2;

                buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                buttonObject.transform.parent = menuLayout;
                buttonObject.transform.localRotation = Quaternion.identity;

                buttonObject.transform.localScale = new Vector3(0.09f, 0.102f * Mathf.Clamp(templateMenuWidth * 1.6f, 0.5f, 1f), ButtonSize * 0.8f);
                buttonObject.transform.localPosition = new Vector3(0.56f, -IncrementalEdge() + columnY, 0.28f - offset);

                ButtonCollider button = buttonObject.AddComponent<ButtonCollider>();
                button.relatedText = method.name + (up ? " DropdownUp" : " Dropdown");
                if (up)
                    button.dropdownClose = true;
                else
                    button.dropdownFor = method.name;

                if (lastClickedName != button.relatedText)
                {
                    ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
                    colorChanger.colors = buttonColors[0];
                }
                else
                    Coroutines.instance.StartCoroutine(ButtonClick(buttonIndex, buttonObject.GetComponent<Renderer>()));

                FollowMenuSettings(buttonObject);
            }

            RenderDropdownText(up, offset, columnY: columnY);
        }

        public static void RenderDropdownText(bool up, float offset, float columnY = 0f)
        {
            TextMeshPro buttonText = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<TextMeshPro>();

            buttonText.font = activeFont;
            buttonText.text = "V";
            buttonText.richText = true;
            buttonText.fontSize = 1;
            buttonText.AddComponent<UIColors>().colors = textColors[1];

            buttonText.alignment = TextAlignmentOptions.Center;
            buttonText.fontStyle = activeFontStyle & ~FontStyles.Italic;
            buttonText.enableAutoSizing = true;
            buttonText.fontSizeMin = 0;

            RectTransform textTransform = buttonText.GetComponent<RectTransform>();
            textTransform.sizeDelta = new Vector2(.2f, .03f * (ButtonSize / 0.1f));
            if (noAutoSizeText)
                textTransform.sizeDelta = new Vector2(9f, 0.015f * overflowTextScale);

            if (hideTextOnCamera)
                textTransform.gameObject.layer = 19;

            textTransform.localPosition = new Vector3(.064f, -IncrementalEdge() * 0.3005f + columnY * menuLayout.localScale.y, .111f - offset / 2.6f);
            textTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            if (up)
                textTransform.localScale = new Vector3(textTransform.localScale.x, -textTransform.localScale.y, textTransform.localScale.z);

            FollowMenuSettings(buttonText);
        }

        private static readonly Dictionary<string, Texture2D> iconTextures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> iconMaterials = new Dictionary<string, Material>();
        private static Module searchBarModule;

        public static void CreateIconButton(string relatedText, string icon, Vector2 position, float columnY, Vector3 scale, string settingsFor = null, string favoriteFor = null, string bindFor = null, int iconColorIndex = 1, ExtGradient colors = null)
        {
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardActive())
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = scale;
            buttonObject.transform.localPosition = new Vector3(0.56f, position.x + columnY, position.y);

            ButtonCollider button = buttonObject.AddComponent<ButtonCollider>();
            button.relatedText = relatedText;
            button.settingsFor = settingsFor;
            button.favoriteFor = favoriteFor;
            button.bindFor = bindFor;

            ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
            colorChanger.colors = colors ?? buttonColors[0];

            FollowMenuSettings(buttonObject);

            Image iconImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();

            if (!iconTextures.TryGetValue(icon, out Texture2D texture) || texture == null)
                iconTextures[icon] = texture = LoadIconTexture(icon);

            if (!iconMaterials.TryGetValue(icon, out Material material) || material == null)
                iconMaterials[icon] = material = new Material(iconImage.material);

            iconImage.material = material;
            iconImage.material.SetTexture("_MainTex", texture);
            iconImage.AddComponent<UIColors>().colors = textColors[iconColorIndex];

            RectTransform imageTransform = iconImage.GetComponent<RectTransform>();
            float size = 0.03f * (scale.z / 0.08f);
            imageTransform.sizeDelta = new Vector2(size, size);
            imageTransform.localPosition = new Vector3(.064f, position.x * 0.3f + columnY * menuLayout.localScale.y, position.y / 2.6f + 0.0033f);
            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            if (hideTextOnCamera)
                imageTransform.gameObject.layer = 19;

            FollowMenuSettings(iconImage);
        }

        public static void RenderFavoriteButton(Module method, float offset, float columnY = 0f) =>
            CreateIconButton(method.name + " Favorite", "heart", new Vector2((thinMenu ? -0.399f : -0.599f) * templateMenuWidth, 0.28f - offset), columnY,
                new Vector3(0.09f, 0.102f * 0.9f, ButtonSize * 0.8f * 0.9f), favoriteFor: method.name, iconColorIndex: favorites.Contains(method.name) ? 2 : 1);

        public static void RenderBindButton(Module method, float offset, float columnY = 0f) =>
            CreateIconButton(method.name + " Bind", "update", new Vector2((thinMenu ? -0.399f : -0.599f) * templateMenuWidth, 0.28f - offset), columnY,
                new Vector3(0.09f, 0.102f * 0.9f, ButtonSize * 0.8f * 0.9f), bindFor: method.name, iconColorIndex: method.customBind != null || method.rebindKey != null ? 2 : 1);

        public static void AddTemplateSideIcons()
        {
            (string target, string icon)[] icons = { ("Join Discord", "discord"), ("Settings", "settings"), ("Disconnect", "return"), ("Search", "search") };
            float top = menuBackground.transform.localPosition.z + menuBackground.transform.localScale.z / 2f;
            float sideY = -(menuBackground.transform.localScale.y / 2f + 0.07f);
            for (int i = 0; i < icons.Length; i++)
                CreateIconButton(icons[i].target, icons[i].icon, new Vector2(sideY, top - 0.045f - i * 0.1f), 0f, new Vector3(0.09f, 0.102f, 0.08f));
        }

        public static int quickCategoryOffset;
        public static int quickPlayerOffset;

        public static bool QuickActive => (templateQuirks & QuirkQuickUI) != 0;

        // The quick menu is laid out in pixels from the top left of its board, 688 by 753 at the normal size
        private const float QuickZ = 1f / 753f;
        private const float QuickY = QuickZ * 1.275f;

        // TMP auto size moves in steps of 0.05, far too coarse for text this small
        private const float QuickTextScale = 0.02f;

        private static float quickHalf, quickTop, quickWidth, quickHeight;
        private static int quickRows = 4;
        private static float quickTextTime;

        private static readonly ExtGradient QuickBar = QuickSolid(28, 32, 40);
        private static readonly ExtGradient QuickTab = QuickSolid(20, 26, 33);
        private static readonly ExtGradient QuickPill = QuickSolid(11, 12, 14);
        private static readonly ExtGradient QuickTrack = QuickSolid(8, 11, 15);
        private static readonly ExtGradient QuickHandle = QuickSolid(34, 69, 76);
        private static readonly ExtGradient QuickSection = QuickSolid(46, 101, 112);
        private static readonly Color32 QuickIconColor = new Color32(43, 171, 194, 255);
        private static readonly Color32 QuickDimColor = new Color32(32, 102, 117, 255);
        private static readonly Color32 QuickLitColor = new Color32(106, 227, 249, 255);

        // Cells of quick0.png and quick1.png, 25 in each
        private static readonly Dictionary<string, int> quickIcons = new Dictionary<string, int>
        {
            { "Join Discord", 28 }, { "Settings", 6 }, { "Friends", 22 }, { "Players", 2 }, { "Favorite Mods", 29 }, { "Enabled Mods", 13 }, { "New Mods", 1 }, { "Room Mods", 26 }, { "Important Mods", 30 },
            { "Safety Mods", 23 }, { "Movement Mods", 31 }, { "Rig Mods", 27 }, { "Gamemode Mods", 32 }, { "Visual Mods", 33 }, { "Fun Mods", 34 },
            { "Seasonal Mods", 38 }, { "Regional Mods", 39 }, { "Holdable Mods", 40 }, { "Identity & Cosmetic Mods", 41 }, { "Sound Mods", 4 }, { "Projectile Mods", 42 },
            { "Building Block Mods", 43 }, { "Entity Mods", 44 }, { "Overpowered Mods", 25 }, { "Experimental Mods", 45 }, { "Detected Mods", 17 }, { "Legacy Mods", 46 }, { "Achievements", 47 },
            { "Credits", 22 }, { "Patreon Mods", 5 }
        };

        private static ExtGradient QuickSolid(byte r, byte g, byte b) => new ExtGradient { colors = ExtGradient.GetSolidGradient(new Color32(r, g, b, 255)) };

        private static void SizeQuickBoard()
        {
            Transform board = menuBackground.transform;
            quickRows = longMenu ? Mathf.Max(4, Mathf.CeilToInt(GetModules().Length / 3f)) : 4;
            float extra = (quickRows - 4) * 131f * QuickZ;
            board.localScale += new Vector3(0f, 0f, extra);
            board.localPosition -= new Vector3(0f, 0f, extra / 2f);

            quickHalf = board.localScale.y / 2f;
            quickTop = board.localPosition.z + board.localScale.z / 2f;
            quickWidth = board.localScale.y / QuickY;
            quickHeight = board.localScale.z / QuickZ;
        }

        private static Vector3 QuickPoint(float x, float y, float depth) => new Vector3(depth, quickHalf - x * QuickY, quickTop - y * QuickZ);

        private static void PlaceQuickPanel(GameObject panel, Rect rect, float depth = 0.56f)
        {
            panel.transform.localScale = new Vector3(0.09f, rect.width * QuickY, rect.height * QuickZ);
            panel.transform.localPosition = QuickPoint(rect.center.x, rect.center.y, depth);
        }

        private static void PlaceQuickGraphic(RectTransform graphic, Rect rect)
        {
            Vector3 point = QuickPoint(rect.center.x, rect.center.y, 0f);
            graphic.sizeDelta = new Vector2(rect.width * QuickY * 0.3f, rect.height * QuickZ * 0.3825f);
            graphic.localPosition = new Vector3(0.064f, point.y * 0.3f, point.z * 0.3825f);
            graphic.localRotation = Quaternion.Euler(180f, 90f, 90f);

            if (hideTextOnCamera)
                graphic.gameObject.layer = 19;
        }

        private static void PlaceQuickText(TextMeshPro label, Rect rect, float size)
        {
            PlaceQuickGraphic(label.rectTransform, rect);
            label.rectTransform.localScale = Vector3.one * QuickTextScale;
            label.rectTransform.sizeDelta /= QuickTextScale;
            label.fontSizeMax = size * QuickZ * 3.825f / QuickTextScale;
        }

        // Returns the visible object, or the one with the collider when it can be pressed
        private static GameObject AddQuickPanel(Rect rect, ExtGradient colors, float radius, string target = null, float depth = 0.56f, bool outline = false)
        {
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.parent = menuLayout;
            panel.transform.localRotation = Quaternion.identity;
            PlaceQuickPanel(panel, rect, depth);

            if (target == null)
                UnityEngine.Object.Destroy(panel.GetComponent<BoxCollider>());
            else
            {
                if (!UI.IsKeyboardActive())
                    panel.layer = 2;

                panel.GetComponent<BoxCollider>().isTrigger = true;
                panel.AddComponent<ButtonCollider>().relatedText = target;
            }

            if (colors == null)
            {
                UnityEngine.Object.Destroy(panel.GetComponent<Renderer>());
                return panel;
            }

            panel.AddComponent<ObjectColors>().colors = colors;

            if (outline)
                FollowMenuSettings(panel, false);
            else if (roundMenu && radius > 0f && MenuRetroTheme.Active == RetroStyle.None && !MenuCircleLayout.Active)
            {
                GameObject rounded = RoundMenuObject(panel, Mathf.Min(radius, rect.width / 2f, rect.height / 2f) * QuickZ / Mathf.Max(roundingAmount, 0.01f));
                return target == null ? rounded : panel;
            }

            return panel;
        }

        private static TextMeshPro AddQuickText(string text, Rect rect, float size, TextAlignmentOptions alignment, ExtGradient colors)
        {
            TextMeshPro label = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
            label.font = activeFont;
            label.text = text;
            label.richText = true;
            label.AddComponent<UIColors>().colors = colors;
            label.fontSize = 1;
            label.SafeSetFontStyle(activeFontStyle);
            label.SafeSetAlignment(alignment);
            label.SafeSetOverflowMode(TextOverflowModes.Overflow);
            label.enableAutoSizing = true;
            label.fontSizeMin = 0;

            PlaceQuickText(label, rect, size);
            FollowMenuSettings(label);
            return label;
        }

        private static void AddQuickIcon(int icon, float x, float y, float size, Color color, bool flipX = false, bool flipY = false)
        {
            const float cell = 102f / 512f;

            RawImage image = new GameObject("QuickIcon").AddComponent<RawImage>();
            image.transform.SetParent(canvasObj.transform, false);
            image.texture = LoadIconTexture("quick" + icon / 25);
            image.enabled = image.texture.width > 2;
            image.color = color;

            int column = icon % 5, row = icon % 25 / 5;
            image.uvRect = new Rect(column * cell + (flipX ? cell : 0f) + 1f / 512f, 1f - (row + (flipY ? 0f : 1f)) * cell - 1f / 512f, flipX ? -cell : cell, flipY ? -cell : cell);

            size *= 102f / 92f;
            PlaceQuickGraphic(image.rectTransform, new Rect(x - size / 2f, y - size / 2f, size, size));
            FollowMenuSettings(image);
        }

        private static void AddQuickAvatar(float x, float y, float size)
        {
            Sprite circle = Libraries.Interface.ProfilePicture.Circle;

            Image ring = new GameObject("QuickAvatarRing").AddComponent<Image>();
            ring.transform.SetParent(canvasObj.transform, false);
            ring.sprite = circle;
            ring.color = new Color32(55, 64, 79, 255);
            PlaceQuickGraphic(ring.rectTransform, new Rect(x - size * 0.54f, y - size * 0.54f, size * 1.08f, size * 1.08f));

            Image mask = new GameObject("QuickAvatar").AddComponent<Image>();
            mask.transform.SetParent(canvasObj.transform, false);
            mask.sprite = circle;
            PlaceQuickGraphic(mask.rectTransform, new Rect(x - size / 2f, y - size / 2f, size, size));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            RawImage picture = new GameObject("QuickAvatarPicture").AddComponent<RawImage>();
            picture.transform.SetParent(mask.transform, false);
            picture.texture = Libraries.Interface.ProfilePicture.Texture;
            picture.rectTransform.anchorMin = Vector2.zero;
            picture.rectTransform.anchorMax = Vector2.one;
            picture.rectTransform.offsetMin = Vector2.zero;
            picture.rectTransform.offsetMax = Vector2.zero;

            if (hideTextOnCamera)
                picture.gameObject.layer = 19;
        }

        public static void RefreshQuickText()
        {
            if (quickClock == null || Time.unscaledTime < quickTextTime)
                return;

            quickTextTime = Time.unscaledTime + 0.5f;
            quickClock.text = DateTime.Now.ToString("h:mm'<size=65%>'tt");
            quickStats.text = $"FPS: {lastDeltaTime}   PING: {(Photon.Pun.PhotonNetwork.IsConnected ? Photon.Pun.PhotonNetwork.GetPing().ToString() : "--")}";
        }

        public static void AddQuickUI()
        {
            float right = quickWidth, bottom = quickHeight;
            bool prompt = CurrentPrompt != null;
            string category = Manager.CurrentCategoryName;

            AddQuickPanel(new Rect(0f, -60f, 268f, 52f), QuickTab, 10f);
            quickStats = AddQuickText("", new Rect(20f, -60f, 228f, 52f), 18f, TextAlignmentOptions.Center, textColors[1]);

            AddQuickPanel(new Rect(3f, 3f, right - 6f, 62f), QuickBar, 5f, depth: 0.55f);
            AddQuickAvatar(32f, 34f, 46f);
            string nick = Photon.Pun.PhotonNetwork.NickName;
            AddQuickText(string.IsNullOrEmpty(nick) ? "Player" : nick, new Rect(64f, 9f, 200f, 26f), 19f, TextAlignmentOptions.Left, textColors[2]);
            AddQuickIcon(24, 71f, 45f, 14f, new Color32(84, 230, 81, 255));
            AddQuickText("Online", new Rect(85f, 32f, 180f, 26f), 18f, TextAlignmentOptions.Left, textColors[1]);
            quickClock = AddQuickText("", new Rect(right / 2f - 74f, 12f, 148f, 44f), 35f, TextAlignmentOptions.Center, textColors[1]);
            AddQuickPanel(new Rect(right - 135f, 11f, 122f, 34f), buttonColors[0], 0f, outline: true);
            AddQuickText("v" + PluginInfo.Version, new Rect(right - 129f, 11f, 110f, 34f), 21f, TextAlignmentOptions.Center, textColors[1]);
            quickTextTime = 0f;
            RefreshQuickText();

            float titleX = 43f;
            if (category != "Main" && !disableReturnButton)
            {
                titleX = 91f;
                AddQuickPanel(new Rect(34f, 80f, 52f, 52f), null, 0f, "Global Return");
                AddQuickIcon(8, 60f, 106f, 36f, QuickIconColor);
            }

            if (!inTextInput || prompt)
                AddQuickText(Strings.FollowMenuSettings(category == "Main" ? "Launch Pad" : category), new Rect(titleX, 82f, right - 170f - titleX, 48f), 32f, TextAlignmentOptions.Left, textColors[0]);

            AddQuickPanel(new Rect(right - 162f, 78f, 56f, 56f), null, 0f, "Enabled Mods");
            AddQuickIcon(13, right - 134f, 106f, 40f, category == "Enabled Mods" ? QuickLitColor : QuickIconColor);
            AddQuickPanel(new Rect(right - 95f, 78f, 56f, 56f), null, 0f, "Search");
            bool searchPicked = joystickMenu && joystickMenuSearching && lastRenderButtons != null && joystickButtonSelected == lastRenderButtons.Length;
            if (searchPicked)
                joystickSelectedButton = "Search";

            AddQuickIcon(12, right - 67f, 106f, 40f, searchPicked ? new Color32(255, 0, 0, 255) : isSearching ? QuickLitColor : QuickIconColor);

            AddQuickPanel(new Rect(3f, bottom - 88f, right - 6f, 85f), QuickBar, 5f, depth: 0.55f);
            bool pages = !disablePageButtons && !pageScrolling;
            if (!prompt)
            {
                List<(string target, string text, int icon, bool flip)> pills = new List<(string, string, int, bool)> { ("Global Home", "Home", 7, false) };
                if (!disableDisconnectButton)
                    pills.Add(("Disconnect", "Leave", 14, false));

                if (pages)
                {
                    pills.Insert(0, ("PreviousPage", "Previous", 9, false));
                    pills.Add(("NextPage", "Next", 9, true));
                }

                float step = (right - 56f) / 4f;
                float left = (right - step * pills.Count) / 2f + 7f;
                foreach (var (target, text, icon, flip) in pills)
                {
                    AddQuickPanel(new Rect(left, bottom - 73f, step - 14f, 56f), lastClickedName == target ? buttonColors[1] : QuickPill, 28f, target);
                    TextMeshPro label = AddQuickText(Strings.FollowMenuSettings(text), new Rect(left + 40f, bottom - 73f, step - 60f, 56f), 17f, TextAlignmentOptions.Center, textColors[1]);
                    float half = Mathf.Min(label.preferredWidth * QuickTextScale / 0.3f / QuickY, step - 60f) / 2f;
                    AddQuickIcon(icon, left + step / 2f + 10f - half - 18f, bottom - 45f, 21f, QuickIconColor, flip);
                    left += step;
                }

                if (pages && Manager.LastPage > 0)
                    AddQuickScrollbar();
            }

            List<Module> categories = new List<Module>();
            foreach (Module main in Manager.modules["Main"])
                if (main != null && (main.name == "Enabled Mods" || Manager.modules.ContainsKey(main.name)))
                    categories.Add(main);

            Modules.Categories.Settings.RefreshPlayerButtons();

            AddQuickWing(false, quickLeftOpen, "Categories", categories, ref quickCategoryOffset, "QuickCategories", "QuickLeftWing");
            AddQuickWing(true, quickRightOpen, "Players", Manager.modules["Players"].Skip(1).ToList(), ref quickPlayerOffset, "QuickPlayers", "QuickRightWing");

            bool muted = Manager.GetIndex("Mute Microphone").enabled;
            AddQuickSquare(-97f, "Mute Microphone", muted ? 16 : 15, muted ? new Color32(242, 72, 72, 255) : QuickLitColor);
            AddQuickSquare(right + 33f, "Safety Mods", 17, QuickLitColor);

            (string target, string opens, int icon)[] tabs = { ("Global Home", "Main", 0), ("New Mods", "New Mods", 1), ("Players", "Players", 2), ("Visual Mods", "Visual Mods", 3), ("Sound Mods", "Sound Mods", 4), ("Favorite Mods", "Favorite Mods", 5), ("Settings", "Settings", 6) };
            int active = Array.FindIndex(tabs, tab => tab.opens == category);
            if (active < 0)
                active = category.Contains("Settings") || category == Modules.Categories.Settings.DropdownCategory ? 6 : 0;

            const float tabWidth = 80.6f;
            float tabLeft = (right - tabs.Length * tabWidth) / 2f;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = i == active;
                AddQuickPanel(new Rect(tabLeft + i * tabWidth + 1f, bottom - 14f, tabWidth - 2f, on ? 87f : 79f), on ? buttonColors[1] : QuickTab, 10f, tabs[i].target, 0.5f);
                AddQuickIcon(tabs[i].icon, tabLeft + (i + 0.5f) * tabWidth, bottom + (on ? 41f : 34f), 40f, on ? QuickLitColor : QuickDimColor);
            }
        }

        private static void AddQuickSquare(float x, string target, int icon, Color color)
        {
            AddQuickPanel(new Rect(x + 3f, quickHeight + 5f, 58f, 58f), buttonColors[0], 0f, target, outline: true);
            AddQuickIcon(icon, x + 32f, quickHeight + 34f, 36f, color);
        }

        private static void AddQuickCorner()
        {
            if (enableDebugButton)
                AddQuickSquare(-171f, "Info Screen", 30, Manager.GetIndex("Info Screen").enabled ? QuickLitColor : QuickIconColor);
            else if (!acceptedDonations)
                AddQuickSquare(-171f, "Donate Button", 40, QuickIconColor);
            else if (ServerData.OutdatedVersion)
                AddQuickSquare(-171f, "Update Button", 1, QuickIconColor);
        }

        private static void AddQuickScrollbar()
        {
            Rect area = new Rect(quickWidth - 31f, 146f, 16f, quickHeight - 248f);
            AddQuickPanel(area, QuickTrack, 8f);

            float length = Mathf.Max(48f, area.height / (Manager.LastPage + 1));
            Rect knob = new Rect(area.x, area.y, area.width, length);

            MenuScrollbar scrollbar = AddQuickPanel(new Rect(area.x - 8f, area.y, area.width + 16f, area.height), null, 0f, "").AddComponent<MenuScrollbar>();
            UnityEngine.Object.Destroy(scrollbar.GetComponent<ButtonCollider>());
            scrollbar.handle = AddQuickPanel(knob, QuickHandle, 8f, depth: 0.58f).transform;
            scrollbar.text = AddQuickText("", knob, 15f, TextAlignmentOptions.Center, textColors[1]);
            scrollbar.label = scrollbar.text.rectTransform;
            scrollbar.top = quickTop - (area.y + length / 2f) * QuickZ;
            scrollbar.bottom = quickTop - (area.yMax - length / 2f) * QuickZ;
            scrollbar.Place(pageNumber);
        }

        private static void AddQuickWing(bool mirror, bool open, string title, List<Module> items, ref int offset, string scrollName, string handleName)
        {
            const float wingWidth = 252f, handleWidth = 48f, wingTop = 98f;

            Rect Side(float x, float y, float width, float height) => new Rect(mirror ? quickWidth - x - width : x, y, width, height);

            float bottom = quickHeight - 35f;
            float edge = open ? -wingWidth : 0f;
            AddQuickPanel(Side(edge - handleWidth, wingTop, handleWidth + 20f, bottom - wingTop), QuickTab, 20f, handleName, 0.49f);
            AddQuickIcon(18, mirror ? quickWidth - edge + 24f : edge - 24f, 134f, 30f, QuickIconColor, mirror);

            if (!open)
                return;

            AddQuickPanel(Side(edge, wingTop, wingWidth + 12f, bottom - wingTop), menuBackgroundColor, 0f, depth: 0.495f);
            AddQuickPanel(Side(edge + 3f, wingTop + 3f, wingWidth - 3f, 54f), QuickBar, 5f, depth: 0.505f);
            AddQuickText(Strings.FollowMenuSettings(title), Side(edge + 10f, wingTop + 3f, wingWidth - 20f, 54f), 25f, TextAlignmentOptions.Center, QuickSection);

            const float pitch = 79f;
            float top = wingTop + 70f;
            int rows = Mathf.Max(1, (int)((bottom - top - 40f) / pitch));
            offset = Mathf.Clamp(offset, 0, Mathf.Max(0, items.Count - rows));

            for (int i = 0; i < rows && offset + i < items.Count; i++)
            {
                Module item = items[offset + i];
                Rect row = Side(edge + 19f, top + i * pitch, 210f, 60f);
                string text = Strings.FollowMenuSettings(item.RenderName);
                if (item.label)
                {
                    AddQuickText(text, row, 20f, TextAlignmentOptions.Center, textColors[1]);
                    continue;
                }

                bool on = item.name == Manager.CurrentCategoryName;
                AddQuickPanel(row, buttonColors[on ? 1 : 0], 0f, item.name, 0.51f, true);
                AddQuickIcon(quickIcons.TryGetValue(item.name, out int icon) ? icon : mirror ? 27 : 48, row.x + 32f, row.center.y, 38f, on ? QuickLitColor : QuickIconColor);
                AddQuickText(text, new Rect(row.x + 64f, row.y + 4f, 118f, row.height - 8f), 18f, TextAlignmentOptions.Left, textColors[on ? 2 : 1]);
                AddQuickIcon(11, row.xMax - 17f, row.center.y, 20f, QuickDimColor);
            }

            if (items.Count <= rows)
                return;

            Rect track = Side(-16f, top - 3f, 13f, rows * pitch - 13f);
            AddQuickPanel(track, QuickTrack, 7f, depth: 0.5f);
            AddQuickPanel(new Rect(track.x, track.y + track.height * offset / items.Count, track.width, track.height * rows / items.Count), QuickHandle, 7f, depth: 0.505f);

            for (int i = 0; i < 2; i++)
            {
                Rect arrow = Side(edge + 19f + i * 108f, bottom - 47f, 102f, 34f);
                AddQuickPanel(arrow, buttonColors[0], 0f, scrollName + (i == 0 ? "Up" : "Down"), 0.51f, true);
                AddQuickIcon(10, arrow.center.x, arrow.center.y, 22f, QuickIconColor, flipY: i == 1);
            }
        }

        private static Rect QuickTile(int index)
        {
            int columns = DoubleMenuActive ? 6 : 3;
            float pitchX = (quickWidth - 138f) / columns, pitchY = (quickHeight - 230f) / quickRows;
            return new Rect(80f + index % columns * pitchX, 146f + index / columns * pitchY, pitchX - 22f, pitchY - 22f);
        }

        private static void AddQuickTiles(Module[] modules)
        {
            bool checkBoxes = checkMode;
            float baseWidth = (thinMenu ? 0.9f : 1.3f) * templateMenuWidth;

            try
            {
                checkMode = false;

                for (int i = 0; i < modules.Length; i++)
                {
                    Module module = modules[i];
                    Rect tile = QuickTile(i);
                    Vector3 center = QuickPoint(tile.center.x, tile.center.y, 0f);
                    templateButtonWidth = tile.width * QuickY / baseWidth;
                    templateButtonHeight = tile.height * QuickZ / (ButtonSize * 0.8f * templateRowHeight);
                    AddButton(0.28f - center.z, i, module, center.y);

                    if (!module.label && !QuickControls(module))
                        AddQuickIcon(QuickModuleIcon(module), tile.center.x, tile.y + tile.height * 0.36f, 48f, module.enabled ? QuickLitColor : QuickIconColor);
                }
            }
            finally
            {
                checkMode = checkBoxes;
                templateButtonWidth = 1f;
                templateButtonHeight = 1f;
            }
        }

        private static bool QuickControls(Module module) => module.dropdownUp || module.incremental && incrementalButtons;

        private static int QuickModuleIcon(Module module) =>
            quickIcons.TryGetValue(module.name, out int icon) ? icon :
            module.name.StartsWith("Exit ") ? 8 :
            module.isTogglable ? module.enabled ? 20 : 19 :
            module.name.EndsWith("Settings") ? 6 :
            Manager.modules.ContainsKey(module.name) ? 48 : 21;

        public static void PlaceQuickTileText(TextMeshPro text, Module module, int index)
        {
            Rect tile = QuickTile(index);
            text.alignment = TextAlignmentOptions.Center;

            Rect area = module.label ? tile :
                QuickControls(module) ? new Rect(tile.x + 6f, tile.y + 4f, tile.width - 12f, tile.height - 42f) :
                new Rect(tile.x + 5f, tile.y + tile.height * 0.55f, tile.width - 10f, tile.height * 0.44f);
            PlaceQuickText(text, area, 18f);
        }

        // Returns true when the button became the track of a slider
        private static bool AddQuickControls(GameObject buttonObject, ButtonCollider button, Module module, int index)
        {
            Rect tile = QuickTile(index);

            if (module.dropdownUp || module.incremental && incrementalButtons && incrementalDropdowns && module.getOptions != null && !(incrementalSliders && module.getSlider != null))
            {
                button.tracked = false;
                button.relatedText = module.name + (module.dropdownUp ? " DropdownUp" : " Dropdown");
                button.dropdownClose = module.dropdownUp;
                button.dropdownFor = module.dropdownUp ? null : module.name;
                AddQuickIcon(10, tile.center.x, tile.yMax - 24f, 24f, QuickIconColor, flipY: !module.dropdownUp);
                return false;
            }

            if (!QuickControls(module))
                return false;

            UnityEngine.Object.Destroy(button);

            if (incrementalSliders && module.getSlider != null)
            {
                AddQuickPanel(tile, buttonColors[0], 0f, outline: true);
                PlaceQuickPanel(buttonObject, new Rect(tile.x + 12f, tile.yMax - 33f, tile.width - 24f, 22f), 0.58f);
                AddSlider(buttonObject, module);
                return true;
            }

            float width = (tile.width - 30f) / 2f;
            for (int i = 0; i < 2; i++)
            {
                Rect arrow = new Rect(tile.x + 10f + i * (width + 10f), tile.yMax - 36f, width, 28f);
                ButtonCollider side = AddQuickPanel(arrow, lastClickedName == module.name + (i == 0 ? "-" : "+") ? buttonColors[1] : buttonColors[0], 0f, module.name, 0.58f, true).GetComponent<ButtonCollider>();
                side.incremental = true;
                side.positive = i == 1;
                AddQuickIcon(9, arrow.center.x, arrow.center.y, 22f, QuickIconColor, i == 1);
            }

            return false;
        }

        private static ButtonCollider AddQuickTileIcon(int index, bool left, int icon, string name, bool on = false)
        {
            Rect tile = QuickTile(index);
            Rect corner = new Rect(left ? tile.x + 4f : tile.xMax - 36f, tile.y + 4f, 32f, 32f);
            AddQuickIcon(icon, corner.center.x, corner.center.y, 20f, on ? QuickLitColor : QuickIconColor);
            return AddQuickPanel(corner, buttonColors[0], 0f, name, 0.58f, true).GetComponent<ButtonCollider>();
        }

        public static void AddTemplateIconRow()
        {
            (string target, string icon)[] icons = { (HomeTarget, "home"), ("Search", "search"), ("Enabled Mods", "star"), ("Disconnect", "return") };
            for (int i = 0; i < icons.Length; i++)
                CreateIconButton(icons[i].target, icons[i].icon, new Vector2(0.84f - i * 0.18f, -0.58f - StretchLength), 0f, new Vector3(0.09f, 0.15f, 0.08f));
        }

        public static void RenderSettingsButton(Module method, float offset, float columnY = 0f)
        {
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardActive())
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f * 0.9f, ButtonSize * 0.8f * 0.9f);
            buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, -0.399f * templateMenuWidth + columnY, 0.28f - offset) : new Vector3(0.56f, -0.599f * templateMenuWidth + columnY, 0.28f - offset);

            ButtonCollider button = buttonObject.AddComponent<ButtonCollider>();
            button.relatedText = method.name + " Settings";
            button.settingsFor = method.name;

            ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
            colorChanger.colors = buttonColors[0];

            FollowMenuSettings(buttonObject);

            Image settingsImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();

            if (settingsIcon == null)
                settingsIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.settings.png");

            if (settingsMat == null)
                settingsMat = new Material(settingsImage.material);

            settingsImage.material = settingsMat;
            settingsImage.material.SetTexture("_MainTex", settingsIcon);
            settingsImage.AddComponent<UIColors>().colors = textColors[1];

            RectTransform imageTransform = settingsImage.GetComponent<RectTransform>();
            imageTransform.sizeDelta = new Vector2(.03f * 0.9f, .03f * 0.9f);
            imageTransform.localPosition = new Vector3(.064f, (thinMenu ? -0.12f : -0.18f) * templateMenuWidth + columnY * menuLayout.localScale.y, .111f - offset / 2.6f);
            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            if (hideTextOnCamera)
                imageTransform.gameObject.layer = 19;

            FollowMenuSettings(settingsImage);
        }

        public static void RenderIncrementalText(bool increment, float offset, string overrideText = null, float columnY = 0f)
        {
            TextMeshPro buttonText = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<TextMeshPro>();

            buttonText.font = activeFont;
            buttonText.text = overrideText ?? (increment ? "+" : "-");
            buttonText.richText = true;
            buttonText.fontSize = 1;
            buttonText.AddComponent<UIColors>().colors = textColors[1];

            buttonText.alignment = TextAlignmentOptions.Center;
            buttonText.fontStyle = activeFontStyle;
            buttonText.enableAutoSizing = true;
            buttonText.fontSizeMin = 0;

            RectTransform textTransform = buttonText.GetComponent<RectTransform>();
            textTransform.localPosition = Vector3.zero;
            textTransform.sizeDelta = new Vector2(.2f, .03f * (ButtonSize / 0.1f));
            if (noAutoSizeText)
                textTransform.sizeDelta = new Vector2(9f, 0.015f * overflowTextScale);

            if (hideTextOnCamera)
                textTransform.gameObject.layer = 19;

            textTransform.localPosition = new Vector3(.064f, (increment ? -1f : 1f) * IncrementalEdge() * 0.3005f + columnY * menuLayout.localScale.y, .111f - offset / 2.6f);
            textTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(buttonText);
        }

        public static void AddPageButtons()
        {
            ExtGradient Gradient = buttonColors[swapButtonColors ? 1 : 0];

            switch (pageButtonType)
            {
                case 1:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, 0.2f, 0.9f + StretchLength),
                        new Vector3(0.56f, thinMenu ? 0.65f : 0.9f, -StretchLength / 2f),
                        new Vector3(0.56f, thinMenu ? -0.65f : -0.9f, -StretchLength / 2f),
                        new Vector3(0.064f, thinMenu ? 0.195f : 0.267f, -StretchLength / 2f / 2.6f),
                        new Vector3(0.064f, thinMenu ? -0.195f : -0.267f, -StretchLength / 2f / 2.6f),
                        Gradient
                    );
                    break;

                case 2:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, thinMenu ? 0.9f : 1.3f, ButtonSize * 0.8f),
                        new Vector3(0.56f, 0f, 0.28f - ButtonDistance * (buttonOffset - 2)),
                        new Vector3(0.56f, 0f, 0.28f - ButtonDistance * (buttonOffset - 1)),
                        new Vector3(0.064f, 0f, 0.109f - ButtonDistance * (buttonOffset - 2) / 2.55f),
                        new Vector3(0.064f, 0f, 0.109f - ButtonDistance * (buttonOffset - 1) / 2.55f),
                        Gradient
                    );
                    break;

                case 5:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, hideTitle ? 0.1f : 0.3f, 0.05f),
                        new Vector3(0.56f, (thinMenu ? 0.299f : 0.499f) + (hideTitle ? 0.1f : 0f), 0.355f + (hideTitle ? 0.1f : 0f)),
                        new Vector3(0.56f, (thinMenu ? -0.299f : -0.499f) - (hideTitle ? 0.1f : 0f), 0.355f + (hideTitle ? 0.1f : 0f)),
                        new Vector3(0.064f, (thinMenu ? 0.09f : 0.15f) + (hideTitle ? 0.035f : 0f), 0.135f + (hideTitle ? 0.0375f : 0f)),
                        new Vector3(0.064f, (thinMenu ? -0.09f : -0.15f) - (hideTitle ? 0.035f : 0f), 0.135f + (hideTitle ? 0.0375f : 0f)),
                        Gradient
                    );
                    break;

                case 8:
                    {
                        float w = thinMenu ? 0.9f : 1.3f;
                        float rowOffset = (_pageSize - 1) * ButtonDistance;
                        float bz = 0.28f - rowOffset, tz = 0.109f - rowOffset / 2.55f;
                        float columnWidth = DoubleMenuActive ? w * templateMenuWidth : 0.3f * w;
                        float columnCenter = DoubleMenuActive ? DoubleMenuColumnY * 0.5f : 0.35f * w;
                        CreatePageButtonPair(
                            "PreviousPage", "NextPage",
                            new Vector3(0.09f, columnWidth, ButtonSize * 0.8f * templateRowHeight),
                            new Vector3(0.56f, columnCenter, bz),
                            new Vector3(0.56f, -columnCenter, bz),
                            new Vector3(0.064f, columnCenter * 0.3f, tz),
                            new Vector3(0.064f, -columnCenter * 0.3f, tz),
                            templatePageColor ?? Gradient,
                            new Vector2(0.06f, 0.03f)
                        );
                    }
                    break;

                case 10:
                    {
                        float w = thinMenu ? 0.9f : 1.3f;
                        CreatePageButtonPair(
                            "PreviousPage", "NextPage",
                            new Vector3(0.09f, 0.23f * w, ButtonSize * 0.8f),
                            new Vector3(0.56f, 0.385f * w, 0.58f),
                            new Vector3(0.56f, -0.385f * w, 0.58f),
                            new Vector3(0.064f, 0.385f * w * 0.3f, 0.2266f),
                            new Vector3(0.064f, -0.385f * w * 0.3f, 0.2266f),
                            Gradient
                        );
                    }
                    break;

                case 12:
                    {
                        float w = thinMenu ? 0.9f : 1.3f;
                        float rowOffset = (_pageSize - 1) * ButtonDistance;
                        float bz = 0.28f - rowOffset, tz = 0.109f - rowOffset / 2.55f;
                        CreatePageButtonPair(
                            "PreviousPage", "NextPage",
                            new Vector3(0.09f, 0.4f * w, ButtonSize * 0.8f),
                            new Vector3(0.56f, 0.24f * w, bz),
                            new Vector3(0.56f, -0.24f * w, bz),
                            new Vector3(0.064f, 0.24f * w * 0.3f, tz),
                            new Vector3(0.064f, -0.24f * w * 0.3f, tz),
                            templatePageColor ?? Gradient,
                            new Vector2(0.06f, 0.03f)
                        );
                    }
                    break;

                case 11:
                    {
                        float w = thinMenu ? 0.9f : 1.3f;
                        float r1 = (_pageSize - 2) * ButtonDistance, r2 = (_pageSize - 1) * ButtonDistance;
                        CreatePageButtonPair(
                            "PreviousPage", "NextPage",
                            new Vector3(0.09f, w, ButtonSize * 0.8f),
                            new Vector3(0.56f, 0f, 0.28f - r1),
                            new Vector3(0.56f, 0f, 0.28f - r2),
                            new Vector3(0.064f, 0f, 0.109f - r1 / 2.55f),
                            new Vector3(0.064f, 0f, 0.109f - r2 / 2.55f),
                            Gradient
                        );
                    }
                    break;

                case 9:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, 0.38f, 0.08f),
                        new Vector3(0.56f, -0.13f, -0.58f - StretchLength),
                        new Vector3(0.56f, -0.355f, -0.58f - StretchLength),
                        new Vector3(0.064f, -0.13f * 0.3f, (-0.58f - StretchLength) / 2.6f),
                        new Vector3(0.064f, -0.355f * 0.3f, (-0.58f - StretchLength) / 2.6f),
                        Gradient,
                        new Vector2(0.06f, 0.03f)
                    );
                    break;

                case 7:
                    float fullHeight = menuBackground.transform.localScale.z;
                    float fullCenter = menuBackground.transform.localPosition.z;

                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, 0.2f, fullHeight),
                        new Vector3(0.56f, thinMenu ? 0.65f : 0.9f, fullCenter),
                        new Vector3(0.56f, thinMenu ? -0.65f : -0.9f, fullCenter),
                        new Vector3(0.064f, thinMenu ? 0.195f : 0.267f, fullCenter / 2.6f),
                        new Vector3(0.064f, thinMenu ? -0.195f : -0.267f, fullCenter / 2.6f),
                        Gradient
                    );
                    break;

                case 6:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, 0.102f, 0.08f),
                        new Vector3(0.56f, thinMenu ? 0.450f : 0.7f, -0.58f - StretchLength),
                        new Vector3(0.56f, thinMenu ? 0.450f : 0.7f, -0.58f - StretchLength) - new Vector3(0f, 0.16f, 0f),
                        new Vector3(0.064f, thinMenu ? 0.35f / 2.6f : 0.54444444444f / 2.6f, (-0.58f - StretchLength) / 2.7f),
                        new Vector3(0.064f, thinMenu ? 0.35f / 2.6f : 0.54444444444f / 2.6f, (-0.58f - StretchLength) / 2.7f) - new Vector3(0f, 0.0475f, 0f),
                        Gradient,
                        new Vector2(0.03f, 0.03f)
                    );
                    break;

                case 13:
                    AddScrollbar();
                    break;
            }
        }

        private static void AddScrollbar()
        {
            Vector3 background = menuBackground.transform.localScale;
            float height = background.z;
            float middle = menuBackground.transform.localPosition.z;
            float side = background.y / 2f + 0.12f;
            float diameter = 0.13f;
            float radius = diameter * menuLayout.localScale.y / menuLayout.localScale.z / 2f;

            GameObject track = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UI.IsKeyboardHeld())
                track.layer = 2;

            UnityEngine.Object.Destroy(track.GetComponent<Renderer>());
            track.GetComponent<BoxCollider>().isTrigger = true;
            track.transform.parent = menuLayout;
            track.transform.localRotation = Quaternion.identity;
            track.transform.localScale = new Vector3(0.2f, 0.2f, height);
            track.transform.localPosition = new Vector3(0.56f, side, middle);

            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(line.GetComponent<BoxCollider>());
            line.transform.parent = menuLayout;
            line.transform.localRotation = Quaternion.identity;
            line.transform.localScale = new Vector3(0.02f, 0.015f, height);
            line.transform.localPosition = new Vector3(0.56f, side, middle);
            line.AddComponent<ObjectColors>().colors = buttonColors[0];

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.Destroy(handle.GetComponent<Collider>());
            handle.transform.parent = menuLayout;
            handle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            handle.transform.localScale = new Vector3(diameter, 0.02f, radius * 2f);
            handle.transform.localPosition = new Vector3(0.58f, side, middle);
            handle.AddComponent<ObjectColors>().colors = buttonColors[1];

            TextMeshPro text = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
            text.font = activeFont;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0;
            text.AddComponent<UIColors>().colors = textColors[1];

            RectTransform textRect = text.GetComponent<RectTransform>();
            textRect.sizeDelta = new Vector2(diameter * 0.2f, diameter * 0.18f);
            if (hideTextOnCamera)
                textRect.gameObject.layer = 19;

            textRect.localPosition = new Vector3(0.064f, side * menuLayout.localScale.y, middle * menuLayout.localScale.z);
            textRect.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
            FollowMenuSettings(text);

            MenuScrollbar scrollbar = track.AddComponent<MenuScrollbar>();
            scrollbar.handle = handle.transform;
            scrollbar.label = textRect;
            scrollbar.text = text;
            scrollbar.top = middle + height / 2f - radius;
            scrollbar.bottom = middle - height / 2f + radius;
            scrollbar.Place(pageNumber);
        }

        public static void CreatePageButtonPair(string prevButtonName, string nextButtonName, Vector3 buttonScale, Vector3 prevButtonPos, Vector3 nextButtonPos, Vector3 prevTextPos, Vector3 nextTextPos, ExtGradient color, Vector2? textSize = null)
        {
            if (DoubleMenuActive)
            {
                // The menu is twice as wide, so push the page buttons out to the new edges
                prevButtonPos.y *= 2f; nextButtonPos.y *= 2f;
                prevTextPos.y *= 2f; nextTextPos.y *= 2f;
            }

            if (templatePageColor != null)
                color = templatePageColor;

            if (!(templateHidePrevFirst && pageNumber == 0))
                AdvancedAddButton(prevButtonName, buttonScale, prevButtonPos, prevTextPos, color, textSize, 0);
            AdvancedAddButton(nextButtonName, buttonScale, nextButtonPos, nextTextPos, color, textSize, 1);
        }

        public static GameObject AdvancedAddButton(string buttonName, Vector3 scale, Vector3 position, Vector3 textPosition, ExtGradient color, Vector2? textSize, int arrowIndex)
        {
            GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);

            if (!UI.IsKeyboardHeld())
                button.layer = 2;

            button.GetComponent<BoxCollider>().isTrigger = true;
            button.transform.parent = menuLayout;
            button.transform.localRotation = Quaternion.identity;
            button.transform.localScale = scale;
            button.transform.localPosition = position;

            button.AddComponent<ButtonCollider>().relatedText = buttonName;

            if (lastClickedName != buttonName)
            {
                ObjectColors colorChanger = button.AddComponent<ObjectColors>();
                colorChanger.colors = color;
            }
            else
                Coroutines.instance.StartCoroutine(ButtonClick(-99, button.GetComponent<Renderer>()));

            TextMeshPro text = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
            text.font = activeFont;
            text.text = uppercaseMode ? arrowTypes[arrowType][arrowIndex].ToUpper() : arrowTypes[arrowType][arrowIndex];
            text.fontSize = 1;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0;
            text.spriteAsset = ButtonSpriteSheet;

            text.AddComponent<UIColors>().colors = textColors[1];

            RectTransform textRect = text.GetComponent<RectTransform>();
            textRect.sizeDelta = textSize ?? new Vector2(0.2f, 0.03f);

            if (arrowType == 11)
                textRect.sizeDelta = new Vector2(textRect.sizeDelta.x, textRect.sizeDelta.y * 6f);

            if (noAutoSizeText)
                textRect.sizeDelta = new Vector2(9f, 0.015f * overflowTextScale);

            if (hideTextOnCamera)
                textRect.gameObject.layer = 19;

            textRect.localPosition = textPosition;
            textRect.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(text);
            FollowMenuSettings(button, !swapButtonColors);

            return button;
        }

        public static string rat = @"
     _   _
    (q\_/p)
.-.  |. .|
   \ =\,/=
    )/ _ \  |\
   (/\):(/\  )\
jgs \_   _/ |Oo\
    `\""^""` `""`
";
        public static Material updateMat;
        public static Material returnMat;
        public static Material homeMat;
        public static Material settingsMat;
        public static Texture2D settingsIcon;
        public static Material debugMat;
        public static Material donateMat;

        public static Material cannabisMat;
        public static Texture2D cann;
        public static Texture2D pride;
        public static Texture2D trans;
        public static Texture2D gay;
        public static Texture2D returnIcon;
        public static Texture2D homeIcon;
        public static Texture2D debugIcon;
        public static Texture2D donateIcon;
        public static Texture2D updateIcon;
    }
}
