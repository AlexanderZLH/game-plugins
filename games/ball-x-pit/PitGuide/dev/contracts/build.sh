#!/usr/bin/env bash
# Build only against a temporary directory of compile-time declarations.
set -euo pipefail
cd "$(dirname "$0")"
out=${1:?temporary output folder}
core=${2:?absolute path to BepInEx/core}
ref="${NUGET_PACKAGES:-${DOTNET_CLI_HOME:-$HOME}/.nuget/packages}/microsoft.netcore.app.ref/6.0.36/ref/net6.0"
compiler="$DOTNET_ROOT/sdk/$(dotnet --version)/Roslyn/bincore/csc.dll"
mkdir -p "$out"
refs=("-r:$ref/mscorlib.dll" "-r:$ref/System.Runtime.dll" "-r:$ref/System.Collections.dll" "-r:$core/Il2CppInterop.Runtime.dll")
for lib in UnityEngine.CoreModule UnityEngine.UI Unity.TextMeshPro Il2Cppmscorlib Assembly-CSharp; do
  dotnet "$compiler" -nologo -nostdlib -deterministic -target:library -refonly "${refs[@]}" "-out:$out/$lib.dll" "$lib.cs"
  refs+=("-r:$out/$lib.dll")
done
