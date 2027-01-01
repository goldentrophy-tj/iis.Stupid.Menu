using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Writer;
using Microsoft.Build.Framework;

public class Shrink : Microsoft.Build.Utilities.Task
{
    [Required] public string Assembly { get; set; }
    [Required] public string Output { get; set; }
    [Required] public string Parts { get; set; }

    private static readonly HashSet<string> Unread = new HashSet<string>
    {
        "System.Runtime.CompilerServices.CompilerGeneratedAttribute",
        "System.Runtime.CompilerServices.IteratorStateMachineAttribute",
        "System.Diagnostics.DebuggerHiddenAttribute",
        "System.Diagnostics.DebuggerBrowsableAttribute",
        "System.Diagnostics.DebuggerStepThroughAttribute"
    };
    private const string TupleNames = "System.Runtime.CompilerServices.TupleElementNamesAttribute";

    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly List<string> map = new List<string>();

    public override bool Execute()
    {
        string summary = Run();
        Log.LogMessage(MessageImportance.High, summary);
        return true;
    }

    public string Run()
    {
        var parts = new HashSet<string>(Parts.Split(';'));
        long before = new FileInfo(Assembly).Length;
        using (ModuleDefMD module = ModuleDefMD.Load(Assembly, new ModuleCreationOptions { TryToLoadPdbFromDisk = true }))
        {
            List<TypeDef> types = module.GetTypes().ToList();
            var generated = new HashSet<TypeDef>(types.Where(t => t.DeclaringType != null && t.Name.String.StartsWith("<")));

            if (parts.Contains("constants")) Constants(types);
            if (parts.Contains("properties"))
                foreach (TypeDef type in generated)
                {
                    Count("properties", type.Properties.Count);
                    type.Properties.Clear();
                }
            if (parts.Contains("params"))
                foreach (MethodDef method in types.SelectMany(t => t.Methods).Where(m => m.Name.String.StartsWith("<") || generated.Contains(m.DeclaringType)))
                {
                    Count("params", method.ParamDefs.Count);
                    method.ParamDefs.Clear();
                }
            if (parts.Contains("strings")) Strings(module, types);
            if (parts.Contains("names")) Names(module, types, generated);
            if (parts.Contains("attributes")) Attributes(types);

            // dnlib cannot write some local constants back to the pdb, only a debugger shows them.
            foreach (MethodDef method in types.SelectMany(t => t.Methods).Where(m => m.HasBody && m.Body.HasPdbMethod))
                Forget(method.Body.PdbMethod.Scope);

            var options = new ModuleWriterOptions(module) { WritePdb = module.PdbState != null, PdbFileNameInDebugDirectory = Path.ChangeExtension(Path.GetFileName(Output), ".pdb") };
            options.MetadataOptions.Flags |= MetadataFlags.PreserveTypeDefRids;
            module.Write(Output, options);
            if (map.Count > 0)
                File.WriteAllLines(Path.ChangeExtension(Output, ".map.txt"), map);
        }
        return $"Shrink: {before} to {new FileInfo(Output).Length} bytes ({string.Join(", ", counts.Select(c => c.Key + " " + c.Value))})";
    }

    private static void Forget(dnlib.DotNet.Pdb.PdbScope scope)
    {
        scope.Constants.Clear();
        foreach (var inner in scope.Scopes) Forget(inner);
    }

    private void Count(string key, int amount = 1)
    {
        counts.TryGetValue(key, out int value);
        counts[key] = value + amount;
    }

    private static bool Visible(TypeDef type)
    {
        for (; type != null; type = type.DeclaringType)
            if (!(type.IsPublic || type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamilyOrAssembly))
                return false;
        return true;
    }

