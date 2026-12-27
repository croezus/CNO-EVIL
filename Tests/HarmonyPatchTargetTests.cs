using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Offline check of the Harmony patches against the IL of the installed game: target methods, parameter names and
    /// types, ___field names and types, __runOriginal, and the member names given to FastReflection and AccessTools.
    /// Mono.Cecil only reads the assemblies: nothing is loaded or patched.
    /// Set CNOEVIL_PATCH_REPORT to a file path to write the result as a Markdown table.
    /// </summary>
    [Collection("Cecil modules")]
    public class HarmonyPatchTargetTests
    {
        // Vanilla targets of the patch classes with TargetMethod(s), as "Type.Method" (nested type: "Outer/Inner.Method")
        private static readonly Dictionary<string, string[]> s_dynamicVanilla = new Dictionary<string, string[]>
        {
            { "ARMSeeker_Search_Patch", new[] { "ARMSeeker.EvaluateRadarSources", "ARMSeeker.TrackCurrentTarget" } },
            { "OpticalSeekers_Initialize_Patch", new[] { "OpticalSeeker.Initialize", "OpticalSeekerBomb.Initialize", "OpticalSeekerShell.Initialize" } },
            { "OpticalSeekers_TrackVisual_Patch", new[] { "OpticalSeekerBomb.TrackVisual", "OpticalSeekerShell.TrackVisual" } },
            { "DynamicMap_Clear_Patch", new[] { "DynamicMap.ClearMap", "DynamicMap.OnDestroy" } },
            { "RadarWarning_JammingIcon_Position_Patch", new[] { "RadarWarning/JammingIcon.Position" } },
            { "ThreatList_MissileAlarm_ManageAlarmSound_Patch", new[] { "ThreatList/MissileAlarm.ManageAlarmSound" } },
            { "PhysicalThreatDisplayOverlay_NotchIndicator_UpdateSteering_Patch", new[] { "NuclearOption.PhysicalHUD.PhysicalThreatDisplayOverlay/NotchIndicatorInstance.UpdateSteering" } },
            { "SpawnUnitOutcome_Complete_Patch", new[] { "NuclearOption.SavedMission.Outcomes.SpawnUnitOutcome.Complete" } },
        };

        // Patch classes for the plugins of other mods: the assemblies are not part of the game
        private static readonly string[] s_modTargetPrefixes =
        {
            "Aam98i", "Aryx", "Bvr", "MiG29", "M2K", "EchoDecoyDriver_", "Huntsmen", "TalosBus_", "A55BScreens_", "Fs20EPilotPanel_", "WsoControls_"
        };

        // Open findings of the audit (Docs/Audit/FINDINGS.md): remove the entry with the fix
        private static readonly HashSet<string> s_knownWithoutRunOriginal = new HashSet<string>
        {
        };

        private static readonly HashSet<string> s_special = new HashSet<string>
        {
            "__instance", "__result", "__state", "__originalMethod", "__runOriginal", "__args", "__exception"
        };

        internal sealed class PatchMethod
        {
            public MethodDefinition Method;
            public string Kind;
            public List<MethodDefinition> Targets = new List<MethodDefinition>();
            public bool ModTarget;
        }

        private static readonly Lazy<ModuleDefinition> s_mod = new Lazy<ModuleDefinition>(() => Read("CNOEVIL.dll"));
        private static readonly Lazy<ModuleDefinition> s_game = new Lazy<ModuleDefinition>(() => Read("Assembly-CSharp.dll"));

        internal static string OutputFolder
        {
            get { return Path.GetDirectoryName(new Uri(typeof(HarmonyPatchTargetTests).Assembly.CodeBase).LocalPath); }
        }

        private static ModuleDefinition Read(string file)
        {
            DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(OutputFolder);
            return ModuleDefinition.ReadModule(Path.Combine(OutputFolder, file), new ReaderParameters { AssemblyResolver = resolver });
        }

        private static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition module)
        {
            return module.GetTypes();
        }

        // ------------------------------------------------------------ patch discovery

        private static string KindOf(MethodDefinition m)
        {
            foreach (string kind in new[] { "Prefix", "Postfix", "Transpiler", "Finalizer" })
            {
                if (m.Name == kind || m.CustomAttributes.Any(a => a.AttributeType.Name == "Harmony" + kind)) return kind;
            }
            return null;
        }

        private static List<CustomAttribute> PatchAttributes(ICustomAttributeProvider member)
        {
            return member.CustomAttributes.Where(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch").ToList();
        }

        private static void Merge(IEnumerable<CustomAttribute> attributes, ref TypeReference type, ref string name, ref TypeReference[] args, List<string> errors, string where)
        {
            foreach (CustomAttribute attribute in attributes)
            {
                foreach (CustomAttributeArgument arg in attribute.ConstructorArguments)
                {
                    if (arg.Value is TypeReference t) type = t;
                    else if (arg.Value is string s) name = s;
                    else if (arg.Value is CustomAttributeArgument[] list) args = list.Select(x => (TypeReference)x.Value).ToArray();
                    else errors.Add(where + ": attribute argument " + arg.Type.Name + " is not supported by this test");
                }
            }
        }

        private static MethodDefinition FindTarget(TypeDefinition type, string name, TypeReference[] args, List<string> errors, string where)
        {
            // Harmony looks only at the declared methods of the type
            List<MethodDefinition> found = type.Methods.Where(m => m.Name == name &&
                (args == null || m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args.Select(a => a.FullName)))).ToList();
            if (found.Count == 1) return found[0];
            errors.Add(string.Format("{0}: {1} declared methods {2}.{3}, 1 expected", where, found.Count, type.FullName, name));
            return null;
        }

        private static MethodDefinition FindDynamic(string text, List<string> errors, string where)
        {
            int dot = text.LastIndexOf('.');
            TypeDefinition type = s_game.Value.GetType(text.Substring(0, dot));
            if (type == null)
            {
                errors.Add(where + ": type of " + text + " not found");
                return null;
            }
            return FindTarget(type, text.Substring(dot + 1), null, errors, where);
        }

        internal static List<PatchMethod> Discover(List<string> errors)
        {
            List<PatchMethod> patches = new List<PatchMethod>();
            foreach (TypeDefinition cls in AllTypes(s_mod.Value))
            {
                List<CustomAttribute> classAttributes = PatchAttributes(cls);
                if (classAttributes.Count == 0) continue;
                bool dynamicTarget = cls.Methods.Any(m => m.Name == "TargetMethod" || m.Name == "TargetMethods");

                foreach (MethodDefinition method in cls.Methods)
                {
                    string kind = KindOf(method);
                    if (kind == null) continue;
                    string where = cls.Name + "." + method.Name;
                    PatchMethod patch = new PatchMethod { Method = method, Kind = kind };
                    patches.Add(patch);

                    if (dynamicTarget)
                    {
                        if (s_dynamicVanilla.TryGetValue(cls.Name, out string[] names))
                        {
                            patch.Targets.AddRange(names.Select(n => FindDynamic(n, errors, where)).Where(t => t != null));
                        }
                        else if (s_modTargetPrefixes.Any(p => cls.Name.StartsWith(p, StringComparison.Ordinal)))
                        {
                            patch.ModTarget = true;
                        }
                        else
                        {
                            errors.Add(where + ": TargetMethod(s) without an entry in this test");
                        }
                        continue;
                    }

                    TypeReference type = null;
                    string name = null;
                    TypeReference[] args = null;
                    Merge(classAttributes, ref type, ref name, ref args, errors, where);
                    Merge(PatchAttributes(method), ref type, ref name, ref args, errors, where);
                    TypeDefinition resolved = type != null ? type.Resolve() : null;
                    if (resolved == null || name == null)
                    {
                        errors.Add(where + ": no target type or method name");
                        continue;
                    }
                    MethodDefinition target = FindTarget(resolved, name, args, errors, where);
                    if (target != null) patch.Targets.Add(target);
                }
            }
            return patches;
        }

        // ------------------------------------------------------------ type rules

        internal static bool Assignable(TypeReference to, TypeReference from)
        {
            if (to.FullName == from.FullName || to.FullName == "System.Object") return true;
            if (from.IsValueType || from.IsArray || to is GenericInstanceType) return false;
            for (TypeDefinition t = from.Resolve(); t != null; t = t.BaseType != null ? t.BaseType.Resolve() : null)
            {
                if (t.FullName == to.FullName || t.Interfaces.Any(i => i.InterfaceType.FullName == to.FullName)) return true;
            }
            return false;
        }

        internal static FieldDefinition FindField(TypeDefinition type, string name)
        {
            for (TypeDefinition t = type; t != null; t = t.BaseType != null ? t.BaseType.Resolve() : null)
            {
                FieldDefinition f = t.Fields.FirstOrDefault(x => x.Name == name);
                if (f != null) return f;
            }
            return null;
        }

        // null when the types agree. A ref parameter gets the address of the value: the types must be equal.
        internal static string TypeError(ParameterDefinition p, TypeReference vanilla)
        {
            TypeReference bare = vanilla.IsByReference ? ((ByReferenceType)vanilla).ElementType : vanilla;
            if (p.ParameterType.IsByReference)
            {
                TypeReference element = ((ByReferenceType)p.ParameterType).ElementType;
                return element.FullName == bare.FullName ? null : "ref " + element.Name + " for " + bare.Name;
            }
            return Assignable(p.ParameterType, bare) ? null : p.ParameterType.Name + " for " + bare.Name;
        }

        internal static void CheckAgainst(PatchMethod patch, MethodDefinition target, List<string> errors)
        {
            string where = patch.Method.DeclaringType.Name + "." + patch.Method.Name + " -> " + target.DeclaringType.Name + "." + target.Name;
            if (target.DeclaringType.IsValueType) errors.Add(where + ": the target is a method of a struct");
            if (!target.HasBody) errors.Add(where + ": the target has no body");
            if (!patch.Method.IsStatic) errors.Add(where + ": the patch method is not static");
            if (patch.Kind == "Transpiler") return;

            foreach (ParameterDefinition p in patch.Method.Parameters)
            {
                string error = null;
                if (p.Name.StartsWith("___", StringComparison.Ordinal))
                {
                    FieldDefinition field = FindField(target.DeclaringType, p.Name.Substring(3));
                    error = field == null ? "no such field" : TypeError(p, field.FieldType);
                }
                else if (p.Name == "__instance")
                {
                    error = target.IsStatic ? "static target" : TypeError(p, target.DeclaringType);
                }
                else if (p.Name == "__result")
                {
                    error = target.ReturnType.FullName == "System.Void" ? "target returns void" : TypeError(p, target.ReturnType);
                }
                else if (!s_special.Contains(p.Name))
                {
                    // __0, __1: parameter by index (the argument names of another mod can change)
                    int index;
                    if (!p.Name.StartsWith("__", StringComparison.Ordinal) || !int.TryParse(p.Name.Substring(2), out index))
                        index = target.Parameters.ToList().FindIndex(x => x.Name == p.Name);
                    error = index < 0 || index >= target.Parameters.Count ? "no such parameter" : TypeError(p, target.Parameters[index].ParameterType);
                }
                if (error != null) errors.Add(where + ": " + p.Name + ": " + error);
            }
        }

        private static bool MissesRunOriginal(PatchMethod patch)
        {
            return patch.Kind == "Prefix" && patch.Method.ReturnType.FullName == "System.Boolean" &&
                   !patch.Method.Parameters.Any(p => p.Name == "__runOriginal") &&
                   patch.Method.Parameters.Any(p => p.ParameterType.IsByReference && p.Name != "__state");
        }

        internal static string Join(List<string> errors)
        {
            return Environment.NewLine + string.Join(Environment.NewLine, errors);
        }

        // ------------------------------------------------------------ tests

        [Fact]
        public void PatchTargetsAndParameters_MatchTheGame()
        {
            List<string> errors = new List<string>();
            List<PatchMethod> patches = Discover(errors);
            foreach (PatchMethod patch in patches)
            {
                foreach (MethodDefinition target in patch.Targets) CheckAgainst(patch, target, errors);
            }

            string report = Environment.GetEnvironmentVariable("CNOEVIL_PATCH_REPORT");
            if (!string.IsNullOrEmpty(report)) WriteReport(report, patches, errors);

            Assert.True(patches.Count > 100, "only " + patches.Count + " patch methods found");
            Assert.True(errors.Count == 0, Join(errors));
        }

        [Fact]
        public void SkippingPrefixesThatWrite_TakeRunOriginal()
        {
            List<string> errors = new List<string>();
            foreach (PatchMethod patch in Discover(new List<string>()).Where(MissesRunOriginal))
            {
                string name = patch.Method.DeclaringType.Name + "." + patch.Method.Name;
                if (!s_knownWithoutRunOriginal.Contains(name)) errors.Add(name);
            }
            Assert.True(errors.Count == 0, Join(errors));
        }

        [Fact]
        public void ReflectedMemberNames_ExistInTheGame()
        {
            List<string> errors = new List<string>();
            int checkedNames = 0;
            foreach (TypeDefinition cls in AllTypes(s_mod.Value))
            {
                foreach (MethodDefinition method in cls.Methods.Where(m => m.HasBody))
                {
                    foreach (Instruction call in method.Body.Instructions)
                    {
                        MethodReference callee = call.Operand as MethodReference;
                        if (callee == null || call.OpCode.FlowControl != FlowControl.Call) continue;
                        if (CheckReflectionCall(method, call, callee, errors)) checkedNames++;
                    }
                }
            }
            Assert.True(checkedNames > 100, "only " + checkedNames + " reflected names found");
            Assert.True(errors.Count == 0, Join(errors));
        }

        // True when the call names a member of a type that is known in the IL
        private static bool CheckReflectionCall(MethodDefinition method, Instruction call, MethodReference callee, List<string> errors)
        {
            string where = method.DeclaringType.Name + "." + method.Name + ": ";
            GenericInstanceMethod generic = callee as GenericInstanceMethod;
            if (callee.DeclaringType.Name == "FastReflection" && callee.Name == "CreateFieldGetter" && generic != null && generic.GenericArguments.Count == 2)
            {
                string name = call.Previous.Operand as string;
                if (name == null || generic.GenericArguments[0].IsGenericParameter) return false;
                TypeDefinition owner = generic.GenericArguments[0].Resolve();
                FieldDefinition field = owner != null ? FindField(owner, name) : null;
                if (field == null) errors.Add(where + "field " + generic.GenericArguments[0].Name + "." + name + " not found");
                else if (!generic.GenericArguments[1].IsGenericParameter && !Assignable(generic.GenericArguments[1], field.FieldType))
                    errors.Add(where + name + " is " + field.FieldType.Name + ", read as " + generic.GenericArguments[1].Name);
                return true;
            }

            if (callee.DeclaringType.Name != "AccessTools" || (callee.Name != "Field" && callee.Name != "Method" && callee.Name != "PropertyGetter")) return false;
            // typeof(T), "name" directly before the call; Method has two or more instructions for its type arrays after it
            Instruction at = call.Previous;
            for (int i = 0; i < 24 && at != null; i++, at = at.Previous)
            {
                if (at.OpCode != OpCodes.Ldstr || at.Previous == null || at.Previous.Previous == null) continue;
                TypeReference token = at.Previous.Previous.Operand as TypeReference;
                if (at.Previous.Previous.OpCode != OpCodes.Ldtoken || token == null) return false;
                TypeDefinition owner = token.Resolve();
                string name = (string)at.Operand;
                if (owner == null || owner.Module.Assembly.Name.Name != "Assembly-CSharp") return false;
                bool exists = false;
                for (TypeDefinition t = owner; t != null && !exists; t = t.BaseType != null ? t.BaseType.Resolve() : null)
                {
                    exists = callee.Name == "Field" ? t.Fields.Any(f => f.Name == name)
                        : t.Methods.Any(m => m.Name == (callee.Name == "PropertyGetter" ? "get_" : "") + name);
                }
                if (!exists) errors.Add(where + callee.Name + " " + owner.Name + "." + name + " not found");
                return true;
            }
            return false;
        }

        private static void WriteReport(string path, List<PatchMethod> patches, List<string> errors)
        {
            StringBuilder sb = new StringBuilder();
            int classes = patches.Select(p => p.Method.DeclaringType.FullName).Distinct().Count();
            sb.Append("# Patch Check\n\nHarmony patches of the mod compared with the IL of game 0.35.4. Written by `Tests/HarmonyPatchTargetTests.cs` (environment variable `CNOEVIL_PATCH_REPORT` = path of this file). Do not edit by hand.\n\n");
            sb.AppendFormat("{0} patch methods in {1} classes: {2} on vanilla methods, {3} on methods of other mods (`mod target`, checked in `Tests/ModBindingTests.cs`). Errors: {4}.\n\n",
                patches.Count, classes, patches.Count(p => !p.ModTarget), patches.Count(p => p.ModTarget), errors.Count);
            foreach (string error in errors) sb.Append("- ").Append(error).Append('\n');
            sb.Append("| Class | Kind | Target | Fields (`___`) | Skips | `__runOriginal` |\n|---|---|---|---|---|---|\n");
            foreach (PatchMethod p in patches.OrderBy(p => p.Method.DeclaringType.Name, StringComparer.Ordinal).ThenBy(p => p.Kind, StringComparer.Ordinal))
            {
                string fields = string.Join(", ", p.Method.Parameters.Where(x => x.Name.StartsWith("___", StringComparison.Ordinal)).Select(x => (x.ParameterType.IsByReference ? "ref " : "") + x.Name.Substring(3)));
                bool skips = p.Kind == "Prefix" && p.Method.ReturnType.FullName == "System.Boolean";
                sb.AppendFormat("| `{0}` | {1} | {2} | {3} | {4} | {5} |\n", p.Method.DeclaringType.Name, p.Kind,
                    p.ModTarget ? "mod target" : string.Join(", ", p.Targets.Select(t => "`" + t.DeclaringType.Name + "." + t.Name + "`")),
                    fields.Length > 0 ? fields : "-", skips ? "yes" : "-", p.Method.Parameters.Any(x => x.Name == "__runOriginal") ? "yes" : "-");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
