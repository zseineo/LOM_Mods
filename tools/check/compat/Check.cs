using Mono.Cecil;
using Mono.Cecil.Cil;
// Mod 相容性：DLL 用到的遊戲型別／成員、Harmony 目標與參數名、反射字串，是否都還在。反射只比對名稱，不比對參數。
// 用法：Check <遊戲 Mortal_Data/Managed> <BepInEx/core> <dll>...（沒有 BAD 才算過）
var res = new DefaultAssemblyResolver();
res.AddSearchDirectory(args[0]); res.AddSearchDirectory(args[1]);
var rp = new ReaderParameters { AssemblyResolver = res };
foreach (var path in args.Skip(2)) {
  var asm = AssemblyDefinition.ReadAssembly(path, rp);
  var mod = asm.MainModule; int bad = 0, refs = 0, harm = 0, refl = 0;
  void Bad(string s) { bad++; Console.WriteLine("  BAD " + s); }
  foreach (var tr in mod.GetTypeReferences()) { refs++; try { if (tr.Resolve() == null) Bad("type " + tr.FullName); } catch (Exception e) { Bad("type " + tr.FullName + " " + e.GetType().Name); } }
  foreach (var mr in mod.GetMemberReferences()) { if (mr.DeclaringType is ArrayType) continue; refs++; try { if (mr.Resolve() == null) Bad("member " + mr.FullName); } catch (Exception e) { Bad("member " + mr.FullName + " " + e.GetType().Name); } }
  MethodDefinition FindMethod(TypeDefinition t, string name, TypeReference[] ps) {
    for (var c = t; c != null; c = c.BaseType?.Resolve()) {
      var ms = c.Methods.Where(m => m.Name == name || (name == "get_" + m.Name)).ToList();
      var hit = c.Methods.FirstOrDefault(m => m.Name == name && (ps == null || (m.Parameters.Count == ps.Length && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(ps.Select(p => p.FullName)))));
      if (hit != null) return hit;
      var prop = c.Properties.FirstOrDefault(p => p.Name == name); if (prop != null) return prop.GetMethod ?? prop.SetMethod;
    }
    return null;
  }
  bool HasMember(TypeDefinition t, string name) {
    for (var c = t; c != null; c = c.BaseType?.Resolve())
      if (c.Fields.Any(f => f.Name == name) || c.Methods.Any(m => m.Name == name) || c.Properties.Any(p => p.Name == name) || c.NestedTypes.Any(n => n.Name == name)) return true;
    return false;
  }
  foreach (var t in mod.GetTypes()) {
    // Harmony 類別層級 [HarmonyPatch(typeof(X), "M", Type[])]
    var cls = t.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch").ToList();
    TypeDefinition target = null; string mname = null; TypeReference[] ps = null;
    foreach (var a in cls) foreach (var arg in a.ConstructorArguments) {
      if (arg.Value is TypeReference tr) target = tr.Resolve();
      else if (arg.Value is string s) mname = s;
      else if (arg.Value is CustomAttributeArgument[] arr && arr.All(x => x.Value is TypeReference)) ps = arr.Select(x => (TypeReference)x.Value).ToArray();
    }
    if (target != null && mname != null) {
      harm++;
      var m = FindMethod(target, mname, ps);
      if (m == null) Bad($"harmony {t.Name} -> {target.Name}.{mname}({(ps == null ? "*" : string.Join(",", ps.Select(p => p.Name)))})");
      else {
        foreach (var pm in t.Methods.Where(x => x.IsStatic && new[] { "Prefix", "Postfix", "Transpiler", "Finalizer" }.Contains(x.Name)))
          foreach (var p in pm.Parameters) {
            var n = p.Name;
            if (n.StartsWith("___")) { if (!HasMember(target, n.Substring(3))) Bad($"harmony {t.Name}.{pm.Name} field {n} missing on {target.Name}"); }
            else if (n.StartsWith("__") || pm.Name == "Transpiler") { }
            else if (!m.Parameters.Any(q => q.Name == n)) Bad($"harmony {t.Name}.{pm.Name} param {n} not in {target.Name}.{mname}({string.Join(",", m.Parameters.Select(q => q.Name))})");
          }
      }
    } else if (cls.Count > 0) Console.WriteLine($"  note dynamic harmony {t.FullName}");
    // Harmony 方法層級 [HarmonyPatch(typeof(X), "M")] 加在 Prefix/Postfix 方法上
    foreach (var pm in t.Methods.Where(x => x.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyPatch"))) {
      TypeDefinition tg = target; string mn = mname; TypeReference[] pp = ps;
      foreach (var a in pm.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch")) foreach (var arg in a.ConstructorArguments) {
        if (arg.Value is TypeReference tr) tg = tr.Resolve();
        else if (arg.Value is string s2) mn = s2;
        else if (arg.Value is CustomAttributeArgument[] arr && arr.All(x => x.Value is TypeReference)) pp = arr.Select(x => (TypeReference)x.Value).ToArray();
      }
      harm++;
      var m = tg == null || mn == null ? null : FindMethod(tg, mn, pp);
      if (m == null) { Bad($"harmony {t.Name}.{pm.Name} -> {tg?.Name}.{mn}"); continue; }
      foreach (var p in pm.Parameters) {
        var n = p.Name;
        if (n.StartsWith("___")) { if (!HasMember(tg, n.Substring(3))) Bad($"harmony {pm.Name} field {n} missing on {tg.Name}"); }
        else if (n.StartsWith("__")) { }
        else if (!m.Parameters.Any(q => q.Name == n)) Bad($"harmony {pm.Name} param {n} not in {tg.Name}.{mn}({string.Join(",", m.Parameters.Select(q => q.Name))})");
      }
      Console.WriteLine($"  ok {pm.Name} -> {tg.Name}.{m.Name}({string.Join(",", m.Parameters.Select(q => q.ParameterType.Name + " " + q.Name))})");
    }
    // 反射字串：ldtoken T ... ldstr "name" ... call AccessTools.*/GetField/...
    foreach (var md in t.Methods.Where(x => x.HasBody)) {
      var ins = md.Body.Instructions;
      for (int i = 0; i < ins.Count; i++) {
        if (ins[i].OpCode != OpCodes.Call && ins[i].OpCode != OpCodes.Callvirt) continue;
        var callee = ins[i].Operand as MethodReference; if (callee == null) continue;
        var cn = callee.DeclaringType.Name + "." + callee.Name;
        bool isRefl = (callee.DeclaringType.Name == "AccessTools" && (callee.Name is "Method" or "Field" or "Property" or "PropertyGetter" or "PropertySetter" or "FieldRefAccess" or "DeclaredMethod" or "DeclaredField" or "StaticFieldRefAccess"))
          || (callee.DeclaringType.FullName == "System.Type" && callee.Name is "GetField" or "GetMethod" or "GetProperty");
        if (!isRefl) continue;
        string name = null; TypeReference owner = null;
        if (callee is GenericInstanceMethod gim && gim.GenericArguments.Count > 0 && callee.Name.Contains("RefAccess")) owner = gim.GenericArguments[0];
        for (int j = i - 1; j >= Math.Max(0, i - 14); j--) {
          if (name == null && ins[j].OpCode == OpCodes.Ldstr) name = (string)ins[j].Operand;
          if (name != null && owner == null && ins[j].OpCode == OpCodes.Ldtoken && ins[j].Operand is TypeReference ot) { owner = ot; break; }
        }
        if (name == null || owner == null) { Console.WriteLine($"  note {md.DeclaringType.Name}.{md.Name}: {cn} name={name} owner={owner?.Name}"); continue; }
        refl++;
        var od = owner.Resolve();
        if (od == null || !HasMember(od, name)) Bad($"reflect {md.DeclaringType.Name}.{md.Name}: {owner.Name}.{name} ({cn})");
      }
    }
  }
  Console.WriteLine($"{Path.GetFileName(path)}: refs={refs} harmony={harm} reflect={refl} bad={bad}");
}
