using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;
using Xunit.Abstractions;
using CnoEvil.Core;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Offline check of the bindings to the plugins of other mods (patch targets, injected parameters, reflected members)
    /// against the IL of the plugins in the BepInEx folder of the game, enabled or not. Mono.Cecil only reads the files.
    /// A mod that is not on this disk is not checked: the test output and the report name it as "not on disk".
    /// Set CNOEVIL_MODBINDING_REPORT to a file path to write the result as a Markdown table.
    /// </summary>
    // One collection: both classes read the same Mono.Cecil modules, which are not thread safe
    [Collection("Cecil modules")]
    public class ModBindingTests
    {
        private const string Aryx = "AryxWeaponryExpansion.";
        private const string Nx = "NukeOps.NX.";
        private const string Aam98i = "Japensou.NuclearOption.Aam98i.Aam98iSeeker";
        private const string Evictor = "A55BEvictor.A55BScreens";
        private const string Vortex = "Fs20EPilotPanel";
        private const string V3 = "UnityEngine.Vector3";
        private const string Bool = "System.Boolean";
        private const string Int = "System.Int32";
        private const string Float = "System.Single";
        private const string Text = "System.String";

        // One target of a patch class. Parameters: full type names; null = not named by the patch (exactly one method must fit)
        private sealed class Target
        {
            public string Patch, Type, Method, Returns;
            public string[] Parameters;
            public bool Static;
        }

        // A member read by reflection. Kind: "type", "field" (Of = field type, null = any), "method" (Of = return type, null = any)
        private sealed class Member
        {
            public string Type, Kind, Name, Of;
            public string[] Parameters;
            public bool Static;
        }

        private static Target T(string patch, string type, string method, params string[] parameters)
        {
            return new Target { Patch = patch, Type = type, Method = method, Parameters = parameters };
        }

        private static readonly Target[] s_targets = BuildTargets();

        private static Target[] BuildTargets()
        {
            List<Target> list = new List<Target>
            {
                T("Aam98iSeeker_Seek_Patch", Aam98i, "Seek"),
                T("AryxExternalFlareLauncher_AttachToHardpoint_Patch", Aryx + "AryxExternalFlareLauncher", "AttachToHardpoint", "Aircraft", "Hardpoint", "WeaponMount"),
                T("AryxExternalFlareLauncher_RemoveContribution_Patch", Aryx + "AryxExternalFlareLauncher", "RemoveContribution"),
                T("AryxExternalTargetingPodAddon_AttachToHardpoint_Patch", Aryx + "AryxExternalTargetingPodAddon", "AttachToHardpoint", "Aircraft", "Hardpoint", "WeaponMount"),
                T("AryxExternalTargetingPodAddon_RemoveContribution_Patch", Aryx + "AryxExternalTargetingPodAddon", "RemoveContribution"),
                T("AryxInertialSeeker_Initialize_Patch", Aryx + "AryxInertialSeeker", "Initialize", "Unit", "GlobalPosition"),
                T("AryxInertialSeeker_UpdateDatalink_Patch", Aryx + "AryxInertialSeeker", "UpdateDatalink"),
                T("BvrStatsPatch_ApplyFlareCountBuff_Patch", "BalanceAndVarietyRework.StatsPatch", "ApplyFlareCountBuff"),
                T("M2KEW_BuildChaff_Patch", "M2KEWSuite", "BuildChaff"),
                T("M2KMfd_FillRwr_Patch", "M2KMfd", "FillRwr"),
                T("M2KMfd_CameraOnRight_Patch", "M2KMfd", "CameraOnRight", Bool),
                T("M2KVtb_Fill_Patch", "M2KVtb", "Fill", Float),
                T("M2KEWRwr_Tick_Patch", "M2KEWRwr", "Tick"),
                T("EchoDecoyDriver_AssessThreats_Patch", Nx + "EchoDecoyDriver", "AssessThreats", null),
                T("EchoDecoyDriver_Cut_Patch", Nx + "EchoDecoyDriver", "Cut", null),
                new Target { Patch = "HuntsmenContact_Position_Patch", Type = Nx + "TalosBus", Method = "TryTrack", Static = true, Returns = Bool },
                new Target { Patch = "HuntsmenContact_Position_Patch", Type = Nx + "HuntsmenContacts", Method = "Current", Static = true, Returns = Bool },
                T("TalosBus_TryBearing_Patch", Nx + "TalosBus", "TryBearing", null),
                T("Huntsmen_MissilePosition_Patch", Nx + "HuntsmenRadarMap", "Threats", null),
                T("Huntsmen_MissilePosition_Patch", Nx + "HuntsmenCombatPortal", "Threats", null),
                T("Huntsmen_MissilePosition_Patch", Nx + "HuntsmenScreenLogic", "UpdateStrip", null),
                T("Huntsmen_MissilePosition_Patch", Nx + "TalosBus", "Defence", null),
                T("Huntsmen_MissilePosition_Patch", Nx + "TalosBus", "ReadMissiles", null),
                T("Huntsmen_HiddenIcons_Patch", Nx + "HuntsmenRadarMap", "Units", null),
                T("Huntsmen_HiddenIcons_Patch", Nx + "HuntsmenCombatPortal", "PlotTracks", null),
                T("Huntsmen_ThreatCode_Patch", Nx + "HuntsmenRadarMap", "Code", null),
                T("Huntsmen_ThreatCode_Patch", Nx + "HuntsmenCombatPortal", "Code", null),
                T("HuntsmenScreenLogic_UpdateStrip_Patch", Nx + "HuntsmenScreenLogic", "UpdateStrip", null),
                T("A55BScreens_Show_Patch", Evictor, "Show", "UnityEngine.Renderer", "UnityEngine.Texture", "UnityEngine.Vector4"),
                T("A55BScreens_FitCameraWindow_Patch", Evictor, "FitCameraWindow", "UnityEngine.GameObject"),
                T("A55BScreens_PagesFrame_Patch", Evictor, "PagesFrame", Bool, Bool),
                T("Fs20EPilotPanel_SetSingleRender_Patch", Vortex, "SetSingleRender", null),
                T("Fs20EPilotPanel_ShowTargetViewport_Patch", Vortex, "ShowTargetViewport", null),
                T("Fs20EPilotPanel_SetMaterial_Patch", Vortex, "SetMaterial", null),
            };
            foreach (string ns in new[] { "MiG29Instruments.", "MiG29SMTInstruments." })
            {
                list.Add(T("MiG29Chaff_OnChaff_Patch", ns + "Chaff", "OnChaff", "MissileSeeker", "RadarChaff", Bool));
                list.Add(T("MiG29Chaff_Seduce_Patch", ns + "Chaff", "Seduce", "MissileSeeker"));
                list.Add(T("MiG29Chaff_OnFire_Patch", ns + "Chaff", "OnFire", "ChaffEjector"));
                list.Add(T("MiG29InstrumentDriver_Sample_Patch", ns + "InstrumentDriver", "Sample", Float));
            }
            foreach (string type in new[] { "Japensou.NuclearOption.Kr67Family.Kr67WsoControls", "Vortex.StrikeCrew.Fs20WsoControls" })
            {
                list.Add(new Target { Patch = "WsoControls_CanSelectTarget_Patch", Type = type, Method = "CanSelectTarget", Static = true, Returns = Bool, Parameters = new[] { "Aircraft", "Unit" } });
            }
            return list.ToArray();
        }

        private static Member F(string type, string name, string of)
        {
            return new Member { Type = type, Kind = "field", Name = name, Of = of };
        }

        private static Member M(string type, string name, string returns, params string[] parameters)
        {
            return new Member { Type = type, Kind = "method", Name = name, Of = returns, Parameters = parameters };
        }

        // "Type>field": the type of that field; "Type>field[]": the element type of the List in that field
        private static readonly Member[] s_members = BuildMembers();

        private static Member[] BuildMembers()
        {
            List<Member> list = new List<Member>
            {
                // VortexMissileCompat
                F(Aam98i, "lastContact", "GlobalPosition"),
                // AryxWeaponsCompat
                F(Aryx + "AryxExternalFlareLauncher", "contributionApplied", Bool),
                F(Aryx + "AryxExternalFlareLauncher", "appliedFlareCount", Int),
                F(Aryx + "AryxExternalFlareLauncher", "addedFlares", Int),
                F(Aryx + "AryxExternalFlareLauncher", "flareEjector", "FlareEjector"),
                F(Aryx + "AryxABMSeeker", "seekerAngle", Float),
                new Member { Type = Aryx + "AryxHardpointTargetDetector", Kind = "type" },
                // BvrCompat
                new Member { Type = "BalanceAndVarietyRework.ModifiedStatsFlag", Kind = "type" },
                // CenturionCompat
                M("Centurion.RadarSuite", "SetMaster", null, Bool, Text),
                // M2K
                new Member { Type = "M2KEWPlugin", Kind = "method", Name = "IsMirage", Of = Bool, Parameters = new[] { "Unit" }, Static = true },
                F("M2KEWSuite", "aircraft", "Aircraft"),
                F("M2KMfd", "ac", "Aircraft"),
                F("M2KMfd", "tac", "TacScreen"),
                F("M2KMfd>rwr", "threats", null),
                F("M2KMfd>rwr", "missiles", "System.Collections.Generic.List`1<System.Single>"),
                F("M2KMfd>rwr>threats[]", "bearingDeg", Float),
                F("M2KMfd>rwr>threats[]", "code", Text),
                F("M2KMfd>rwr>threats[]", "level", Int),
                F("M2KMfd>rwr>threats[]", "hat", Bool),
                F("M2KVtb", "units", "System.Collections.Generic.List`1<Unit>"),
                F("M2KVtb>st>tracks[]", "datalink", Bool),
                F("M2KVtb>st>tracks[]", "side", Int),
                F("M2KVtb>st>tracks[]", "id", Int),
                new Member { Type = "M2KEWRwr", Kind = "field", Name = "root", Of = "UnityEngine.GameObject", Static = true },
                // HuntsmenCompat
                new Member { Type = Nx + "HuntsmenStartup", Kind = "type" },
                F(Nx + "EchoDecoyDriver", "Aircraft", "Aircraft"),
                F(Nx + "EchoDecoyDriver", "decoyBody", "UnityEngine.Transform"),
                F(Nx + "EchoDecoyDriver", "decoyVelWorld", V3),
                F(Nx + "EchoDecoyDriver", "activeCaptured", "System.Collections.Generic.List`1<Missile>"),
                M(Nx + "EchoDecoyDriver", "ReleaseAll", null),
                M(Nx + "EchoDecoyDriver", "Release", null, "Missile"),
                M(Nx + "EchoDecoyDriver", "DivertFuse", null, "Missile"),
                M(Nx + "HuntsmenScreenLogic", "Txt", null, Text, Text, Text, Int),
                // PortalGlassCompat
                F(Evictor, "ready", Bool),
                F(Evictor, "bootGate", null),
                F(Evictor, "tac", null),
                F(Vortex, "tacticalScreen", "TacScreen"),
                F(Vortex, "native", null),
                F(Vortex, "custom", null),
                F(Vortex, "singleLens", null),
                F(Vortex, "lens", null),
                F(Vortex, "powered", Bool),
                F(Vortex, "bootGlass", Bool),
                F(Vortex, "failurePage", null),
                M(Vortex, "SetMaterial", null),
                M(Vortex, "SetSingleRender", null, Bool),
                M(Vortex, "CloseTargetViewport", null),
            };
            foreach (string driver in new[] { "MiG29Instruments.InstrumentDriver", "MiG29SMTInstruments.InstrumentDriver" })
            {
                list.Add(F(driver, "ac", "Aircraft"));
                list.Add(F(driver + ">st", "rwr", "System.Collections.Generic.List`1<System.ValueTuple`2<System.Single,System.Int32>>"));
                list.Add(F(driver + ">st", "rwrPower", Float));
                list.Add(F(driver + ">st", "lockedOn", Bool));
                list.Add(F(driver + ">st", "missileIncoming", Bool));
            }
            list.Add(F("MiG29SMTInstruments.InstrumentDriver>st", "target", Text));
            list.Add(F("MiG29SMTInstruments.InstrumentDriver>st", "targetKm", Float));
            return list.ToArray();
        }

        private readonly ITestOutputHelper _output;

        public ModBindingTests(ITestOutputHelper output)
        {
            _output = output;
        }

        // ------------------------------------------------------------ plugin files

        private static readonly Lazy<List<ModuleDefinition>> s_plugins = new Lazy<List<ModuleDefinition>>(LoadPlugins);

        private static string BepInExFolder
        {
            get
            {
                AssemblyMetadataAttribute game = typeof(ModBindingTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .First(a => a.Key == "GameDir");
                return Path.Combine(game.Value, "BepInEx");
            }
        }

        // plugins, disabledPlugins, disabledPlugins_main, ...: the enabled state does not matter for the bindings
        private static List<ModuleDefinition> LoadPlugins()
        {
            List<ModuleDefinition> list = new List<ModuleDefinition>();
            if (!Directory.Exists(BepInExFolder)) return list;
            foreach (string folder in Directory.GetDirectories(BepInExFolder, "*lugins*"))
            {
                foreach (string file in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories))
                {
                    if (Path.GetFileName(file).Equals("CNOEVIL.dll", StringComparison.OrdinalIgnoreCase)) continue;
                    DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
                    resolver.AddSearchDirectory(HarmonyPatchTargetTests.OutputFolder);
                    resolver.AddSearchDirectory(Path.Combine(BepInExFolder, @"..\NuclearOption_Data\Managed"));
                    resolver.AddSearchDirectory(Path.Combine(BepInExFolder, "core"));
                    resolver.AddSearchDirectory(Path.GetDirectoryName(file));
                    try
                    {
                        list.Add(ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = resolver }));
                    }
                    catch (BadImageFormatException)
                    {
                        // Native library of a mod
                    }
                }
            }
            return list;
        }

        // Every plugin file that has the root type of the path, with the type at the end of the path
        private static IEnumerable<KeyValuePair<ModuleDefinition, TypeDefinition>> Find(string path, List<string> errors)
        {
            string[] steps = path.Split('>');
            foreach (ModuleDefinition module in s_plugins.Value)
            {
                TypeDefinition type = module.GetType(steps[0]);
                if (type == null) continue;
                for (int i = 1; i < steps.Length && type != null; i++)
                {
                    bool element = steps[i].EndsWith("[]", StringComparison.Ordinal);
                    string name = element ? steps[i].Substring(0, steps[i].Length - 2) : steps[i];
                    FieldDefinition field = HarmonyPatchTargetTests.FindField(type, name);
                    TypeReference next = field != null ? field.FieldType : null;
                    if (element) next = next is GenericInstanceType g ? g.GenericArguments[0] : null;
                    type = next != null ? next.Resolve() : null;
                }
                if (type == null) errors.Add(FileOf(module) + ": path " + path + " not found");
                else yield return new KeyValuePair<ModuleDefinition, TypeDefinition>(module, type);
            }
        }

        private static string FileOf(ModuleDefinition module)
        {
            return Path.GetFileName(module.FileName);
        }

        private static bool SameParameters(MethodDefinition m, string[] parameters)
        {
            return m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameters);
        }

        // ------------------------------------------------------------ checks

        private static MethodDefinition Resolve(Target t, TypeDefinition type, string file, List<string> errors)
        {
            List<MethodDefinition> found = type.Methods.Where(m => m.Name == t.Method && (t.Parameters == null || SameParameters(m, t.Parameters))).ToList();
            // HuntsmenContact_Position_Patch.Find: the static overload (Aircraft, Unit, out Vector3, ...)
            if (t.Static && t.Parameters == null)
            {
                found = found.Where(m => m.IsStatic && m.Parameters.Count >= 3 && m.Parameters[0].ParameterType.FullName == "Aircraft" &&
                    m.Parameters[1].ParameterType.FullName == "Unit" && m.Parameters[2].ParameterType.FullName == V3 + "&").ToList();
            }
            string where = file + ": " + t.Patch + " -> " + t.Type + "." + t.Method;
            if (found.Count != 1)
            {
                errors.Add(where + ": " + found.Count + " methods, 1 expected");
                return null;
            }
            if (t.Static && !found[0].IsStatic) errors.Add(where + ": not static");
            if (t.Returns != null && found[0].ReturnType.FullName != t.Returns) errors.Add(where + ": returns " + found[0].ReturnType.FullName);
            return found[0];
        }

        private static string CheckMember(Member b, TypeDefinition type)
        {
            if (b.Kind == "type") return null;
            if (b.Kind == "method")
            {
                MethodDefinition m = type.Methods.FirstOrDefault(x => x.Name == b.Name && SameParameters(x, b.Parameters));
                if (m == null) return "method not found";
                if (b.Static && !m.IsStatic) return "not static";
                return b.Of == null || m.ReturnType.FullName == b.Of ? null : "returns " + m.ReturnType.FullName;
            }
            FieldDefinition field = HarmonyPatchTargetTests.FindField(type, b.Name);
            if (field == null) return "field not found";
            if (b.Static != field.IsStatic) return b.Static ? "not static" : "static";
            TypeDefinition enumType = field.FieldType.IsGenericInstance ? null : field.FieldType.Resolve();
            string actual = enumType != null && enumType.IsEnum ? enumType.Fields.First(f => f.Name == "value__").FieldType.FullName : field.FieldType.FullName;
            return b.Of == null || actual == b.Of ? null : "field type " + actual;
        }

        [Fact]
        public void EveryModPatchClass_IsInTheTable()
        {
            List<string> discovery = new List<string>();
            string[] inMod = HarmonyPatchTargetTests.Discover(discovery).Where(p => p.ModTarget).Select(p => p.Method.DeclaringType.Name).Distinct().OrderBy(n => n).ToArray();
            string[] inTable = s_targets.Select(t => t.Patch).Distinct().OrderBy(n => n).ToArray();
            Assert.Equal(inMod, inTable);
        }

        [Fact]
        public void PatchesAndReflection_MatchThePluginsOnDisk()
        {
            List<string> errors = new List<string>();
            List<string> rows = new List<string>();
            SortedSet<string> missing = new SortedSet<string>(StringComparer.Ordinal);
            ILookup<string, HarmonyPatchTargetTests.PatchMethod> patches = HarmonyPatchTargetTests.Discover(new List<string>())
                .Where(p => p.ModTarget).ToLookup(p => p.Method.DeclaringType.Name);

            foreach (Target t in s_targets)
            {
                bool any = false;
                foreach (KeyValuePair<ModuleDefinition, TypeDefinition> kv in Find(t.Type, errors).ToList())
                {
                    any = true;
                    int before = errors.Count;
                    MethodDefinition target = Resolve(t, kv.Value, FileOf(kv.Key), errors);
                    if (target != null)
                    {
                        foreach (HarmonyPatchTargetTests.PatchMethod p in patches[t.Patch]) HarmonyPatchTargetTests.CheckAgainst(p, target, errors);
                        string token = t.Patch == "Huntsmen_MissilePosition_Patch" ? "GlobalPosition" : (t.Patch == "Huntsmen_HiddenIcons_Patch" ? "disabled" : null);
                        if (token != null && !Uses(target, token)) errors.Add(FileOf(kv.Key) + ": " + t.Type + "." + t.Method + " does not use " + token);
                    }
                    rows.Add(Row(kv.Key, t.Patch, t.Type + "." + t.Method, errors.Count == before));
                }
                if (!any) missing.Add(t.Type);
            }

            foreach (Member b in s_members)
            {
                bool any = false;
                foreach (KeyValuePair<ModuleDefinition, TypeDefinition> kv in Find(b.Type, errors).ToList())
                {
                    any = true;
                    string error = CheckMember(b, kv.Value);
                    if (error != null) errors.Add(FileOf(kv.Key) + ": " + b.Type + "." + b.Name + ": " + error);
                    rows.Add(Row(kv.Key, b.Kind, b.Type + (b.Name != null ? "." + b.Name : ""), error == null));
                }
                if (!any) missing.Add(b.Type.Split('>')[0]);
            }

            foreach (string type in missing) _output.WriteLine("not on disk: " + type);
            _output.WriteLine(rows.Count + " bindings checked in " + s_plugins.Value.Count + " plugin files");
            string report = Environment.GetEnvironmentVariable("CNOEVIL_MODBINDING_REPORT");
            if (!string.IsNullOrEmpty(report)) WriteReport(report, rows, missing, errors);
            Assert.True(errors.Count == 0, HarmonyPatchTargetTests.Join(errors));
        }

        // The GUIDs of the soft dependencies and of the Chainloader queries
        [Fact]
        public void PluginGuids_AreInThePluginsOnDisk()
        {
            // GUID -> start of the full name of a type of that plugin file
            string[][] owner =
            {
                new[] { RtsaCompat.PluginGuid, "RevertToStoneAge." },
                new[] { AryxWeaponsCompat.PluginGuid, Aryx },
                new[] { BvrCompat.PluginGuid, "BalanceAndVarietyRework." },
                new[] { CenturionCompat.PluginGuid, "Centurion.RadarSuite" },
                new[] { HuntsmenCompat.PluginGuid, Nx },
                new[] { MiG29Compat.FulcrumGuid, "MiG29Instruments." },
                new[] { MiG29Compat.SmtGuid, "MiG29SMTInstruments." },
                new[] { M2KCompat.EwGuid, "M2KEWSuite" },
                new[] { M2KCompat.MfdGuid, "M2KMfd" },
                new[] { M2KCompat.RadarGuid, "M2KVtb" },
                new[] { PortalGlassCompat.VortexGuid, "Vortex.StrikeCrew.Fs20WsoControls" },
                new[] { PortalGlassCompat.EvictorGuid, Evictor },
            };
            List<string> errors = new List<string>();
            foreach (string[] pair in owner)
            {
                List<ModuleDefinition> files = s_plugins.Value.Where(m => m.GetTypes().Any(t => t.FullName.StartsWith(pair[1], StringComparison.Ordinal))).ToList();
                if (files.Count == 0) _output.WriteLine("not on disk: plugin " + pair[0]);
                List<string> guids = files.SelectMany(m => m.GetTypes()).SelectMany(t => t.CustomAttributes)
                    .Where(x => x.AttributeType.FullName == "BepInEx.BepInPlugin").Select(x => (string)x.ConstructorArguments[0].Value).ToList();
                if (files.Count > 0 && !guids.Contains(pair[0])) errors.Add(pair[0] + " not in " + string.Join(", ", guids));
            }
            Assert.True(errors.Count == 0, HarmonyPatchTargetTests.Join(errors));
        }

        // A-091: a type that a later version removed must not decide if the mod is installed
        [Fact]
        public void Rtsa_IsFoundByItsGuid()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RtsaCompat).Assembly.Location))
            {
                MethodDefinition get = module.GetType("CnoEvil.Core.RtsaCompat").Methods.Single(m => m.Name == "get_Installed");
                Assert.Contains(get.Body.Instructions, i => i.Operand is MethodReference m && m.Name == "get_PluginInfos");
            }
        }

        // A-089: TargetDetector.DetectTarget is skipped by a plugin that rejects the detection
        [Fact]
        public void VisualContact_NeedsTheOriginalDetection()
        {
            HarmonyPatchTargetTests.PatchMethod patch = HarmonyPatchTargetTests.Discover(new List<string>())
                .Single(p => p.Method.DeclaringType.Name == "TargetDetector_DetectTarget_Patch");
            Assert.Contains(patch.Method.Parameters, p => p.Name == "__runOriginal");
        }

        // A-092: the plugin can add its component after the first query, so a missing one is not stored
        [Theory]
        [InlineData("GetBatteryUnit")]
        [InlineData("GetShotLifetime")]
        public void ColdWarComponents_AreCachedOnlyWhenFound(string method)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(ColdWarCompat).Assembly.Location))
            {
                List<Instruction> body = module.GetType("CnoEvil.Core.ColdWarCompat").Methods.Single(m => m.Name == method).Body.Instructions.ToList();
                int get = body.FindIndex(i => i.Operand is MethodReference m && m.Name == "GetComponent");
                int store = body.FindIndex(i => i.Operand is MethodReference m && m.Name == "set_Item");
                Assert.True(get >= 0 && store > get);
                Assert.Contains(body.GetRange(get, store - get), i => i.Operand is MethodReference m && m.Name == "op_Inequality");
            }
        }

        // A-094: the plugin asks for the known position once, before the handoff
        [Fact]
        public void Aam98i_AsksForTheKnownPositionOnce()
        {
            List<TypeDefinition> found = s_plugins.Value.Select(m => m.GetType(Aam98i)).Where(t => t != null).ToList();
            if (found.Count == 0) _output.WriteLine("not on disk: " + Aam98i);
            foreach (TypeDefinition type in found)
            {
                MethodDefinition seek = type.Methods.Single(m => m.Name == "Seek");
                Assert.Single(seek.Body.Instructions, i => i.Operand is MethodReference m && m.Name == "TryGetKnownPosition" && m.DeclaringType.Name == "FactionHQ");
            }
        }

        // The operand that PerceivedMissileTarget.Replace looks for in the body
        private static bool Uses(MethodDefinition method, string name)
        {
            foreach (Instruction i in method.Body.Instructions)
            {
                if (name == "disabled" && i.Operand is FieldReference f && f.Name == name && f.DeclaringType.FullName == "Unit") return true;
                if (name == "GlobalPosition" && i.Operand is MethodReference m && m.Name == name && m.DeclaringType.FullName == "GlobalPositionExtensions" &&
                    m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "Unit") return true;
            }
            return false;
        }

        private static string Row(ModuleDefinition module, string binding, string target, bool ok)
        {
            return string.Format("| {0} | {1} | {2} | `{3}` | {4} |", FileOf(module), module.Assembly.Name.Version, binding, target, ok ? "OK" : "ERROR");
        }

        private static void WriteReport(string path, List<string> rows, IEnumerable<string> missing, List<string> errors)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# Mod Bindings\n\nBindings of the mod to other plugins compared with the IL of the plugin files on disk. Written by `Tests/ModBindingTests.cs` (environment variable `CNOEVIL_MODBINDING_REPORT` = path of this file). Do not edit by hand.\n\n");
            sb.AppendFormat("{0} bindings, {1} errors.\n\n", rows.Count, errors.Count);
            foreach (string error in errors) sb.Append("- ").Append(error).Append('\n');
            foreach (string type in missing) sb.Append("- not on disk: `").Append(type).Append("`\n");
            sb.Append("\n| Plugin file | Assembly version | Binding | Target | Result |\n|---|---|---|---|---|\n");
            foreach (string row in rows.OrderBy(r => r, StringComparer.Ordinal)) sb.Append(row).Append('\n');
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