    private static bool Visible(MethodDef method) => method != null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly) && Visible(method.DeclaringType);

    private void Attributes(List<TypeDef> types)
    {
        foreach (TypeDef type in types)
        {
            bool visible = Visible(type);
            Strip(type, visible);
            foreach (FieldDef field in type.Fields)
                Strip(field, visible && (field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly));
            foreach (MethodDef method in type.Methods)
            {
                Strip(method, Visible(method));
                foreach (ParamDef param in method.ParamDefs.ToList())
                    Strip(param, Visible(method));
            }
            foreach (PropertyDef property in type.Properties)
                Strip(property, Visible(property.GetMethod) || Visible(property.SetMethod));
            foreach (EventDef @event in type.Events)
                Strip(@event, Visible(@event.AddMethod));
        }
    }

    private void Strip(IHasCustomAttribute owner, bool visible)
    {
        for (int i = owner.CustomAttributes.Count - 1; i >= 0; i--)
        {
            string name = owner.CustomAttributes[i].TypeFullName;
            if (!Unread.Contains(name) && (visible || name != TupleNames))
                continue;
            owner.CustomAttributes.RemoveAt(i);
            Count("attributes");
        }
        if (owner is ParamDef param && param.Name.Length == 0 && !param.HasCustomAttributes && !param.HasConstant && !param.HasFieldMarshal)
            param.DeclaringMethod.ParamDefs.Remove(param);
    }

    // The compiler copies a constant into every place that uses it, only enums are read by name.
    private void Constants(List<TypeDef> types)
    {
        foreach (TypeDef type in types.Where(t => !t.IsEnum))
            foreach (FieldDef field in type.Fields.Where(f => f.IsLiteral && (f.IsPrivate || f.IsAssembly) && !f.HasCustomAttributes).ToList())
            {
                type.Fields.Remove(field);
                Count("constants");
            }
    }

    // Off by default. Keeps the texts only the mod list uses in one compressed resource, read once in order.
    private void Strings(ModuleDefMD module, List<TypeDef> types)
    {
        TypeDef manager = module.Find("iiMenu.Modules.Manager", false);
        MethodDef start = manager.FindStaticConstructor();
        var codes = start.Body.Instructions;
        if (start.Body.HasExceptionHandlers || codes.Any(c => c.Operand is Instruction || c.Operand is Instruction[]))
            throw new InvalidOperationException("The mod list has branches, its texts have no fixed order");

        var elsewhere = new HashSet<string>(types.SelectMany(t => t.Methods).Where(m => m.HasBody && m != start).SelectMany(m => m.Body.Instructions).Select(c => c.Operand).OfType<string>());
        var strict = new System.Text.UTF8Encoding(false, true);

        IResolutionScope core = module.CorLibTypes.AssemblyRef;
        TypeSig Class(string space, string name) => new ClassSig(new TypeRefUser(module, space, name, core));
        MemberRef Member(TypeSig type, string name, MethodSig sig) => new MemberRefUser(module, name, sig, type.ToTypeDefOrRef());
        TypeSig text = module.CorLibTypes.String, nothing = module.CorLibTypes.Void, number = module.CorLibTypes.Int32, list = new SZArraySig(text);
        TypeSig stream = Class("System.IO", "Stream"), reader = Class("System.IO", "StreamReader"), type = Class("System", "Type"), assembly = Class("System.Reflection", "Assembly");
        TypeSig deflate = Class("System.IO.Compression", "DeflateStream"), options = new ValueTypeSig(new TypeRefUser(module, "System", "StringSplitOptions", core));
        TypeSig mode = new ValueTypeSig(new TypeRefUser(module, "System.IO.Compression", "CompressionMode", core));
        TypeSig handle = new ValueTypeSig(new TypeRefUser(module, "System", "RuntimeTypeHandle", core));

        var holder = new TypeDefUser("", "<Texts>", module.CorLibTypes.Object.TypeDefOrRef) { Attributes = TypeAttributes.Abstract | TypeAttributes.Sealed };
        var source = new FieldDefUser("texts", new FieldSig(list), FieldAttributes.Assembly | FieldAttributes.Static);
        var index = new FieldDefUser("index", new FieldSig(number), FieldAttributes.Assembly | FieldAttributes.Static);
        var next = new MethodDefUser("Next", MethodSig.CreateStatic(text), MethodImplAttributes.IL, MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig) { Body = new CilBody() };
        foreach (Instruction code in new[] { OpCodes.Ldsfld.ToInstruction(source), OpCodes.Ldsfld.ToInstruction(index), OpCodes.Dup.ToInstruction(), OpCodes.Ldc_I4_1.ToInstruction(), OpCodes.Add.ToInstruction(), OpCodes.Stsfld.ToInstruction(index), OpCodes.Ldelem_Ref.ToInstruction(), OpCodes.Ret.ToInstruction() })
            next.Body.Instructions.Add(code);
        holder.Fields.Add(source);
        holder.Fields.Add(index);
        holder.Methods.Add(next);

        var packed = new MemoryStream();
        using (var writer = new StreamWriter(new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionLevel.Optimal, true), strict))
        {
            foreach (Instruction code in codes)
                if (code.Operand is string value && !elsewhere.Contains(value) && !value.Contains("\0"))
                {
                    writer.Write(value + "\0");
                    code.OpCode = OpCodes.Call;
                    code.Operand = next;
                    Count("strings");
                }
        }
        module.Resources.Add(new EmbeddedResource("texts", packed.ToArray(), ManifestResourceAttributes.Private));
        module.Types.Add(holder);

        var open = new[]
        {
            OpCodes.Ldtoken.ToInstruction(manager),
            OpCodes.Call.ToInstruction(Member(type, "GetTypeFromHandle", MethodSig.CreateStatic(type, handle))),
            OpCodes.Callvirt.ToInstruction(Member(type, "get_Assembly", MethodSig.CreateInstance(assembly))),
            OpCodes.Ldstr.ToInstruction("texts"),
            OpCodes.Callvirt.ToInstruction(Member(assembly, "GetManifestResourceStream", MethodSig.CreateInstance(stream, text))),
            OpCodes.Ldc_I4_0.ToInstruction(),
            OpCodes.Newobj.ToInstruction(Member(deflate, ".ctor", MethodSig.CreateInstance(nothing, stream, mode))),
            OpCodes.Newobj.ToInstruction(Member(reader, ".ctor", MethodSig.CreateInstance(nothing, stream))),
            OpCodes.Callvirt.ToInstruction(Member(reader, "ReadToEnd", MethodSig.CreateInstance(text))),
            OpCodes.Ldc_I4_0.ToInstruction(),
            OpCodes.Ldc_I4_0.ToInstruction(),
            OpCodes.Callvirt.ToInstruction(Member(text, "Split", MethodSig.CreateInstance(list, module.CorLibTypes.Char, options))),
            OpCodes.Stsfld.ToInstruction(source)
        };
        for (int i = 0; i < open.Length; i++) codes.Insert(i, open[i]);
        codes.Insert(codes.Count - 1, OpCodes.Ldnull.ToInstruction());
        codes.Insert(codes.Count - 1, OpCodes.Stsfld.ToInstruction(source));
    }

    private static readonly Regex Lambda = new Regex(@"^<(.*)>b__(?:(\d+)_)?(\d+)$");
    private static readonly Regex Local = new Regex(@"^<(.*)>g__(.*)\|(?:\d+_)?\d+$");
    private static readonly Regex Machine = new Regex(@"^<(.*)>d(?:__\d+)?(`\d+)?$");
    private static readonly Regex Closure = new Regex(@"^<>c__(?:DisplayClass)?\d+(?:_\d+)?(`\d+)?$");

    private static string Free(HashSet<string> taken, params string[] names)
    {
        foreach (string name in names)
            if (taken.Add(name)) return name;
        for (int i = 2; ; i++)
            if (taken.Add(i + "_" + names[0])) return i + "_" + names[0];
    }

    private void Names(ModuleDef module, List<TypeDef> types, HashSet<TypeDef> generated)
    {
        var old = types.ToDictionary(t => t, t => t.ReflectionFullName);

        // Members of generic types are bound by name, not by token.
        var bound = new List<KeyValuePair<MemberRef, IMemberDef>>();
        foreach (Instruction code in types.SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions))
            if (((code.Operand as MethodSpec)?.Method ?? code.Operand) is MemberRef member && member.DeclaringType?.ScopeType is TypeDef owner)
                bound.Add(new KeyValuePair<MemberRef, IMemberDef>(member, owner.Resolve(member) as IMemberDef ?? throw new InvalidOperationException("Unknown member " + member)));

        foreach (TypeDef type in types)
        {
            var nested = new HashSet<string>(type.NestedTypes.Select(t => t.Name.String));
            int closures = 0;
            foreach (TypeDef child in type.NestedTypes)
            {
                string name = child.Name;
                Match match = Closure.Match(name);
                string fresh = null;
                if (match.Success)
                    do fresh = "<>c" + closures++ + match.Groups[1].Value; while (nested.Contains(fresh));
                else if ((match = Machine.Match(name)).Success && child.Interfaces.All(i => i.Interface.Name != "IAsyncStateMachine"))
                    for (int i = 0; fresh == null || nested.Contains(fresh); i++)
                        fresh = "<" + match.Groups[1].Value + ">d" + (i == 0 ? "" : i.ToString()) + match.Groups[2].Value;
                if (fresh == null) continue;
                nested.Add(fresh);
                child.Name = fresh;
                Count("type names");
            }

            var taken = new HashSet<string>(type.Methods.Select(m => m.Name.String));
            foreach (MethodDef method in type.Methods)
            {
                string name = method.Name;
                Match match = Lambda.Match(name);
                if (match.Success)
                {
                    string owner = match.Groups[1].Value == ".cctor" ? "" : match.Groups[1].Value;
                    method.Name = Free(taken, match.Groups[3].Value + owner, match.Groups[3].Value + "_" + match.Groups[2].Value + owner);
                }
                else if ((match = Local.Match(name)).Success)
                    method.Name = Free(taken, match.Groups[1].Value + "|" + match.Groups[2].Value);
                else continue;
                Count("method names");
                map.Add($"{type.ReflectionFullName}.{method.Name}\t{old[type]}.{name}");
            }

            bool all = generated.Contains(type) || type.Name == "<PrivateImplementationDetails>";
            int index = 0;
            foreach (FieldDef field in type.Fields)
                if (all || field.Name.String.StartsWith("<"))
                {
                    field.Name = "<" + index++;
                    Count("field names");
                }
        }
        foreach (var use in bound)
        {
            use.Key.Name = use.Value.Name;
            if (use.Value.DeclaringType.Resolve(use.Key) != use.Value)
                throw new InvalidOperationException("Lost member " + use.Key);
        }
        foreach (TypeDef type in generated)
            if (old[type] != type.ReflectionFullName)
                map.Add($"{type.ReflectionFullName}\t{old[type]}");
    }
}
