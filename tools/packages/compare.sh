#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
#
# Installs RRK's packages from the files tools/packages/pack.sh writes, each into a scratch project of its own, lays out
# the graphs of recordings with each, and fails when a package gives a layout or a refusal other than the NuGet
# package's. The NuGet package's layouts are the reference, and the engines it compares with them are:
#
#   stm   the NuGet package as SplashTheMusical's ELK engine, through AddReindeerRenderingKernel
#   aot   the NuGet package in .NET, published with native AOT
#   npm   the npm package in node, by the sync and the async entry in turn
#   pub   the pub package in Dart, by the sync and the async entry in turn
#
# Each project takes the package from its file alone. The NuGet package's dependencies, SplashTheMusical.Layout among
# them, come from nuget.org. A recording that is a folder stands for every .elk.txt under it. The graphs, their names
# and each engine's layouts are written to .artifacts/layouts, and the first 40 differences of an engine to the log.
#
# Usage: bash tools/packages/compare.sh <packages> <engine>[,<engine>...] <recording.elk.txt or folder>...
# <packages> is the folder pack.sh writes, which holds nuget, npm and dart. It needs the .NET SDK of global.json and node
# 18 or later, npm for npm, and the Dart SDK for pub. npm fetches typescript and @types/node.
set -euo pipefail

repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
here=$repo/tools/packages

fail() {
	echo "compare.sh: $*" >&2
	exit 1
}

step() {
	echo
	echo "== $*"
}

[ $# -ge 3 ] || fail "usage: bash tools/packages/compare.sh <packages> <engine>[,<engine>...] <recording.elk.txt or folder>..."
[ -d "$1" ] || fail "$1 is not a folder."
packages=$(cd "$1" && pwd)
IFS=, read -r -a engines <<< "$2"
for engine in "${engines[@]}"; do
	case "$engine" in
		stm | aot | npm | pub) ;;
		*) fail "$engine is not stm, aot, npm or pub." ;;
	esac
done
shift 2
recordings=()
for recording in "$@"; do
	if [ -d "$recording" ]; then
		while IFS= read -r file; do
			recordings+=("$file")
		done < <(find "$recording" -name '*.elk.txt' | LC_ALL=C sort)
	else
		recordings+=("$recording")
	fi
