/*
 * ii's Stupid Menu  Frontend/Settings.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using static iiMenu.Frontend.Resources.Fonts;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Frontend
{
    public static class Settings
    {
        #region Appearance

        public static ExtGradient backgroundColor = new ExtGradient
        {
            colors = ExtGradient.GetSimpleGradient(new Color32(255, 128, 0, 128), new Color32(255, 102, 0, 128))
        };

        public static ExtGradient menuBackgroundColor = new ExtGradient
        {
            colors = ExtGradient.GetSimpleGradient(new Color32(255, 128, 0, 128), new Color32(255, 102, 0, 128))
        };

        public static ExtGradient[] buttonColors = {
            new ExtGradient
            {
                colors = ExtGradient.GetSolidGradient(new Color32(170, 85, 0, 255))
            },
            new ExtGradient
            {
                colors = ExtGradient.GetSolidGradient(new Color32(85, 42, 0, 255))
            }
        };

        public static ExtGradient[] textColors = {
            new ExtGradient
            {
                colors = ExtGradient.GetSolidGradient(new Color32(255, 190, 125, 255))
            },
            new ExtGradient
            {
                colors = ExtGradient.GetSolidGradient(new Color32(255, 190, 125, 255))
            },
            new ExtGradient
            {
                colors = ExtGradient.GetSolidGradient(new Color32(255, 190, 125, 255))
            }
        };

        public static int arrowType;
        public static readonly string[][] arrowTypes = {
            new[] {"<", ">"},
            new[] {"←", "→"},
            new[] { "    <sprite name=\"Left1\">", "    <sprite name=\"Right1\">"},
            new[] {"◄", "►"},
            new[] { "    <sprite name=\"Left2\">", "    <sprite name=\"Right2\">"},
            new[] {"‹", "›"},
            new[] {"«", "»"},
            new[] { "    <sprite name=\"Left3\">", "    <sprite name=\"Right3\">"},
            new[] {"-", "+"},
            new[] {"", ""},
            new[] {"v", "ʌ"},
            new[] { "v\nv\nv\nv\nv\nv", "ʌ\nʌ\nʌ\nʌ\nʌ\nʌ" },
            new[] {"<<<<<<", ">>>>>>"},
            new[] {"«-----", "-----»"},
            new[] {"<< Prev", "Next >>"},
            new[] {"‹ PREV", "NEXT ›"},
            new[] {"Previous Page", "Next Page"}
        };

        public static int themeType = 0;
        public static bool slowFadeColors;

        public static Vector3 pointerOffset = new Vector3(0f, -0.1f, 0f);

        public static bool thinMenu = true;
        public static bool longMenu;
        public static bool doubleMenu;
        // Double Menu only makes sense for the flat layout, so circle, diamond and the retro themes keep it off
        public static bool DoubleMenuActive => doubleMenu && !longMenu &&
            iiMenu.Frontend.Classes.Themes.MenuRetroTheme.Active == iiMenu.Frontend.Classes.Themes.RetroStyle.None &&
            !iiMenu.Frontend.Classes.Layouts.MenuCircleLayout.Active;
        // Half the width of one column when Double Menu splits the menu into two side-by-side pages
        public static float DoubleMenuColumnY => DoubleMenuActive ? (thinMenu ? 0.5f : 0.75f) * templateMenuWidth : 0f;
        // Buttons shown per page, doubled when two pages sit side by side
        public static int MenuPageSpan => TilesActive ? TileRows * TileColumns : (templateQuirks & QuirkQuickUI) != 0 ? DoubleMenuActive ? 24 : 12 : PageSize * (DoubleMenuActive ? 2 : 1);
        // The emoji page: a row of buttons and a label that stay on every page, then a grid of tiles
        public const string TileCategory = "Chat Emojis";
        public const int TileColumns = 5, TileHeaderButtons = 3, TileHeader = TileHeaderButtons + 1, TileHeaderRows = 2;
        public static int TileRows => Mathf.Max(1, Mathf.RoundToInt((PageSize - TileHeaderRows) * ButtonDistance / 0.15f));
        // Layouts that place the rows themselves show the same buttons as a normal list
        public static bool TilesFit => !longMenu && !clickGUI && (templateQuirks & QuirkQuickUI) == 0 &&
            iiMenu.Frontend.Classes.Themes.MenuRetroTheme.Active == iiMenu.Frontend.Classes.Themes.RetroStyle.None &&
            !iiMenu.Frontend.Classes.Layouts.MenuCircleLayout.Active;
        public static bool TilesActive => iiMenu.Modules.Manager.CurrentCategoryName == TileCategory && !Keyboard.isSearching && TilesFit;
        public static bool stretchMenuSize;
        public static bool lockButtonSize;
        public static bool settingsButton;
        public static bool favoriteButton;
        public static bool bindButton;
        public static bool hideTitle;
        public static bool flipMenu;
        public static bool shinyMenu;
        public static float menuAlpha = 1f;
        public static bool transparentMenu => menuAlpha < 0.999f;
        public static bool crystallizeMenu;
        public static bool outlineMenu;
        public static bool particleNetwork;
        public static bool menuSnow;
        public static bool topographic;
        public static int topographicSpeed = 10;
        public static int seasonalThemeIndex;
        public static int particleDotSize = 7;
        public static int particleLineSize = 2;
        // null means the outline follows the theme colors.
        public static iiMenu.Frontend.Colors.ExtGradient outlineMenuGradient;
        public static bool outlineMenuColorEnabled;
        public static iiMenu.Frontend.Colors.ExtGradient OutlineMenuColor => outlineMenuColorEnabled ? buttonColors[1] : outlineMenuGradient;
        public static bool outlineText;
        public static UnityEngine.Color outlineColor = UnityEngine.Color.black;
        public static bool underlineText;
        public static bool strikethroughText;
        public static bool smallCapsText;
        public static bool innerOutline;
        public static bool smoothLines;
        public static bool roundMenu;
        public static int menuShape;
        public static bool noPageNumber;
        public static bool disablePageButtons;
        public static bool swapButtonColors;
        public static int pageButtonType = 1;
        public static bool hideBrackets;
        public static bool flipArraylist;
        public static bool arraylistBackground, notificationBackground, infoBackground;
        public static bool flipNotifications;
        public static bool hidePointer;
        public static bool smoothPointer;
        public static bool rockWatermark = true;
        public static bool disableWatermark;
        public static bool hidePCWatermark;
        public static bool hidePCControls;
        public static bool hidePCRoomStatus;
        public static bool hidePCArraylist;
        // PC UI part scales: control panel, arraylist, room status, build label, watermark, info screen
        public static readonly float[] pcUIScale = { 1f, 1f, 1f, 1f, 1f, 1f };
        public static bool noAutoSizeText;
        public static float overflowTextScale = 1f;
        public static float menuThickness = 1f;
        public static float menuWidth = 1f;
        public static float menuHeight = 1f;
        public static float roundingAmount = 1f;
        public static float menuOutlineAmount = 1f;
        public static float textOutlineAmount = 1f;
        public static bool customMenuBackground;
        public static bool menuTrail;
        public static bool adaptiveButtons = true;
        public static int pcBackgroundIndex;
        public static bool scaleWithPlayer = true;
        public static float menuScale = 1f;
        public static int notificationScale = 30;
        public static int overlayScale = 30;
        public static int arraylistScale = 20;
        public static bool dynamicGradients;
        public static bool horizontalGradients;
        public static bool scrollingGradients;
        public static bool loopGradients;
        public static bool particleSpawnEffect;
        public static bool animatedTitle;
        public static bool gradientTitle;
        public static bool gradientText;
        public static bool rainbowText;
        public static bool searchBarMode;
        public static Texture2D customMenuBackgroundImage;
        public static Texture2D customWatermark;

        #endregion

        #region State

        public static bool isOnPC;
        public static bool IsSteam = true;
        public static bool Lockdown;

        public static bool HasLoaded;
        public static bool allowDetected;
        public static bool allowLegacy;
        public static float playTime;
        public static int frameCount;
        public static bool disorganized;
        public static bool zeroGravityMenu;
        public static bool menuCollisions;
        public static bool dropOnRemove = true;
        public static bool openedwithright;
        public static bool oneHand;
        public static bool clickGUI;
        public static bool imGuiMenu;
        public static bool xboxGuideMenu;
        public static bool dropdownMenu;
        public static bool lmaoboxMenu;
        public static bool gamesenseMenu;
        public static string templateMenuName;
        public static int templateQuirks;
        public const int QuirkHeart = 1, QuirkSearchBar = 2, QuirkSideDisconnect = 4, QuirkSideIcons = 8, QuirkLeave = 16, QuirkSideHome = 32, QuirkIconRow = 64, QuirkBlueDisconnect = 128, QuirkGradientBrackets = 256, QuirkSearchTop = 512, QuirkCenterDisconnect = 1024, QuirkJokerTabs = 2048, QuirkBottomHome = 4096, QuirkTitleFade = 8192, QuirkDisconnectRow2 = 16384, QuirkLeftRows = 32768, QuirkNarrowDisconnect = 65536, QuirkQuickUI = 131072;
        public static string templateSubtitle;
        public static UnityEngine.GradientColorKey[] templateTitleGradient;
        public static iiMenu.Frontend.Colors.ExtGradient templatePageColor;
        public static GradientColorKey[] templateBracketGradient;
        public static string templateFooter;
        public static string templateBackdrop, templateOrnament, templateBackdropTexture, templateBackdropInnerTexture;
        public static float templateMenuWidth = 1f, templateBackdropScale = 1f, templateRowHeight = 1f;
        public static bool templateHideHeader, templateHidePrevFirst, templateBackdropFlip;
        public static float templateBackdropDepth = 1f, templateBackdropWidth = 1f;
        public static Vector2? templateSearchPos, templateSettingsIconPos;
        public static Color32? templateOrnamentColor;
        public static Color32? templateBackdropInner;
        public static iiMenu.Frontend.Colors.ExtGradient templateDisconnectColor, templateReturnColor, templateOutlineBackground, templateOutlineButtons;
        public static TMPro.TextMeshPro templateTitle;
        public static string templateTitleBase, templateTitleToken;
        public static float templateButtonWidth = 1f, templateButtonHeight = 1f;
        public static string templateResolvedName;
        public static iiMenu.Frontend.Colors.ExtGradient templateButtonColor;

        public static int _pageSize = 8;
        public static int PageSize
        {
            get => _pageSize - buttonOffset - BottomRows;
            set => _pageSize = value;
        }

        public static int BottomRows => pageButtonType == 8 ? 1 : pageButtonType == 11 ? 2 : pageButtonType == 12 ? 1 : (templateQuirks & QuirkBottomHome) != 0 ? 1 : 0;

        public static float StretchLength => stretchMenuSize ? (_pageSize - 8) * 0.1f : 0f;

        public static float ButtonDistance
        {
            get => stretchMenuSize ? 0.1f : 0.8f / _pageSize;
        }

        public static float ButtonSize => lockButtonSize ? 0.1f : ButtonDistance;

        public static int pageOffset;
        public static int pageNumber;
        public static bool pageScrolling;

        public static int buttonClickSound = 8;
        public static int buttonClickVolume = 4;
        public static int buttonOffset = 0;
        public static int menuButtonIndex = 1;
        public static bool toggleButton;
        public static bool toggleButtonActive;

        public static bool doButtonsVibrate = true;
        public static bool serversidedButtonSounds;

        public static bool joystickMenu;

        public static bool physicalMenu;

        public static bool barkMenu;
        public static bool barkMenuOpen;

        public static bool ringMenu;

        public static Vector3 physicalOpenPosition = Vector3.zero;
        public static bool joystickOpen;
        public static bool smoothMenuPosition;
        public static bool smoothMenuRotation;
        public static int joystickButtonSelected;
        public static string joystickSelectedButton = "";

        public static int joystickMenuPosition;
        public static Vector3[] joystickMenuPositions = {
            new Vector3(0.3f, 0.2f, 1f),
            new Vector3(-0.3f, 0.2f, 1f),
            new Vector3(0.3f, -0.2f, 1f),
            new Vector3(-0.3f, -0.2f, 1f),
            new Vector3(0f, -0.1f, 0.5f),
            new Vector3(0.3f, -0.1f, 1f),
            new Vector3(-0.3f, -0.1f, 1f),
            new Vector3(0f, 0.2f, 1f),
            new Vector3(0f, -0.2f, 1f),
        };

        public static bool rightHand;
        public static bool bothHands;
        public static bool wristMenu;
        public static bool explodeMenu;
        public static bool watchMenu;

        public static bool stackNotifications;
        public static bool disableNotifications;
        public static bool disableMasterClientNotifications;
        public static bool disableRoomNotifications;
        public static bool disableServerErrorNotifications;
        public static bool disablePlayerNotifications;
        public static bool disableTips;
        public static bool clearNotificationsOnDisconnect;
        public static bool showEnabledModsVR = true;
        public static bool advancedArraylist;
        public static bool hideSettings;
        public static bool hideArraylistSettings;
        public static bool HideCategoryFromArraylist(string category) =>
            (hideSettings || hideArraylistSettings) && category.Contains("Settings");
        public static bool hideMacros;
        public static bool hideTextOnCamera;
        public static bool incrementalButtons = true;
        public static bool incrementalSliders;
        public static bool incrementalDropdowns;
        public static bool disableDisconnectButton;
        public static bool disableFpsCounter;
        public static bool disableReturnButton;
        public static bool homeButton;
        public static bool leftHomeButton;
        public static bool leftExitButton;
        public static bool legacyMenuLoading;
        public static bool enableDebugButton;

        public static bool ghostException;
        public static bool disableGhostview;
        public static bool legacyGhostview;
        public static bool checkMode;
        public static string CosmeticsOwned;

        public static bool doCustomName;
        public static string customMenuName = "Your Text Here";
        public static readonly string menuName =
#if LEGAL
            "<b>ii's Stupid Menu²</b> Legal";
#else
            "<b>ii's Stupid Menu²</b>";
#endif

        public static int? fullModAmount;

        public static bool dynamicSounds;
        public static bool exclusivePageSounds;
        public static bool dynamicAnimations;
        // Multiplier for Dynamic Animations: 1 is normal, higher plays faster, lower plays slower.
        public static float animationSpeed = 1f;
        public static int animationType;
        public static string lastClickedName = "";

        public static Key KeyboardBind =>
            Modules.Categories.Settings.pcBindings.TryGetValue(Modules.Categories.Settings.ControllerBinding.Keyboard, out Key key) ? key : Key.Q;

        public static bool isMenuButtonHeld;
        public static bool shouldBePC;

        public static bool ToggleBindings = true;
        public static bool IsBinding;
        public static string BindInput = "";
        public static bool IsRebinding;

        public static readonly Dictionary<string, List<string>> ModBindings = new Dictionary<string, List<string>> {
            { "A", new List<string>() },
            { "B", new List<string>() },
            { "X", new List<string>() },
            { "Y", new List<string>() },
            { "LG", new List<string>() },
            { "RG", new List<string>() },
            { "LT", new List<string>() },
            { "RT", new List<string>() },
            { "LJ", new List<string>() },
            { "RJ", new List<string>() },
        };

        public static readonly List<string> quickActions = new List<string>();

        public static Camera TPC;
        public static GameObject menu;
        public static Transform menuLayout;
        public static Quaternion MenuLayoutRotation => Quaternion.Euler(-90f, 90f, 0f);
        public static GameObject menuBackground;
        public static GameObject reference;
        public static VideoPlayer videoPlayer;
        public static SphereCollider buttonCollider;
        public static GameObject canvasObj;
        public static TextMeshPro fpsCount;
        public static TextMeshPro quickClock;
        public static TextMeshPro quickStats;
        public static bool quickLeftOpen, quickRightOpen;
        public static Image watermarkImage;
        public static bool fpsCountTimed;
        public static bool fpsCountAverage;
        public static bool ftCount;
        public static bool pingCount;
        public static bool acceptedDonations;
        public static float lastDeltaTime = 1f;
        public static TextMeshPro title;
        public static VRRig GhostRig;
        public static Material CrystalMaterial;
        public static Material watermarkMat;
        public static GameObject menuSpawnPosition;

        public static GameObject TryOnRoom;

        public class WatchInfo
        {
            public GameObject gameObject;
            public TMP_Text text;
            public GameObject shell;
            public Image indicator;

            public void Update()
            {
                if (gameObject == null || shell == null || text == null) return;
                Renderer renderer = shell.GetComponent<Renderer>();
                if (text.font != activeFont)
                    text.SafeSetFont(activeFont);
                if (text.fontStyle != activeFontStyle)
                    text.SafeSetFontStyle(activeFontStyle);
                if (renderer.sharedMaterial != CustomBoards.BoardMaterial)
                    renderer.sharedMaterial = CustomBoards.BoardMaterial;
            }
        }

        public static readonly WatchInfo[] Watches = new WatchInfo[2];

        public static readonly List<string> favorites = new List<string> { "Exit Favorite Mods" };
        public static readonly List<string> skipButtons = new List<string> { };
        public static readonly List<string> warnedButtons = new List<string> { };
        public static bool translate;

        public static Vector3 closePosition;

        public static float timeMenuStarted = -1f;
        public static float buttonCooldown;
        public static float buttonPressDelay = 0.2f;

        public static int notificationDecayTime = 1000;
        public static bool redactText;

        public static bool annoyingMode;

        [RunOnLaunch(LaunchPriority.Settings)]
        public static void Initialize()
        {
            timeMenuStarted = Time.time;
            IsSteam = ManagerRegistry.PlayFabAuthenticator.platform;
        }

        [RunOnLaunch(LaunchPriority.Scene)]
        public static void InitializeScene()
        {
            CrystalMaterial = GameObj.GetObject("LocalObjects_Prefab/ForestToCave/C_Crystal_Chunk")?.GetComponent<Renderer>()?.material;
            // OwnedAssets destroys materials named (Instance), and this one is shared
            if (CrystalMaterial != null)
                CrystalMaterial.name = "iiMenu_Crystal";
            TryOnRoom = GameObj.GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Cosmetics Room Triggers/TryOnRoom");

            fullModAmount ??= Manager.modules.Values.SelectMany(list => list).ToArray().Length;
        }

        #endregion
    }
}
