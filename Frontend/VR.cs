/*
 * ii's Stupid Menu  Frontend/VR.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Modules;
using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
using static iiMenu.Extensions.Strings;
using static iiMenu.Extensions.Vectors;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Manager;

namespace iiMenu.Frontend
{
    public static class VR
    {
        internal static bool GetLeftInput(int i) => i switch
        {
            0 => leftPrimary,
            1 => leftSecondary,
            2 => leftGrab,
            3 => leftTrigger > 0.5f,
            4 => leftJoystickClick,
            _ => false
        };

        internal static bool GetRightInput(int i) => i switch
        {
            0 => rightPrimary,
            1 => Libraries.Interface.ActionMenu.MenuButton,
            2 => rightGrab,
            3 => rightTrigger > 0.5f,
            4 => rightJoystickClick,
            _ => false
        };

        public static bool GetMenuButtonCondition()
        {
            bool buttonCondition = rightHand ? GetRightInput(menuButtonIndex) : GetLeftInput(menuButtonIndex);

            if (oneHand)
                buttonCondition = rightHand ? GetLeftInput(menuButtonIndex) : GetRightInput(menuButtonIndex);

            if (bothHands)
            {
                buttonCondition = GetRightInput(menuButtonIndex) || GetLeftInput(menuButtonIndex);
                if (buttonCondition)
                    openedwithright = GetRightInput(menuButtonIndex);
            }

            if (!XRSettings.isDeviceActive)
                buttonCondition = false;

            if (wristMenu)
            {
                bool shouldOpen = Vector3.Distance(References.LeftHand.position + References.LeftHand.forward * 0.1f, Controllers.GetTrueRightHand().position) < 0.1f;
                if (rightHand)
                    shouldOpen = Vector3.Distance(Controllers.GetTrueLeftHand().position, References.RightHand.position + References.RightHand.forward * 0.1f) < 0.1f;

                if (shouldOpen && !lastChecker)
                    wristOpen = !wristOpen;

                lastChecker = shouldOpen;

                buttonCondition = wristOpen;
            }

            if (joystickMenu)
            {
                bool shouldOpen = rightJoystickClick;

                if (shouldOpen && !lastChecker)
                {
                    joystickOpen = !joystickOpen;
                    joystickDelay = Time.time + 0.2f;
                }
                lastChecker = shouldOpen;

                buttonCondition = joystickOpen;
            }
            else
                joystickButtonSelected = 0;

            if (physicalMenu)
            {
                if (buttonCondition)
                    physicalOpenPosition = Vector3.zero;

                buttonCondition = true;
            }

            return buttonCondition;
        }

        public static void UpdatePhysicalReference()
        {
            if (physicalMenu && menu != null)
            {
                try
                {
                    if (Vector3.Distance(References.BodyCollider.transform.position, menu.transform.position) < 1.5f)
                    {
                        if (reference == null)
                            CreateReference();
                    }
                    else
                    {
                        if (reference != null)
                        {
                            UnityEngine.Object.Destroy(reference);
                            reference = null;
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        private static bool joystickSelectHeld;

        public static void UpdateJoystickMenu()
        {
            bool joystickSelectPressed = leftJoystickClick && !joystickSelectHeld;
            joystickSelectHeld = leftJoystickClick;
            if (joystickMenu && joystickOpen && menu != null)
            {
                Vector2 js = leftJoystick;
                if (Time.time > joystickDelay || joystickSelectPressed)
                {
                    int lastButton = (TilesActive || Menu.QuickActive) && lastRenderButtons != null ? lastRenderButtons.Length : PageSize;

                    if (joystickMenuSearching)
                        lastButton++;
                    lastButton = Math.Max(1, lastButton);

                    if (joystickSelectPressed)
                    {
                        if (dynamicSounds)
                            Sounds.Play("Select");

                        Module button = Manager.GetIndex(joystickSelectedButton);
                        if (button != null && button.incremental)
                            ToggleIncremental(joystickSelectedButton, leftTrigger < 0.5f);
                        else if (button != null)
                            Toggle(joystickSelectedButton, true);
                        joystickDelay = Time.time + 0.2f;
                    }
                    else if (js.x > 0.5f)
                    {
                        if (dynamicSounds)
                            Sounds.Play("Next");

                        Toggle("NextPage");
                        joystickDelay = Time.time + 0.2f;
                    }
                    else if (js.x < -0.5f)
                    {
                        if (dynamicSounds)
                            Sounds.Play("Previous");

                        Toggle("PreviousPage");
                        joystickDelay = Time.time + 0.2f;
                    }

                    else if (js.y > 0.5f)
                    {
                        if (dynamicSounds)
                            Sounds.Play("Up");

                        joystickButtonSelected--;
                        if (joystickButtonSelected < 0)
                            joystickButtonSelected = lastButton - 1;

                        ReloadMenu();
                        joystickDelay = Time.time + 0.2f;
                    }
                    else if (js.y < -0.5f)
                    {
                        if (dynamicSounds)
                            Sounds.Play("Down");

                        joystickButtonSelected++;
                        joystickButtonSelected %= lastButton;

                        ReloadMenu();
                        joystickDelay = Time.time + 0.2f;
                    }
                }
            }
        }

        private static LineRenderer menuRing;
        private static Vector3? ringMenuPosition;
        private static bool ringButtonHeld;
        private static bool ringInHand;
        private static bool ringRight;
        private static float ringThrown;

        public static bool UpdateRingMenu(bool held)
        {
            bool pressed = held && !ringButtonHeld;
            ringButtonHeld = held;

            if (pressed)
            {
                bool wasOpen = ringMenuPosition != null;
                CloseRingMenu();
                if (!wasOpen)
                {
                    CreateMenuRing();
                    ringRight = UsesRightHand();
                    ringInHand = true;
                }
            }

            if (menuRing != null)
            {
                Transform ring = menuRing.transform;
                menuRing.startColor = menuRing.endColor = backgroundColor.GetCurrentColor();
                if (ringInHand && held)
                {
                    Transform hand = ringRight ? References.RightHand : References.LeftHand;
                    ring.SetPositionAndRotation(hand.position, hand.rotation);
                }
                else if (ringInHand)
                {
                    ringInHand = false;
                    ringThrown = Time.time;
                    var tracker = ringRight ? References.Player.RightHand.velocityTracker : References.Player.LeftHand.velocityTracker;
                    menuRing.gameObject.AddComponent<Rigidbody>().linearVelocity = tracker.GetAverageVelocity(true, 0);
                }
                else
                {
                    Vector3 velocity = menuRing.GetComponent<Rigidbody>().linearVelocity;
                    bool landed = Physics.Raycast(ring.position, velocity, out RaycastHit hit, Mathf.Max(velocity.magnitude * Time.deltaTime * 2f, 0.1f), References.Player.locomotionEnabledLayers);
                    if (landed || Time.time - ringThrown > 3f)
                    {
                        ringMenuPosition = landed ? hit.point + hit.normal * 0.35f + Vector3.up * 0.35f : ring.position;
                        UnityEngine.Object.Destroy(menuRing.gameObject);
                    }
                }
            }

            if (ringMenuPosition != null && Vector3.Distance(ringMenuPosition.Value, References.HeadCollider.transform.position) > 8f)
                CloseRingMenu();

            return ringMenuPosition != null;
        }

        private static void CreateMenuRing()
        {
            const int points = 24;
            menuRing = new GameObject("iiMenu_MenuRing").AddComponent<LineRenderer>();
            menuRing.material.shader = GameObj.FindShader("GUI/Text Shader");
            Modules.Classes.OwnedAssets.Track(menuRing.gameObject, menuRing.material);
            menuRing.useWorldSpace = false;
            menuRing.loop = true;
            menuRing.startWidth = menuRing.endWidth = 0.015f;
            menuRing.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float angle = i * Mathf.PI * 2f / points;
                menuRing.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.08f);
            }
        }

        public static void CloseRingMenu()
        {
            ringMenuPosition = null;
            ringInHand = false;
            if (menuRing != null)
                UnityEngine.Object.Destroy(menuRing.gameObject);

            menuRing = null;
        }

        public static void UpdateBarkMenu()
        {
            if (barkMenu)
            {
                if (barkMenuOpen)
                {
                    if (barkMenuGrabbed == null)
                    {
                        if (menuBackground != null)
                        {
                            bool leftGrabbing = Vector3.Distance(References.LeftHand.position, menuBackground.transform.position) < 0.4f && leftGrab;
                            bool rightGrabbing = Vector3.Distance(References.RightHand.position, menuBackground.transform.position) < 0.4f && rightGrab;

                            if (leftGrabbing || rightGrabbing)
                            {
                                barkMenuGrabbed = leftGrabbing;
                                rightHand = rightGrabbing;

                                if (reference != null)
                                {
                                    UnityEngine.Object.Destroy(reference);
                                    reference = null;

                                    CreateReference();
                                }
                            }
                        }
                    }
                    else
                    {
                        bool gripping = barkMenuGrabbed.Value ? leftGrab : rightGrab;

                        if (!gripping)
                        {
                            barkMenuGrabbed = null;
                            barkMenuOpen = false;
                        }
                    }
                }
                else
                {
                    static bool IsBangingPosition(Vector3 position)
                    {
                        Vector3 closestPoint = References.BodyCollider.ClosestPoint(position);
                        return closestPoint.Distance(position) <= 0.1f;
                    }

                    bool bangingChest = IsBangingPosition(Controllers.GetTrueLeftHand().position) || IsBangingPosition(Controllers.GetTrueRightHand().position);

                    if (bangingChest && !previousBarkBangState)
                    {
                        if (Time.time > barkBangDelay)
                            barkBangCount = 0;

                        barkBangDelay = Time.time + 0.5f;
                        barkBangCount++;

                        if (barkBangCount >= 3)
                            barkMenuOpen = true;
                    }

                    previousBarkBangState = bangingChest;
                }
            }
        }

        public static void UpdateWatchMenu()
        {
            try
            {
                if (watchMenu && Watches[0] != null)
                {
                    Vector2 js = rightHand ? rightJoystick : leftJoystick;
                    Module[] toSortOf = watchRows;

                    if (toSortOf == null || Time.unscaledTime >= nextWatchRefresh || js.sqrMagnitude > 0.25f || (rightHand ? rightJoystickClick : leftJoystickClick) || watchCategory != Manager.CurrentCategoryName)
                    {
                        nextWatchRefresh = Time.unscaledTime + 0.1f;
                        watchCategory = Manager.CurrentCategoryName;
                        toSortOf = Manager.modules[Manager.CurrentCategoryName];

                        if (Manager.CurrentCategoryName == "Favorite Mods")
                            toSortOf = StringsToInfos(favorites.ToArray());

                        if (Manager.IsEnabledCategory(Manager.CurrentCategoryName))
                            toSortOf = Manager.GetEnabledRows(Manager.CurrentCategoryName).ToArray();

                        if (Manager.CurrentCategoryName != "Main" && toSortOf.All(module => module.label))
                            toSortOf = toSortOf.Append(Manager.GetIndex("Global Home")).ToArray();

                        watchRows = toSortOf;
                        watchMenuIndex = Mathf.Clamp(watchMenuIndex, 0, toSortOf.Length - 1);

                        TMP_Text watchText = Watches[0].text;

                        string text = toSortOf[watchMenuIndex].name;

                        if (toSortOf[watchMenuIndex].displayName != null)
                            text = toSortOf[watchMenuIndex].displayName;

                        text += $"\n<color=grey>[{watchMenuIndex + 1}/{toSortOf.Length}]\n{DateTime.Now:hh:mm tt}</color>";

                        text = FollowMenuSettings(text, false);

                        watchText.SafeSetText(text);
                    }

                    watchMenuIndex = Mathf.Clamp(watchMenuIndex, 0, toSortOf.Length - 1);

                    if (watchIndicatorMat == null)
                        watchIndicatorMat = new Material(GameObj.FindShader("GorillaTag/UberShader"));

                    watchIndicatorMat.color = toSortOf[watchMenuIndex].enabled ? buttonColors[1].GetCurrentColor() : buttonColors[0].GetCurrentColor();
                    Watches[0].indicator.material = watchIndicatorMat;

                    if (Time.time > wristMenuDelay)
                    {
                        int shownIndex = watchMenuIndex;
                        if (js.x > 0.5f || (rightHand ? js.y < -0.5f : js.y > 0.5f))
                        {
                            watchMenuIndex++;
                            if (watchMenuIndex > toSortOf.Length - 1)
                                watchMenuIndex = 0;

                            wristMenuDelay = Time.time + 0.2f;
                        }
                        if (js.x < -0.5f || (rightHand ? js.y > 0.5f : js.y < -0.5f))
                        {
                            watchMenuIndex--;
                            if (watchMenuIndex < 0)
                                watchMenuIndex = toSortOf.Length - 1;

                            wristMenuDelay = Time.time + 0.2f;
                        }
                        if (rightHand ? rightJoystickClick : leftJoystickClick)
                        {
                            string archive = Manager.CurrentCategoryName;
                            Toggle(toSortOf[watchMenuIndex].name, true);
                            if (Manager.CurrentCategoryName != archive)
                                watchMenuIndex = 0;

                            wristMenuDelay = Time.time + 0.2f;
                            nextWatchRefresh = 0f;
                        }
                        if (watchMenuIndex != shownIndex)
                            nextWatchRefresh = 0f;
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void PositionMenu()
        {
            if (ringMenu && ringMenuPosition != null)
            {
                menu.transform.position = ringMenuPosition.Value;
                menu.transform.LookAt(References.HeadCollider.transform);
                menu.transform.rotation = Quaternion.Euler(menu.transform.eulerAngles + new Vector3(-90f, 0f, -90f));
                return;
            }

            if (joystickMenu)
            {
                menu.transform.position = References.HeadCollider.transform.TransformPoint(joystickMenuPositions[joystickMenuPosition]);
                menu.transform.LookAt(References.HeadCollider.transform);
                Vector3 rotModify = menu.transform.rotation.eulerAngles;
                rotModify += new Vector3(-90f, 0f, -90f);
                menu.transform.rotation = Quaternion.Euler(rotModify);
            }
            else
            {
                if (!wristMenu)
                {
                    if (oneHand)
                    {
                        menu.transform.position = References.HeadCollider.transform.TransformPoint(new Vector3(0f, -0.1f, 0.5f));
                        menu.transform.LookAt(References.HeadCollider.transform);
                        Vector3 rotModify = menu.transform.rotation.eulerAngles;
                        rotModify += new Vector3(-90f, 0f, -90f);
                        menu.transform.rotation = Quaternion.Euler(rotModify);
                    }
                    else if (barkMenu && barkMenuOpen)
                    {
                        if (barkMenuGrabbed != null)
                        {
                            if (barkMenuGrabbed.Value)
                            {
                                menu.transform.position = References.LeftHand.position;
                                menu.transform.rotation = References.LeftHand.rotation;
                            }
                            else
                            {
                                menu.transform.position = References.RightHand.position;
                                Vector3 rotation = References.RightHand.rotation.eulerAngles;
                                rotation += new Vector3(0f, 0f, 180f);
                                menu.transform.rotation = Quaternion.Euler(rotation);
                            }
                        }
                        else
                        {
                            menu.transform.position = References.BodyCollider.transform.TransformPoint(new Vector3(0f, 0f, 0.5f));
                            menu.transform.position = new Vector3(menu.transform.position.x, References.HeadCollider.transform.position.y, menu.transform.position.z);
                            menu.transform.LookAt(References.BodyCollider.transform);
                            menu.transform.rotation = Quaternion.Euler(0f, menu.transform.eulerAngles.y, 0f);
                            Vector3 rotModify = menu.transform.rotation.eulerAngles;
                            rotModify += new Vector3(-90f, 0f, -90f);
                            menu.transform.rotation = Quaternion.Euler(rotModify);
                        }
                    }
                    else
                    {
                        bool rightSide = VR.UsesRightHand();
                        Transform hand = rightSide ? References.RightHand : References.LeftHand;
                        Quaternion handRotation = hand.rotation;
                        if (rightSide)
                            handRotation = Quaternion.Euler(handRotation.eulerAngles + new Vector3(0f, 0f, 180f));
                        if (flipMenu)
                            handRotation = Quaternion.Euler(handRotation.eulerAngles + new Vector3(0f, 0f, 180f));
                        menu.transform.SetPositionAndRotation(hand.position, handRotation);
                    }
                }
                else
                {
                    menu.transform.localPosition = Vector3.zero;
                    menu.transform.localRotation = Quaternion.identity;
                    menu.transform.position = rightHand
                        ? References.RightHand.position + new Vector3(0f, 0.3f, 0f)
                        : References.LeftHand.position + new Vector3(0f, 0.3f, 0f);

                    menu.transform.LookAt(References.HeadCollider.transform.position);
                    Vector3 rotModify = menu.transform.rotation.eulerAngles;
                    rotModify += new Vector3(-90f, 0f, -90f);
                    menu.transform.rotation = Quaternion.Euler(rotModify);
                }
            }
        }

        public static void PositionMenuForKeyboard()
        {
            if (inTextInput && !isKeyboardPc && !clickGUI)
            {
                menu.transform.position = menuSpawnPosition.transform.position;
                menu.transform.rotation = menuSpawnPosition.transform.rotation;
                Vector3 rotModify = menu.transform.rotation.eulerAngles;
                rotModify += new Vector3(-90f, 90f, -90f);
                menu.transform.rotation = Quaternion.Euler(rotModify);
            }
        }

        public static void HoldPhysicalMenu()
        {
            if (physicalMenu)
            {
                if (physicalOpenPosition == Vector3.zero)
                {
                    physicalOpenPosition = menu.transform.position;
                    physicalOpenRotation = menu.transform.rotation;
                }

                menu.transform.position = physicalOpenPosition;
                menu.transform.rotation = physicalOpenRotation;
            }
        }

        public static bool UsesRightHand() =>
            rightHand || (bothHands && (References.InputPoller.rightControllerSecondaryButton || Libraries.Interface.ActionMenu.MenuOnRight));

        public static Ray GetHandRay(Vector3 position, Vector3 forward) =>
            new Ray(position, forward);

        public static bool IsTriggerPressed(bool left) =>
            (left ? Controllers.leftTrigger : Controllers.rightTrigger) > .5f;
        public static bool? barkMenuGrabbed;

        public static float barkBangDelay;
        public static int barkBangCount;

        public static bool previousBarkBangState;
        public static Quaternion physicalOpenRotation = Quaternion.identity;
        public static float joystickDelay;
        public static bool wristOpen;
        public static float wristMenuDelay;
        public static bool lastChecker;

        public static Material watchIndicatorMat;
        public static int watchMenuIndex;
        private static Module[] watchRows;
        private static string watchCategory;
        private static float nextWatchRefresh;
    }
}