done
[ ${#recordings[@]} -gt 0 ] || fail "$* holds no recording."

nupkgs=("$packages"/nuget/ReindeerRenderingKernel.*.nupkg)
[ ${#nupkgs[@]} -eq 1 ] && [ -f "${nupkgs[0]}" ] || fail "$packages/nuget holds no single ReindeerRenderingKernel.<version>.nupkg."
version=$(basename "${nupkgs[0]}" .nupkg)
version=${version#ReindeerRenderingKernel.}
tgz=$packages/npm/reindeer-rendering-kernel-$version.tgz
archive=$packages/dart/reindeer_rendering_kernel-$version.tar.gz
echo "Version $version"

out=$repo/.artifacts/layouts
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
# The caches of the scratch projects, so that each installs the package from its file and not one of the same version
# installed before.
export NUGET_PACKAGES=$scratch/nuget-packages
export PUB_CACHE=$scratch/pub-cache
export npm_config_cache=$scratch/npm-cache
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

rm -rf "$out"
mkdir -p "$out"
node "$here/layouts.mjs" graphs --names "$out/names.txt" "${recordings[@]}" > "$out/graphs.jsonl"
echo "$(wc -l < "$out/graphs.jsonl" | tr -d ' ') graphs of ${#recordings[@]} recordings"

failed=()
# compare <engine> <name> [--no-shapes]: adds the engine to failed unless its layouts are the NuGet package's.
compare() {
	node "$here/layouts.mjs" compare "$out/nuget.jsonl" "$out/$1.jsonl" "$2" --names "$out/names.txt" "${@:3}" || failed+=("$1")
}

# dotnet_app <folder> <Program.cs>: a console project of Program.cs that takes ReindeerRenderingKernel from the packed
# file alone and its dependencies from nuget.org, with the package added.
dotnet_app() {
	mkdir "$1"
	cat > "$1/Scratch.csproj" <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
EOF
	cat > "$1/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="packed" value="$packages/nuget" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="packed">
      <package pattern="ReindeerRenderingKernel" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOF
	cp "$2" "$out/graphs.jsonl" "$1/"
	(cd "$1" && dotnet add package ReindeerRenderingKernel --version "$version")
}

step "Install the NuGet package and lay out the recordings"
app=$scratch/dotnet-app
dotnet_app "$app" "$here/scratch/Program.cs"
(cd "$app" && dotnet run -c Release > "$out/nuget.jsonl")
[ "$(wc -l < "$out/nuget.jsonl")" -eq "$(wc -l < "$out/graphs.jsonl")" ] || fail "The NuGet package laid out $(wc -l < "$out/nuget.jsonl" | tr -d ' ') of the graphs."

for engine in "${engines[@]}"; do
	case "$engine" in
	stm)
		step "Install the NuGet package as SplashTheMusical's ELK engine and lay out the recordings"
		app=$scratch/dotnet-stm-app
		dotnet_app "$app" "$here/scratch/stm/Program.cs"
		(
			cd "$app"
			dotnet add package Microsoft.Extensions.DependencyInjection --version 10.0.0
			dotnet run -c Release > "$out/stm.jsonl"
		)
		compare stm "The NuGet package through SplashTheMusical's IElkLayoutEngine" --no-shapes
		;;
	aot)
		step "Publish the NuGet package with native AOT and lay out the recordings"
		app=$scratch/dotnet-aot-app
		dotnet_app "$app" "$here/scratch/Program.cs"
		(
			cd "$app"
			dotnet publish -c Release -p:PublishAot=true -o "$app/aot"
			./aot/Scratch > "$out/aot.jsonl"
		)
		compare aot "The NuGet package under native AOT"
		;;
	npm)
		step "Install the npm package and lay out the recordings"
		[ -f "$tgz" ] || fail "$packages/npm holds no $(basename "$tgz")."
		app=$scratch/npm-app
		mkdir "$app"
		typescript=$(tar -xzOf "$tgz" package/package.json | node -e 'console.log(JSON.parse(require("node:fs").readFileSync(0, "utf8")).devDependencies.typescript)')
		cat > "$app/package.json" <<'EOF'
{ "name": "scratch", "private": true, "type": "module" }
EOF
		cat > "$app/tsconfig.json" <<'EOF'
{
  "compilerOptions": {
    "target": "es2022",
    "module": "nodenext",
    "moduleResolution": "nodenext",
    "strict": true,
    "types": ["node"],
    "outDir": "out"
  },
  "files": ["main.ts"]
}
EOF
		cp "$here/scratch/main.ts" "$out/graphs.jsonl" "$app/"
		(
			cd "$app"
			npm install --no-audit --no-fund "$tgz"
			npm install --no-audit --no-fund --save-dev "typescript@$typescript" "@types/node@22"
			npx tsc -p .
			node out/main.js > "$out/npm.jsonl"
		)
		compare npm "The npm package"
		;;
	pub)
		step "Install the pub package and lay out the recordings"
		[ -f "$archive" ] || fail "$packages/dart holds no $(basename "$archive")."
		app=$scratch/dart-app
		mkdir "$app"
		dart pub cache preload "$archive"
		cat > "$app/pubspec.yaml" <<'EOF'
name: scratch
publish_to: none
environment:
  sdk: ^3.0.0
EOF
		cp "$here/scratch/main.dart" "$out/graphs.jsonl" "$app/"
		(
			cd "$app"
			dart pub add "reindeer_rendering_kernel:$version" --offline
			dart run main.dart > "$out/pub.jsonl"
		)
		compare pub "The pub package"
		;;
	esac
done

[ ${#failed[@]} -eq 0 ] || fail "$(IFS=,; echo "${failed[*]}") gave a layout other than the NuGet package's."
