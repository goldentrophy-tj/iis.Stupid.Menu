/*
 * ii's Stupid Menu  Libraries/Mothership/MothershipApi.cs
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
using System;

namespace iiMenu.Libraries.Mothership
{
    /// <summary>
    /// Thin, callback-safe wrapper over <see cref="MothershipClientApiUnity"/>.
    /// Every call checks the SDK is enabled (and logged in where required), logs failures, and accepts an
    /// optional success/error callback so callers never touch the GCHandle callback plumbing.
    /// Login calls only need <see cref="IsEnabled"/>; every other call needs <see cref="IsLoggedIn"/>.
    /// </summary>
    public static class MothershipApi
    {
        public static bool IsEnabled => MothershipClientApiUnity.IsEnabled();

        public static bool IsLoggedIn => MothershipClientContext.IsClientLoggedIn();

        public static bool IsAvailable => IsEnabled && IsLoggedIn;

        /// <summary>Your Mothership player id, or null when not logged in.</summary>
        public static string PlayerId => IsLoggedIn ? MothershipClientContext.MothershipId : null;

        public static string BaseUrl => MothershipClientApiUnity.MothershipBaseUrl;
        public static string TitleId => MothershipClientApiUnity.TitleId;
        public static string EnvironmentId => MothershipClientApiUnity.EnvironmentId;
        public static string DeploymentId => MothershipClientApiUnity.DeploymentId;
        public static string WebSocketUrl => MothershipClientApiUnity.MothershipWebSocketUrl;

        /// <summary>
        /// Runs any logged-in <see cref="MothershipClientApiUnity"/> call with readiness checks,
        /// logging, and null-safe callbacks. Returns false when the call was not started.
        /// </summary>
        public static bool Run<T>(
            string label,
            Func<Action<T>, Action<MothershipError, int>, bool> call,
            Action<T> onSuccess = null,
            Action<MothershipError> onError = null) =>
            Execute(label, IsAvailable, call, onSuccess, onError);

        /// <summary>Same as <see cref="Run{T}"/> but only needs the SDK enabled (login calls).</summary>
        public static bool RunLogin<T>(
            string label,
            Func<Action<T>, Action<MothershipError, int>, bool> call,
            Action<T> onSuccess = null,
            Action<MothershipError> onError = null) =>
            Execute(label, IsEnabled, call, onSuccess, onError);

        private static bool Execute<T>(
            string label,
            bool ready,
            Func<Action<T>, Action<MothershipError, int>, bool> call,
            Action<T> onSuccess,
            Action<MothershipError> onError)
        {
            if (!ready)
            {
                Fail(label, onError, "Mothership is not enabled or you are not logged in.");
                return false;
            }

            try
            {
                bool started = call(
                    result =>
                    {
                        try { onSuccess?.Invoke(result); }
                        catch (Exception exception) { Logs.Debug(exception); }
                    },
                    (error, status) =>
                    {
                        Logs.LogError($"{label} failed ({status}): {error?.Name} {error?.Message}");
                        try { onError?.Invoke(error); }
                        catch (Exception exception) { Logs.Debug(exception); }
                    });

                if (!started)
                    Logs.LogWarning($"{label} could not be started.");
                return started;
            }
            catch (Exception exception)
            {
                Logs.LogError($"{label} threw: {exception}");
                onError?.Invoke(new MothershipError("Exception", exception.Message));
                return false;
            }
        }

        #region Login
        public static bool LogInWithInsecure1(string username, string accountId, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("LogInWithInsecure1", (s, e) => MothershipClientApiUnity.LogInWithInsecure1(username, accountId, s, e), onSuccess, onError);

        public static bool LogInWithQuest(string nonce, string userId, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("LogInWithQuest", (s, e) => MothershipClientApiUnity.LogInWithQuest(nonce, userId, s, e), onSuccess, onError);

        public static bool StartLogInWithQuest(string userId, Action<PlayerQuestBeginLoginV2Response> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("StartLogInWithQuest", (s, e) => MothershipClientApiUnity.StartLogInWithQuest(userId, s, e), onSuccess, onError);

        public static bool CompleteLogInWithQuest(string userId, string attestationToken, string nonce, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("CompleteLogInWithQuest", (s, e) => MothershipClientApiUnity.CompleteLogInWithQuest(userId, attestationToken, nonce, s, e), onSuccess, onError);

        public static bool LogInWithRift(string nonce, string userId, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("LogInWithRift", (s, e) => MothershipClientApiUnity.LogInWithRift(nonce, userId, s, e), onSuccess, onError);

        public static bool LogInWithGoogle(string token, string userId, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("LogInWithGoogle", (s, e) => MothershipClientApiUnity.LogInWithGoogle(token, userId, s, e), onSuccess, onError);

        public static bool LogInWithApple(string signature, string gamePlayerId, string teamPlayerId, string certUri, string salt, string timestamp, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("LogInWithApple", (s, e) => MothershipClientApiUnity.LogInWithApple(signature, gamePlayerId, teamPlayerId, certUri, salt, timestamp, s, e), onSuccess, onError);

        public static bool StartLoginWithSteam(Action<PlayerSteamBeginLoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("StartLoginWithSteam", (s, e) => MothershipClientApiUnity.StartLoginWithSteam(s, e), onSuccess, onError);

        public static bool CompleteLoginWithSteam(string nonce, string steamTicket, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("CompleteLoginWithSteam", (s, e) => MothershipClientApiUnity.CompleteLoginWithSteam(nonce, steamTicket, s, e), onSuccess, onError);

        public static bool LogInWithSynthesisVR(long deviceId, Action<LoginResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            RunLogin("LogInWithSynthesisVR", (s, e) => MothershipClientApiUnity.LogInWithSynthesisVR(deviceId, s, e), onSuccess, onError);
        #endregion

        #region User data
        public static bool GetUserData(string key, Action<MothershipUserData> onSuccess, Action<MothershipError> onError = null, string targetId = "") =>
            Run("GetUserData", (s, e) => MothershipClientApiUnity.GetUserDataValue(key, s, e, targetId), onSuccess, onError);

        public static bool SetUserData(string key, string value, Action<SetUserDataResponse> onSuccess = null, Action<MothershipError> onError = null, string targetId = "") =>
            Run("SetUserData", (s, e) => MothershipClientApiUnity.SetUserDataValue(key, value, s, e, targetId), onSuccess, onError);
        #endregion

        #region Inventory, store and purchases
        public static bool GetInventory(Action<MothershipGetInventoryResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetInventory", (s, e) => MothershipClientApiUnity.GetUserInventory(s, e), onSuccess, onError);

        public static bool GetInventoryOf(string mothershipId, Action<MothershipGetMergedInventoryResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetInventoryOf", (s, e) => MothershipClientApiUnity.GetUserInventory(mothershipId, s, e), onSuccess, onError);

        public static bool GetStorefront(string[] offerDisplays, Action<MothershipGetStorefrontResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetStorefront", (s, e) => MothershipClientApiUnity.GetStorefront(offerDisplays, s, e), onSuccess, onError);

        public static bool PurchaseOffer(string offerDisplayId, string offerId, int displayIndex, Action<MothershipPurchaseOfferResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("PurchaseOffer", (s, e) => MothershipClientApiUnity.PurchaseOffer(offerDisplayId, offerId, displayIndex, s, e), onSuccess, onError);

        public static bool ConsumeConsumable(string entitlementId, Action<MothershipConsumeConsumableResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("ConsumeConsumable", (s, e) => MothershipClientApiUnity.ConsumeConsumable(entitlementId, s, e), onSuccess, onError);

        public static bool RefreshMetaIAP(Action<MothershipRefreshIAPResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("RefreshMetaIAP", (s, e) => MothershipClientApiUnity.RefreshMetaIAP(s, e), onSuccess, onError);

        public static bool InitSteamPurchase(string displayId, string offerId, int displayIndex, Action<InitSteamPurchaseResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("InitSteamPurchase", (s, e) => MothershipClientApiUnity.InitSteamPurchase(displayId, offerId, displayIndex, s, e), onSuccess, onError);

        public static bool FinalizeSteamPurchase(string steamOrderId, Action<FinalizeSteamPurchaseResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("FinalizeSteamPurchase", (s, e) => MothershipClientApiUnity.FinalizeSteamPurchase(steamOrderId, s, e), onSuccess, onError);
        #endregion

        #region Subscriptions
        public static bool GetSubscriptions(Action<GetMySubscriptionsResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetSubscriptions", (s, e) => MothershipClientApiUnity.GetAndRefreshMySubscriptions(s, e), onSuccess, onError);

        public static bool GetRoomSubscriptions(string[] playerIds, Action<BulkGetSubscriptionsResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetRoomSubscriptions", (s, e) => MothershipClientApiUnity.GetRoomPlayerSubscriptions(playerIds, s, e), onSuccess, onError);

        public static bool InitSteamSubscriptionTransaction(string sku, string frequencyUnit, int frequency, int priceInUsdCents, Action<InitSteamSubscriptionPurchaseResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("InitSteamSubscriptionTransaction", (s, e) => MothershipClientApiUnity.InitSteamSubscriptionTransaction(sku, frequencyUnit, frequency, priceInUsdCents, s, e), onSuccess, onError);

        public static bool FinalizeSteamSubscriptionTransaction(string steamOrderId, Action<FinalizeSteamSubscriptionPurchaseResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("FinalizeSteamSubscriptionTransaction", (s, e) => MothershipClientApiUnity.FinalizeSteamSubscriptionTransaction(steamOrderId, s, e), onSuccess, onError);
        #endregion

        #region Progression
        public static bool GetProgression(Action<GetProgressionTrackValuesForPlayerResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetProgression", (s, e) => MothershipClientApiUnity.GetPlayerProgressionData(s, e), onSuccess, onError);

        public static bool GetProgressionTrees(Action<GetProgressionTreesForPlayerResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetProgressionTrees", (s, e) => MothershipClientApiUnity.GetPlayerProgressionTreesData(s, e), onSuccess, onError);
        #endregion

        #region Reports, events, title data, files
        public static bool CreateReport(string reportedUserId, int category, bool moddedClient, string metadata, Action<CreateReportResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("CreateReport", (s, e) => MothershipClientApiUnity.CreateReport(reportedUserId, category, moddedClient, metadata, s, e), onSuccess, onError);

        public static bool WriteEvents(string callerId, MothershipWriteEventsRequest request, Action<MothershipWriteEventsResponse> onSuccess = null, Action<MothershipError> onError = null) =>
            Run("WriteEvents", (s, e) => MothershipClientApiUnity.WriteEvents(callerId, request, s, e), onSuccess, onError);

        public static bool GetTitleData(string[] keys, Action<ListClientMothershipTitleDataResponse> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetTitleData", (s, e) => MothershipClientApiUnity.ListMothershipTitleData(TitleId, EnvironmentId, DeploymentId, new StringVector(keys), s, e), onSuccess, onError);

        public static bool GetDLCFileDetails(string fileId, Action<SharedDownloadableFileResult> onSuccess, Action<MothershipError> onError = null) =>
            Run("GetDLCFileDetails", (s, e) => MothershipClientApiUnity.GetDLCFileDetails(fileId, s, e), onSuccess, onError);
        #endregion

        #region Notifications and misc
        /// <summary>Raised for every push notification the SDK socket delivers.</summary>
        public static event Action<string, string> NotificationReceived;

        private static bool notificationsHooked;

        /// <summary>Starts forwarding SDK notifications to <see cref="NotificationReceived"/>. Safe to call twice.</summary>
        public static void StartNotifications()
        {
            if (notificationsHooked || !IsEnabled)
                return;

            notificationsHooked = true;
            MothershipClientApiUnity.OnMessageNotificationSocket += (message, _) =>
            {
                try { NotificationReceived?.Invoke(message?.Title, message?.Body); }
                catch (Exception exception) { Logs.Debug(exception); }
            };
            MothershipClientApiUnity.OpenNotificationsSocket();
        }

        public static bool OpenNotificationsSocket() =>
            IsEnabled && MothershipClientApiUnity.OpenNotificationsSocket();

        public static void CloseWebSockets()
        {
            if (IsEnabled)
                MothershipClientApiUnity.CloseWebSockets();
        }

        public static void TickWebSockets(float deltaTime)
        {
            if (IsEnabled)
                MothershipClientApiUnity.TickWebSockets(deltaTime);
        }

        public static void Tick(float deltaTime)
        {
            if (IsEnabled)
                MothershipClientApiUnity.Tick(deltaTime);
        }

        public static void SetLanguage(string language)
        {
            if (IsEnabled)
                MothershipClientApiUnity.SetLanguage(language);
        }

        public static void SetLogCallback(Action<MothershipLogLevel, string> callback)
        {
            if (IsEnabled)
                MothershipClientApiUnity.SetLogCallback(callback);
        }

        public static void SetAuthRefreshedCallback(Action<string> callback)
        {
            if (IsEnabled)
                MothershipClientApiUnity.SetAuthRefreshedCallback(callback);
        }

        public static void ForgetCredentials()
        {
            if (IsEnabled)
                MothershipClientApiUnity.ForgetAllCredentials();
        }
        #endregion

        private static void Fail(string label, Action<MothershipError> onError, string message)
        {
            Logs.LogWarning($"{label}: {message}");
            try { onError?.Invoke(new MothershipError("NotAvailable", message)); }
            catch (Exception exception) { Logs.Debug(exception); }
        }
    }
}
