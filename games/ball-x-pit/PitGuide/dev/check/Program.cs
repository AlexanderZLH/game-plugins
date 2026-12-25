// Usage: check compiled plugin references against those in the public win-x64 v1.4.0 EvoHelper release.
// Compares referenced metadata, without loading or running any game or plugin binary.
using Mono.Cecil;
using Mono.Cecil.Cil;
var upstream=ModuleDefinition.ReadModule(args[0]);
var ours=ModuleDefinition.ReadModule(args[1]);
bool Interop(string name) => new[]{"UnityEngine.","Assembly-CSharp","Unity.TextMeshPro","Il2Cpp"}.Any(k=>name.StartsWith(k,StringComparison.Ordinal));
string Sig(MemberReference m) => m.DeclaringType.Scope.Name+" "+m.FullName+" "+
   (m is MethodReference mr?(mr.HasThis?"instance":"static")+" arity="+mr.GenericParameters.Count:"field");
HashSet<string> Api(ModuleDefinition module) => module.GetMemberReferences()
    .Where(m=>Interop(m.DeclaringType.Scope.Name)).Select(Sig).ToHashSet();
HashSet<string> Types(ModuleDefinition module) => module.GetTypeReferences()
    .Where(t=>Interop(t.Scope.Name)).Select(t=>t.Scope.Name+" "+t.FullName).ToHashSet();
var all=Api(ours);
var extra=all.Except(Api(upstream)).Concat(Types(ours).Except(Types(upstream))).ToList();
foreach(var a in ours.AssemblyReferences)
{
    Console.WriteLine(a.FullName);
    if (!a.Name.StartsWith("System") && upstream.AssemblyReferences.All(r=>r.FullName!=a.FullName)) extra.Add(a.FullName);
}
foreach(var x in extra) Console.WriteLine("Unmatched: "+x);
Console.WriteLine($"{all.Count} interop members, {Types(ours).Count} types, {extra.Count} mismatches");
foreach(var m in ours.GetTypes().SelectMany(x=>x.Methods).Where(m=>m.HasBody))
    foreach(var i in m.Body.Instructions)
        if (i.Operand is MethodReference a && a.DeclaringType.Scope.Name=="Assembly-CSharp" &&
            a.Name.StartsWith("set_")) throw new Exception(a.FullName);
foreach(var r in ours.Resources.OfType<EmbeddedResource>())
    Console.WriteLine($"{r.Name}: {r.GetResourceData().Length} bytes");
if (extra.Count>0) Environment.ExitCode=1;
