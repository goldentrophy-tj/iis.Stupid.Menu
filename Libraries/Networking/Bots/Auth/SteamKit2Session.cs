/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/SteamKit2Session.cs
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

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// One Steam account session via SteamKit2, loaded at runtime (never compile
    /// referenced). All calls go through reflection, so SteamKit2 only needs to be
    /// present when a bot actually logs on. Ticket method names differ across
    /// SteamKit2 versions, so both GetAuthTicketForWebApi and GetAuthSessionTicket
    /// are probed at call time.
    /// </summary>
    public sealed class SteamKit2Session
    {
        public string Username { get; }
        public bool LoggedOn { get; private set; }
        public string SteamId64 { get; private set; }

        internal string Password { get; }
        internal string SharedSecret { get; }
        internal object Client { get; private set; }
        internal object User { get; private set; }
        internal object Apps { get; private set; }
        internal Action<bool, string> OnDone { get; set; }

        private readonly ConcurrentQueue<Action> pending = new ConcurrentQueue<Action>();

        public SteamKit2Session(string username, string password, string sharedSecret)
        {
            Username = username;
            Password = password;
            SharedSecret = sharedSecret;
        }

        public static bool Available => SteamKit2Reflection.Assembly != null;

        internal void Attach(object client, object user, object apps)
        {
            Client = client;
            User = user;
            Apps = apps;
        }

        internal void SetLoggedOn(string steamId64)
        {
            LoggedOn = true;
            SteamId64 = steamId64;
        }

        internal void Post(Action action) => pending.Enqueue(action);

        /// <summary>Drains queued callback work onto the Unity thread. Call once per frame.</summary>
        public void Tick()
        {
            while (pending.TryDequeue(out Action action))
            {
                try { action(); }
                catch (Exception e) { Logs.LogError($"SteamKit2 callback error: {e.Message}"); }
            }
        }

        public string GetWebApiTicket(string identity)
            => SteamKit2Reflection.GetWebApiTicket(User, identity);

        public string GetSessionTicket(uint appId)
            => SteamKit2Reflection.GetSessionTicket(User, appId);

        public void LogOff()
        {
            SteamKit2Reflection.LogOff(Client);
            LoggedOn = false;
        }
    }

    /// <summary>Reflection bridge to SteamKit2, resolved once from the loaded assembly.</summary>
    internal static class SteamKit2Reflection
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static Assembly Assembly { get; private set; }
        private static Type clientType, userType, appsType;

        public static void Init(Assembly assembly)
        {
            Assembly = assembly;
            if (assembly == null) return;

            clientType = assembly.GetType("SteamKit2.SteamClient");
            userType = assembly.GetType("SteamKit2.SteamUser");
            appsType = assembly.GetType("SteamKit2.SteamApps");
            Logs.Log($"SteamKit2 loaded: client={clientType != null} user={userType != null} apps={appsType != null}");
        }

        public static void StartLogOn(SteamKit2Session session, Action<bool, string> done)
        {
            session.OnDone = done;
            try
            {
                object client = Activator.CreateInstance(clientType);

                MethodInfo getHandler = FindMethod(clientType, "GetHandler", 0);
                object user = getHandler != null ? getHandler.MakeGenericMethod(userType).Invoke(client, null) : null;
                object apps = getHandler != null ? getHandler.MakeGenericMethod(appsType).Invoke(client, null) : null;

                session.Attach(client, user, apps);

                Subscribe(client, "SteamUser+LoggedOnCallback", data => OnLoggedOn(session, data));
                Subscribe(client, "SteamClient+ConnectedCallback", _ => SendLogOn(session, null));

                clientType.GetMethod("Connect", All)?.Invoke(client, null);
            }
            catch (Exception e)
            {
                done?.Invoke(false, e.Message);
            }
        }

        private static void SendLogOn(SteamKit2Session session, string twoFactor)
        {
            try
            {
                object details = Activator.CreateInstance(userType.GetNestedType("LogOnDetails", All));
                Set(details, "Username", session.Username);
                Set(details, "Password", session.Password);
                Set(details, "ShouldRememberPassword", true);
                if (!string.IsNullOrEmpty(twoFactor))
                    Set(details, "TwoFactorCode", twoFactor);

                FindMethod(userType, "LogOn", 1)?.Invoke(session.User, new[] { details });
            }
            catch (Exception e)
            {
                session.OnDone?.Invoke(false, e.Message);
            }
        }

        private static void OnLoggedOn(SteamKit2Session session, object callback)
        {
            string result = Get(callback, "Result")?.ToString() ?? "";

            if (result.Contains("NeedTwoFactor") || result.Contains("NeedEmail"))
            {
                if (!string.IsNullOrEmpty(session.SharedSecret))
                {
                    SendLogOn(session, SteamTotp.GenerateAuthCode(session.SharedSecret));
                    return;
                }
                session.OnDone?.Invoke(false, "Steam Guard required but no shared secret");
                return;
            }

            if (result == "OK" || result == "LoggedOnElsewhere")
            {
                session.SetLoggedOn(Get(callback, "ClientSteamID")?.ToString());
                session.OnDone?.Invoke(true, null);
                return;
            }

            session.OnDone?.Invoke(false, "logon result: " + result);
        }

        public static string GetWebApiTicket(object user, string identity)
        {
            try
            {
                MethodInfo webApi = FindMethod(user.GetType(), "GetAuthTicketForWebApi", 1);
                if (webApi != null)
                    return TicketHex(AwaitResult(webApi.Invoke(user, new object[] { identity })));

                MethodInfo session = FindMethod(user.GetType(), "GetAuthSessionTicket", 1);
                if (session != null)
                    return TicketHex(InvokeCallback(session, user));

                Logs.LogError("SteamKit2: no ticket method found");
                return null;
            }
            catch (Exception e)
            {
                Logs.LogError($"SteamKit2 webapi ticket failed: {e.Message}");
                return null;
            }
        }

        public static string GetSessionTicket(object user, uint appId)
        {
            try
            {
                MethodInfo m = FindMethod(user.GetType(), "GetAuthSessionTicket", 1)
                               ?? FindMethod(user.GetType(), "GetAuthTicketForWebApi", 1);
                if (m == null) return null;

                object ticket = m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string)
                    ? AwaitResult(m.Invoke(user, new object[] { appId.ToString() }))
                    : InvokeCallback(m, user);
                return TicketHex(ticket);
            }
            catch (Exception e)
            {
                Logs.LogError($"SteamKit2 session ticket failed: {e.Message}");
                return null;
            }
        }

        public static void LogOff(object client)
        {
            try { clientType.GetMethod("Disconnect", All)?.Invoke(client, null); } catch { }
        }

        // ---- reflection helpers ----

        private static MethodInfo FindMethod(Type type, string name, int argCount)
        {
            foreach (MethodInfo m in type.GetMethods(All))
                if (m.Name == name && m.GetParameters().Length == argCount && !m.IsGenericMethodDefinition)
                    return m;
            return null;
        }

        // Generic Subscribe<T>(Action<T>) -> routes to Action<object> via Handler<T>.
        private static void Subscribe(object client, string callbackTypeName, Action<object> handler)
        {
            Type cbType = Assembly.GetType("SteamKit2." + callbackTypeName);
            if (cbType == null) return;

            Type handlerOpen = typeof(Handler<>).MakeGenericType(cbType);
            object handlerObj = Activator.CreateInstance(handlerOpen, handler);
            MethodInfo onMethod = handlerOpen.GetMethod("On");
            Delegate del = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(cbType), handlerObj, onMethod);

            foreach (MethodInfo m in clientType.GetMethods(All))
            {
                if (m.Name != "Subscribe" || !m.IsGenericMethodDefinition || m.GetParameters().Length != 1)
                    continue;
                try
                {
                    m.MakeGenericMethod(cbType).Invoke(m.IsStatic ? null : client, new object[] { del });
                    return;
                }
                catch { }
            }
        }

        private sealed class Handler<T>
        {
            private readonly Action<object> inner;
            public Handler(Action<object> inner) { this.inner = inner; }
            public void On(T value) => inner(value);
        }

        private static object AwaitResult(object taskObj)
        {
            if (taskObj == null) return null;
            if (taskObj is Task task)
            {
                try { task.Wait(15000); } catch { }
                return task.GetType().GetProperty("Result", All)?.GetValue(task);
            }
            return taskObj;
        }

        private static object InvokeCallback(MethodInfo method, object instance)
        {
            object captured = null;
            Type cbType = method.GetParameters()[0].ParameterType;

            Type handlerOpen = typeof(Capture<>).MakeGenericType(cbType);
            object handlerObj = Activator.CreateInstance(handlerOpen, (Action<object>)(o => captured = o));
            Delegate del = Delegate.CreateDelegate(cbType, handlerObj, handlerOpen.GetMethod("On"));

            method.Invoke(instance, new object[] { del });

            for (int i = 0; i < 500 && captured == null; i++)
                System.Threading.Thread.Sleep(10);
            return captured;
        }

        private sealed class Capture<T>
        {
            private readonly Action<object> inner;
            public Capture(Action<object> inner) { this.inner = inner; }
            public void On(T value) => inner(value);
        }

        private static string TicketHex(object ticket)
        {
            if (ticket == null) return null;
            PropertyInfo dataProp = ticket.GetType().GetProperty("Data", All);
            if (dataProp?.GetValue(ticket) is byte[] bytes)
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            return null;
        }

        private static object Get(object obj, string member)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(member, All);
            if (p != null) return p.GetValue(obj);
            return t.GetField(member, All)?.GetValue(obj);
        }

        private static void Set(object obj, string member, object value)
        {
            if (obj == null) return;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(member, All);
            if (p != null && p.CanWrite) { p.SetValue(obj, value); return; }
            t.GetField(member, All)?.SetValue(obj, value);
        }
    }
}
