/*
 * ii's Stupid Menu  Libraries/Core/Scripts.cs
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
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Libraries.Core.Files;
using Module = iiMenu.Modules.Module;

namespace iiMenu.Libraries.Core
{
    public static class Scripts
    {
        private const string LibraryHash = "EE8506EF528AADF42BD03875FB1A18AAEE90C093F30A5D6690F519DBB435DF61";
        public const string Category = "Script Settings";
        private const string Tag = "#ff69b4";

        private class Script
        {
            public string Id;
            public string Name;
            public string Path;
            public string[] Code = new string[3];
            public Action[] Compiled = new Action[3];
            public bool[] Failed = new bool[3];
            public bool Active;
            public bool Started;
            public string Category;
        }

        private static readonly List<Script> list = new List<Script>();
        private static readonly List<Action> pending = new List<Action>();
        private static Script current;
        private static bool ready;
        private static bool fetching;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Scripts";
        private static string LibraryPath => $"{PluginInfo.BaseDirectory}/Libraries/mcs.dll";

        [RunOnLaunch(LaunchPriority.Plugins)]
        public static void Load()
        {
            foreach (Script script in list)
            {
                script.Active = false;
                try { Manager.RemoveModule(script.Category, script.Id); } catch { }
            }
            list.Clear();

            bool fresh = !Directory.Exists(Folder);
            Directory.CreateDirectory(Folder);
            if (fresh)
                WriteExample();

            foreach (string file in Directory.GetFiles(Folder, "*.json"))
                Register(file);
        }

        private static void Register(string file)
        {
            try
            {
                JObject data = JObject.Parse(File.ReadAllText(file));
                string fileName = Path.GetFileNameWithoutExtension(file);
                string name = (string)data["name"] ?? fileName;
                string category = (string)data["category"];
                if (category == null || !Manager.modules.ContainsKey(category))
                    category = Category;

                Script script = new Script
                {
                    Id = "Script: " + fileName,
                    Name = name,
                    Path = file,
                    Category = category,
                    Code = new[] { CodeOf(data["onEnable"]), CodeOf(data["update"]), CodeOf(data["onDisable"]) }
                };

                list.Add(script);
                Manager.AddModule(category, new Module
                {
                    name = script.Id,
                    displayName = iiMenu.Extensions.Strings.Bracket(Tag, "SCRIPT") + " " + name,
                    enableMethod = () => Enable(script),
                    method = () => Tick(script),
                    disableMethod = () => Disable(script),
                    toolTip = (string)data["description"] ?? "A custom script.",
                    excludeFromSave = true
                });
            }
            catch (Exception e) { Logs.Log("Error with loading script " + file + ": " + e.Message); }
        }

        private static string CodeOf(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
                return null;

            return token.Type == JTokenType.Array ? string.Join("\n", token.Select(line => (string)line)) : (string)token;
        }

        private static void Enable(Script script)
        {
            script.Active = true;
            script.Started = false;
            foreach (string key in state.Keys.Where(key => key.StartsWith(script.Id + "/")).ToArray())
                state.Remove(key);
            WhenReady(() =>
            {
                if (!script.Active) return;
                Run(script, 0);
                script.Started = true;
            });
        }

        private static void Tick(Script script)
        {
            if (ready && script.Started)
                Run(script, 1);
        }

        private static void Disable(Script script)
        {
            script.Active = false;
            WhenReady(() =>
            {
                script.Started = false;
                Run(script, 2);
            });
        }

        private static readonly string[] HookNames = { "onEnable", "update", "onDisable" };

        private static void Run(Script script, int hook)
        {
            if (script.Failed[hook] || string.IsNullOrWhiteSpace(script.Code[hook]))
                return;

            Script previous = current;
            current = script;
            try
            {
                script.Compiled[hook] ??= ScriptEngine.Compile(script.Code[hook]) ?? (() => { });
                script.Compiled[hook]();
            }
            catch (Exception e)
            {
                script.Failed[hook] = true;
                Logs.Log($"Script '{script.Name}' {HookNames[hook]} failed: {e.Message}");
                Notifications.SendFormat("red", "SCRIPT", $"{script.Name}: {HookNames[hook]} failed, see the log.");
            }
            finally { current = previous; }
        }

        private static void WhenReady(Action action)
        {
            if (ready)
            {
                action();
                return;
            }

            pending.Add(action);
            if (!fetching)
            {
                fetching = true;
                Coroutines.instance.StartCoroutine(Fetch());
            }
        }

        private static bool LibraryValid()
        {
            if (!File.Exists(LibraryPath))
                return false;

            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(LibraryPath))).Replace("-", "").Equals(LibraryHash, StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerator Fetch()
        {
            if (!LibraryValid())
            {
                Notifications.SendFormat("yellow", "SCRIPT", "Downloading the C# library...");
                yield return Assets.DownloadToFile($"{PluginInfo.ServerResourcePath}/Libraries/mcs.dll", LibraryPath, "mcs.dll");

                if (!LibraryValid())
                {
                    if (File.Exists(LibraryPath))
                        File.Delete(LibraryPath);

                    Notifications.SendFormat("red", "FAILED", "Could not get the C# library.");
                    pending.Clear();
                    fetching = false;
                    yield break;
                }
            }

            try
            {
                if (AppDomain.CurrentDomain.GetAssemblies().All(assembly => assembly.GetName().Name != "mcs"))
                    Assembly.Load(File.ReadAllBytes(LibraryPath));

                AppDomain.CurrentDomain.AssemblyResolve -= ResolveMcs;
                AppDomain.CurrentDomain.AssemblyResolve += ResolveMcs;

                ScriptEngine.Init();
                ready = true;
            }
            catch (Exception e)
            {
                Logs.Log("Could not start the C# library: " + e);
                Notifications.SendFormat("red", "FAILED", "Could not start the C# library.");
            }

            fetching = false;
            Action[] queued = pending.ToArray();
            pending.Clear();
            if (ready)
                foreach (Action action in queued)
                    action();
        }

        private static Assembly ResolveMcs(object sender, ResolveEventArgs args) =>
            new AssemblyName(args.Name).Name == "mcs"
                ? AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == "mcs")
                : null;

        internal static string Create(string name, string description, string onEnable, string update, string onDisable)
        {
            Directory.CreateDirectory(Folder);

            string safe = SanitizeFileName(name);
            string path = $"{Folder}/{safe}.json";
            for (int i = 2; File.Exists(path); i++)
                path = $"{Folder}/{safe} {i}.json";

            File.WriteAllText(path, new JObject
            {
                ["name"] = safe,
                ["category"] = Category,
                ["description"] = description,
                ["onEnable"] = onEnable,
                ["update"] = update,
                ["onDisable"] = onDisable
            }.ToString());

            Register(path);
            return Path.GetFileName(path);
        }

        private static string DeletedFolder => $"{Folder}/Deleted";

        private static Script Find(string name) =>
            list.FirstOrDefault(script => string.Equals(script.Name, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetFileNameWithoutExtension(script.Path), name, StringComparison.OrdinalIgnoreCase));

        internal static string Names() =>
            list.Count == 0 ? "There are no scripts." : string.Join(", ", list.Select(script => script.Name));

        internal static string Read(string name)
        {
            Script script = Find(name);
            return script == null ? $"Error: no script called {name}. {Names()}" : File.ReadAllText(script.Path);
        }

        // Nothing is destroyed, the old file is kept so a bad edit can be undone by hand
        private static void Backup(Script script)
        {
            Directory.CreateDirectory(DeletedFolder);
            File.Copy(script.Path, $"{DeletedFolder}/{Path.GetFileNameWithoutExtension(script.Path)} {DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
        }

        private static void Unregister(Script script)
        {
            if (script.Active)
                Manager.Toggle(script.Id);

            Manager.RemoveModule(script.Category, script.Id);
            list.Remove(script);
        }

        internal static string Edit(string name, string description, string onEnable, string update, string onDisable)
        {
            Script script = Find(name);
            if (script == null)
                return $"Error: no script called {name}. {Names()}";

            JObject data = JObject.Parse(File.ReadAllText(script.Path));
            data["description"] = description;
            data["onEnable"] = onEnable;
            data["update"] = update;
            data["onDisable"] = onDisable;

            Backup(script);
            Unregister(script);
            File.WriteAllText(script.Path, data.ToString());
            Register(script.Path);
            return $"Updated {script.Name}. It is off until the user turns it on.";
        }

        internal static string Delete(string name)
        {
            Script script = Find(name);
            if (script == null)
                return $"Error: no script called {name}. {Names()}";

            Backup(script);
            Unregister(script);
            File.Delete(script.Path);
            return $"Deleted {script.Name}.";
        }

        internal static IEnumerator Check(string[] code, Action<string> done)
        {
            WhenReady(() => { });
            while (fetching)
                yield return null;

            if (!ready)
            {
                done("Error: the C# library could not be loaded.");
                yield break;
            }

            string errors = "";
            for (int hook = 0; hook < code.Length; hook++)
            {
                if (string.IsNullOrWhiteSpace(code[hook]))
                    continue;

                try { ScriptEngine.Compile(code[hook]); }
                catch (Exception e) { errors += $"{HookNames[hook]}: {e.Message}\n"; }
            }

            done(errors.Length == 0 ? null : errors);
        }

        internal static IEnumerator Execute(string code, Action<string> done)
        {
            WhenReady(() => { });
            while (fetching)
                yield return null;

            if (!ready)
            {
                done("Error: the C# library could not be loaded.");
                yield break;
            }

            try
            {
                ScriptApi.Result = null;
                ScriptEngine.Compile(code)?.Invoke();
                done(ScriptApi.Result ?? "Ran with no return value.");
            }
            catch (Exception e)
            {
                done("Error: " + e.Message);
            }
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Start(GetGamePath() + $"/{Folder}");
        }

        public static void CreateExample()
        {
            if (File.Exists($"{Folder}/Example.json"))
            {
                Notifications.SendFormat("yellow", "SCRIPT", "Example.json already exists.");
                return;
            }

            WriteExample();
            Load();
        }

        private static void WriteExample()
        {
            string path = $"{Folder}/Example.json";
            File.WriteAllText(path, new JObject
            {
                ["name"] = "Example Script",
                ["category"] = Category,
                ["description"] = "Shows a notification when turned on and off.",
                ["onEnable"] = "ScriptApi.Notify(\"Example enabled\");",
                ["update"] = "",
                ["onDisable"] = "ScriptApi.Notify(\"Example disabled\", \"red\");"
            }.ToString());
        }

        private static readonly Dictionary<string, object> state = new Dictionary<string, object>();

        internal static void SetState(string key, object value) =>
            state[current?.Id + "/" + key] = value;

        internal static object GetState(string key) =>
            state.TryGetValue(current?.Id + "/" + key, out object value) ? value : null;

        internal static void DisableCurrent()
        {
            if (current != null && current.Active)
                Manager.Toggle(current.Id);
        }
    }

    public static class ScriptApi
    {
        public static void Notify(string text, string color = "green", string title = "SCRIPT") =>
            Notifications.SendFormat(color, title, text);

        public static void Disable() =>
            Scripts.DisableCurrent();

        internal static string Result;

        public static void Return(object value) =>
            Result = value?.ToString() ?? "null";

        public static void Set(string key, object value) =>
            Scripts.SetState(key, value);

        public static T Get<T>(string key, T fallback = default) =>
            Scripts.GetState(key) switch
            {
                T value => value,
                IConvertible value => (T)Convert.ChangeType(value, typeof(T)),
                _ => fallback
            };
    }

    internal static class ScriptEngine
    {
        private static readonly string[] Usings =
        {
            "System", "System.Collections.Generic", "System.Linq", "UnityEngine",
            "iiMenu", "iiMenu.Libraries.Core", "iiMenu.Core", "iiMenu.Extensions", "iiMenu.Modules.Categories",
            "iiMenu.Libraries.Controls", "iiMenu.Libraries.Networking"
        };

        private static object evaluator;
        private static StringWriter output;

        public static void Init()
        {
            if (evaluator != null)
                return;

            output = new StringWriter();
            Mono.CSharp.CompilerSettings settings = new Mono.CSharp.CompilerSettings
            {
                Version = Mono.CSharp.LanguageVersion.Experimental,
                GenerateDebugInfo = false,
                StdLib = true,
                Target = Mono.CSharp.Target.Library,
                WarningLevel = 0,
                EnhancedWarnings = false
            };

            Mono.CSharp.Evaluator created = new Mono.CSharp.Evaluator(new Mono.CSharp.CompilerContext(settings, new Mono.CSharp.StreamReportPrinter(output)));

            created.InteractiveBaseClass = typeof(object);

            Assembly menu = typeof(ScriptEngine).Assembly;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (assembly == menu || assembly.IsDynamic || name == "mscorlib" || name == "System" || name == "System.Core" || name == "System.Xml" || name == "completions" || name == "mcs")
                    continue;

                try { created.ReferenceAssembly(assembly); }
                catch (Exception e) { Logs.Debug(e); }
            }

            Type[] types;
            try { types = menu.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types; }

            foreach (Type type in types.Where(type => type != null && type.IsPublic))
            {
                try { created.ImportTypes(true, type); }
                catch (Exception e) { Logs.Log($"Scripts can't use {type.FullName}: {e.Message}"); }
            }

            foreach (string ns in Usings)
                created.Run($"using {ns};");

            evaluator = created;

            try { Compile("var probe = typeof(References).Name + typeof(Controllers).Name + typeof(ScriptApi).Name;"); }
            catch (Exception e) { Logs.LogError($"Scripts can't see the menu: {e.Message}"); }
        }

        public static Action Compile(string code)
        {
            output.GetStringBuilder().Clear();

            string rest = ((Mono.CSharp.Evaluator)evaluator).Compile(code, out Mono.CSharp.CompiledMethod compiled);
            if (rest != null || (compiled == null && output.GetStringBuilder().Length > 0))
            {
                string error = output.ToString().Trim();
                throw new Exception(error.Length > 0 ? error : "Incomplete code, check for a missing ; or }.");
            }

            if (compiled == null)
                return null;

            object handle = compiled;
            return () => Invoke(handle);
        }

        private static void Invoke(object handle)
        {
            object result = null;
            ((Mono.CSharp.CompiledMethod)handle)(ref result);
        }
    }
}
