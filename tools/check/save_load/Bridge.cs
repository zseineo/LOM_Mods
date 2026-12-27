using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using Mono.Cecil;
using Mono.Cecil.Cil;

// 不開遊戲，實際呼叫時光機的 GameBridge.CreateSaveData／Load。
// 做法：複製一份 Mortal.Core.dll，把要連場景的方法換成只印出步驟，再讓 Mod 載入這份。
public static class Bridge
{
    static string game;
    static Assembly core;
    const BindingFlags NP = BindingFlags.Static | BindingFlags.NonPublic;
    static Type T(string n) { return core.GetType("Mortal.Core." + n, true); }

    public static void Init(string g)
    {
        game = g;
        var d = new[] { Path.Combine(g, "Mortal_Data", "Managed"), Path.Combine(g, "BepInEx", "core") };
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => d.Select(x => Path.Combine(x, new AssemblyName(e.Name).Name + ".dll")).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
    }
    public static void MakeStub(string dst)
    {
        var r = new DefaultAssemblyResolver();
        r.AddSearchDirectory(Path.Combine(game, "Mortal_Data", "Managed"));
        var a = AssemblyDefinition.ReadAssembly(Path.Combine(game, "Mortal_Data", "Managed", "Mortal.Core.dll"), new ReaderParameters { AssemblyResolver = r });
        var m = a.MainModule;
        Func<string, string, MethodDefinition> get = (t, n) => m.GetType("Mortal.Core." + t).Methods.Single(x => x.Name == n);
        Func<MethodDefinition, ILProcessor> clear = x => { x.Body.Instructions.Clear(); x.Body.ExceptionHandlers.Clear(); x.Body.Variables.Clear(); return x.Body.GetILProcessor(); };
        foreach (var t in new[] { "SaveSystem", "SoundManager", "MissionManagerData", "SceneController" })
        {
            var il = clear(get(t, "get_Instance"));
            il.Emit(OpCodes.Ldtoken, m.GetType("Mortal.Core." + t));
            il.Emit(OpCodes.Call, m.ImportReference(typeof(Type).GetMethod("GetTypeFromHandle")));
            il.Emit(OpCodes.Call, m.ImportReference(typeof(FormatterServices).GetMethod("GetUninitializedObject")));
            il.Emit(OpCodes.Ret);
        }
        foreach (var p in new[] { "SoundManager.StopMusic", "SaveSystem.ExecuteLoadGameData", "SaveSystem.SaveUniverseData", "MissionManagerData.UpdateCheckMissions", "SceneController.LoadCurrentScene" })
        {
            var method = get(p.Split('.')[0], p.Split('.')[1]);
            var il = clear(method);
            il.Emit(OpCodes.Ldstr, "  step " + p);
            // bool 參數的值也印出來（例如 fromLoad），看 Mod 傳的和遊戲一不一樣
            foreach (var b in method.Parameters.Where(x => x.ParameterType.FullName == "System.Boolean"))
            {
                il.Emit(OpCodes.Ldstr, " " + b.Name + "=");
                il.Emit(OpCodes.Ldarg, b);
                il.Emit(OpCodes.Box, m.TypeSystem.Boolean);
                il.Emit(OpCodes.Call, m.ImportReference(typeof(string).GetMethod("Concat", new[] { typeof(object), typeof(object), typeof(object) })));
            }
            il.Emit(OpCodes.Call, m.ImportReference(typeof(Console).GetMethod("WriteLine", new[] { typeof(string) })));
            il.Emit(OpCodes.Ret);
        }
        var c = clear(get("SaveSystem", "CreateSaveData"));
        var end = c.Create(OpCodes.Ret);
        c.Emit(OpCodes.Newobj, m.GetType("Mortal.Core.GameSave").Methods.Single(x => x.IsConstructor && !x.IsStatic && x.Parameters.Count == 0));
        c.Emit(OpCodes.Ldarg_1); c.Emit(OpCodes.Brfalse, end);
        c.Emit(OpCodes.Dup); c.Emit(OpCodes.Ldc_I4_0); c.Emit(OpCodes.Call, get("StoryLogData", "Save"));
        c.Append(end);
        a.Write(dst);
    }
    static void Add(string k) { T("StoryLogData").GetMethod("AddChoice").Invoke(null, new object[] { k, true }); }
    static string Log()
    {
        var e = ((System.Collections.IEnumerable)T("StoryLogData").GetProperty("Entries").GetValue(null)).Cast<object>();
        return string.Join(",", e.Select(x => Convert.ToString(x.GetType().GetField("Key") != null ? x.GetType().GetField("Key").GetValue(x) : x.GetType().GetProperty("Key").GetValue(x, null))).ToArray());
    }

    public static void Test(string stub, string mod, string oldSave)
    {
        core = Assembly.LoadFrom(stub);
        var bridge = Assembly.LoadFile(mod).GetType("LOM.TimeMachine.GameBridge", true);
        var logs = T("StoryLogData"); var load = bridge.GetMethod("Load", NP);
        var auto = T("AutoGameSave");

        logs.GetMethod("Reset").Invoke(null, null); Add("past");
        object save = null;
        try
        {
            save = bridge.GetMethod("CreateSaveData", NP).Invoke(null, null);
            Console.WriteLine("create: OK, logs=" + ((System.Collections.IList)T("GameSave").GetField("StoryLogs").GetValue(save)).Count);
        }
        catch (Exception e) { Console.WriteLine("create: FAIL " + e.GetBaseException().GetType().Name); }
        if (save == null)
        {
            save = Activator.CreateInstance(T("GameSave"));
            logs.GetMethod("Save").Invoke(null, new object[] { save, false });
        }
        Add("future");
        var wrap = Activator.CreateInstance(auto); auto.GetField("GameSave").SetValue(wrap, save);
        var ms = new MemoryStream(); new BinaryFormatter().Serialize(ms, wrap); ms.Position = 0;
        wrap = new BinaryFormatter { Binder = null }.Deserialize(ms);
        load.Invoke(null, new[] { wrap });
        Console.WriteLine("load new save:  log=" + Log() + " (expect past)");

        if (string.IsNullOrEmpty(oldSave)) return;
        object old;
        try { using (var f = File.OpenRead(oldSave)) old = new BinaryFormatter().Deserialize(f); }
        catch (Exception e) { Console.WriteLine("old save: FAIL " + e.GetBaseException().Message); return; }
        Add("future");
        load.Invoke(null, new[] { old });
        Console.WriteLine("load pre-6001 save:  log=" + Log() + " (expect empty)");
    }
}
