/*
 * ii's Stupid Menu  Libraries/Mothership/MothershipRaw.cs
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
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;

namespace iiMenu.Libraries.Mothership
{
    /// <summary>
    /// Access to the Mothership client calls that the Unity facade does not wrap: shared groups
    /// (per-group custom data, i.e. "room properties"), user data list/delete, username checks,
    /// permissions, game sessions, and the raw SWIG client itself for anything else.
    /// </summary>
    public static class MothershipRaw
    {
        private static readonly FieldInfo clientField =
            typeof(MothershipClientApiUnity).GetField("client", BindingFlags.NonPublic | BindingFlags.Static);

        /// <summary>The underlying SWIG client. Null when the SDK failed to initialize.</summary>
        public static MothershipClientApiClient Client =>
            (MothershipClientApiClient)clientField?.GetValue(null);

        private sealed class Pair<T>
        {
            public readonly Action<T> Success;
            public readonly Action<MothershipError> Error;
            public Pair(Action<T> success, Action<MothershipError> error) { Success = success; Error = error; }
        }

        private static bool Ready(out MothershipClientApiClient client)
        {
            client = Client;
            if (client == null || !MothershipClientApiUnity.IsEnabled() || !MothershipClientContext.IsClientLoggedIn())
            {
                Logs.LogWarning("MothershipRaw: Mothership is not enabled or you are not logged in.");
                return false;
            }
            return true;
        }

        private static bool Start<T>(Pair<T> pair, out IntPtr userData)
        {
            userData = (IntPtr)GCHandle.Alloc(pair);
            return true;
        }

        private static void Dispatch<T>(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData, Func<MothershipResponse, T> parse)
        {
            if (userData == IntPtr.Zero)
                return;

            GCHandle handle = (GCHandle)userData;
            Pair<T> pair = handle.Target as Pair<T>;
            try
            {
                if (pair == null)
                    return;

                if (wasSuccess)
                    pair.Success?.Invoke(parse(response));
                else
                    pair.Error?.Invoke(error);
            }
            catch (Exception exception) { Logs.Debug(exception); }
            finally { handle.Free(); }
        }

        private static string Caller => MothershipClientContext.MothershipId;
        private static string Title => MothershipClientApiUnity.TitleId;
        private static string Env => MothershipClientApiUnity.EnvironmentId;

        #region Shared groups (room custom properties)

        public static bool CreateSharedGroup(string sharedGroupId, Action<CreateSharedGroupResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<CreateSharedGroupResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetCreateSharedGroupCompleteDelegateWrapper(SharedGroupCreateCb.Instance);
            return client.CreateSharedGroup(Caller, Title, Env, sharedGroupId, userData);
        }

        public static bool GetSharedGroupData(string sharedGroupId, IEnumerable<string> keys, bool getMembers, Action<GetSharedGroupDataResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<GetSharedGroupDataResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetGetSharedGroupDataCompleteDelegateWrapper(SharedGroupGetDataCb.Instance);
            return client.GetSharedGroupData(Caller, Title, Env, sharedGroupId, new StringVector(keys ?? Array.Empty<string>()), getMembers, userData);
        }

        public static bool UpdateSharedGroupData(string sharedGroupId, IDictionary<string, string> data, IDictionary<string, string> customTags, IEnumerable<string> keysToRemove, string permission, Action<UpdateSharedGroupDataResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<UpdateSharedGroupDataResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetUpdateSharedGroupDataCompleteDelegateWrapper(SharedGroupUpdateCb.Instance);
            return client.UpdateSharedGroupData(Caller, Title, Env, sharedGroupId, ToMap(data), ToMap(customTags), new StringVector(keysToRemove ?? Array.Empty<string>()), permission, userData);
        }

        public static bool AddSharedGroupMembers(string sharedGroupId, IEnumerable<string> mothershipIds, Action<AddSharedGroupMembersResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<AddSharedGroupMembersResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetAddSharedGroupMembersCompleteDelegateWrapper(SharedGroupAddCb.Instance);
            return client.AddSharedGroupMembers(Caller, Title, Env, sharedGroupId, new StringVector(mothershipIds ?? Array.Empty<string>()), userData);
        }

        public static bool RemoveSharedGroupMembers(string sharedGroupId, IEnumerable<string> mothershipIds, Action<RemoveSharedGroupMembersResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<RemoveSharedGroupMembersResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetRemoveSharedGroupMembersCompleteDelegateWrapper(SharedGroupRemoveCb.Instance);
            return client.RemoveSharedGroupMembers(Caller, Title, Env, sharedGroupId, new StringVector(mothershipIds ?? Array.Empty<string>()), userData);
        }

        private static StringKeyValueMap ToMap(IDictionary<string, string> data)
        {
            var map = new StringKeyValueMap();
            if (data != null)
                foreach (var entry in data)
                    map.Add(new KeyValuePair<string, string>(entry.Key, entry.Value));
            return map;
        }
        #endregion

        #region User data list and delete
        public static bool ListUserData(Action<ListUserDataResponse> onSuccess, Action<MothershipError> onError = null, string userId = "")
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<ListUserDataResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetListUserDataCompleteClientDelegateWrapper(ListUserDataCb.Instance);
            return client.ListUserData(Caller, string.IsNullOrEmpty(userId) ? Caller : userId, userData);
        }

        public static bool DeleteUserData(string keyName, Action<DeleteUserDataResponse> onSuccess, Action<MothershipError> onError = null, string userId = "", string metadataId = "")
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<DeleteUserDataResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetDeleteUserDataCompleteClientDelegateWrapper(DeleteUserDataCb.Instance);
            return client.DeleteUserData(Caller, string.IsNullOrEmpty(userId) ? Caller : userId, keyName, metadataId, userData);
        }
        #endregion

        #region Username and permissions
        public static bool ValidateUsername(string username, Action<ValidateUsernameResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<ValidateUsernameResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetValidateUsernameCompleteClientDelegateWrapper(ValidateUsernameCb.Instance);
            return client.ValidateUsername(Caller, username, userData);
        }

        public static bool GetPermissions(Action<ClientGetPermissionsResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<ClientGetPermissionsResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetClientGetPermissionsCompleteDelegateWrapper(PermissionsCb.Instance);
            return client.ClientGetPermissions(Caller, userData);
        }
        #endregion

        #region Game sessions
        public static bool ListGameSessions(int pageSize, int pageOffset, string region, string partition, int minEmptySlots, int maxEmptySlots, Action<ListGameSessionsClientResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<ListGameSessionsClientResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetListGameSessionsCompleteDelegateWrapper(ListGameSessionsCb.Instance);
            return client.ListGameSessions(Caller, pageSize, pageOffset, region, partition, minEmptySlots, maxEmptySlots, userData);
        }

        public static bool RequestJoinGameSession(string sessionId, Action<RequestJoinGameSessionClientResponse> onSuccess, Action<MothershipError> onError = null)
        {
            if (!Ready(out var client)) return false;
            var pair = new Pair<RequestJoinGameSessionClientResponse>(onSuccess, onError);
            Start(pair, out IntPtr userData);
            client.SetRequestJoinGameSessionCompleteDelegateWrapper(RequestJoinCb.Instance);
            return client.RequestJoinGameSession(Caller, sessionId, userData);
        }
        #endregion

        #region Callback directors
        private sealed class SharedGroupCreateCb : CreateSharedGroupCompleteClientDelegateWrapper
        {
            public static readonly SharedGroupCreateCb Instance = new SharedGroupCreateCb();
            private SharedGroupCreateCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, CreateSharedGroupResponse.FromMothershipResponse);
        }

        private sealed class SharedGroupGetDataCb : GetSharedGroupDataCompleteClientDelegateWrapper
        {
            public static readonly SharedGroupGetDataCb Instance = new SharedGroupGetDataCb();
            private SharedGroupGetDataCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, GetSharedGroupDataResponse.FromMothershipResponse);
        }

        private sealed class SharedGroupUpdateCb : UpdateSharedGroupDataCompleteClientDelegateWrapper
        {
            public static readonly SharedGroupUpdateCb Instance = new SharedGroupUpdateCb();
            private SharedGroupUpdateCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, UpdateSharedGroupDataResponse.FromMothershipResponse);
        }

        private sealed class SharedGroupAddCb : AddSharedGroupMembersCompleteClientDelegateWrapper
        {
            public static readonly SharedGroupAddCb Instance = new SharedGroupAddCb();
            private SharedGroupAddCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, AddSharedGroupMembersResponse.FromMothershipResponse);
        }

        private sealed class SharedGroupRemoveCb : RemoveSharedGroupMembersCompleteClientDelegateWrapper
        {
            public static readonly SharedGroupRemoveCb Instance = new SharedGroupRemoveCb();
            private SharedGroupRemoveCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, RemoveSharedGroupMembersResponse.FromMothershipResponse);
        }

        private sealed class ListUserDataCb : ListUserDataCompleteClientDelegateWrapper
        {
            public static readonly ListUserDataCb Instance = new ListUserDataCb();
            private ListUserDataCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, ListUserDataResponse.FromMothershipResponse);
        }

        private sealed class DeleteUserDataCb : DeleteUserDataCompleteClientDelegateWrapper
        {
            public static readonly DeleteUserDataCb Instance = new DeleteUserDataCb();
            private DeleteUserDataCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, DeleteUserDataResponse.FromMothershipResponse);
        }

        private sealed class ValidateUsernameCb : ValidateUsernameCompleteDelegateWrapper
        {
            public static readonly ValidateUsernameCb Instance = new ValidateUsernameCb();
            private ValidateUsernameCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, ValidateUsernameResponse.FromMothershipResponse);
        }

        private sealed class PermissionsCb : ClientGetPermissionsCompleteDelegateWrapper
        {
            public static readonly PermissionsCb Instance = new PermissionsCb();
            private PermissionsCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, ClientGetPermissionsResponse.FromMothershipResponse);
        }

        private sealed class ListGameSessionsCb : ListGameSessionsCompleteClientDelegateWrapper
        {
            public static readonly ListGameSessionsCb Instance = new ListGameSessionsCb();
            private ListGameSessionsCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, ListGameSessionsClientResponse.FromMothershipResponse);
        }

        private sealed class RequestJoinCb : RequestJoinGameSessionCompleteClientDelegateWrapper
        {
            public static readonly RequestJoinCb Instance = new RequestJoinCb();
            private RequestJoinCb() { swigCMemOwn = false; }
            public override void OnCompleteCallback(MothershipResponse response, bool wasSuccess, MothershipError error, IntPtr userData) =>
                Dispatch(response, wasSuccess, error, userData, RequestJoinGameSessionClientResponse.FromMothershipResponse);
        }
        #endregion
    }
}
