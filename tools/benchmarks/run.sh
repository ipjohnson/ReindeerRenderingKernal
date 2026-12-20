#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
#
# Benchmarks RRK against elkjs on every recording under corpus/ and writes docs/benchmarks.md. CI does not run it.
#
# It builds the packages with tools/packages/pack.sh, installs each into a scratch project from its packed file, as
# tools/packages/compare.sh does, and lays out every graph with:
#
#   RRK, the NuGet package in .NET, JIT        Program.cs, published framework-dependent
#   RRK, the NuGet package in .NET, native AOT Program.cs, published with PublishAot
#   RRK, the npm package in node               bench.mjs rrk
#   RRK, the pub package in Dart, AOT          bench.dart, compiled with dart compile exe
#   elkjs in node                              bench.mjs elkjs
#
# Each harness runs once under /usr/bin/time for its peak RSS, and once more with no pass for the peak RSS of the runtime
# and the graphs' text alone. A graph an engine refuses, as RRK refuses an algorithm other than layered and box, is
# counted and left out of every engine's times. report.mjs reads the results in .artifacts/benchmarks and writes
# docs/benchmarks.md.
#
# Usage: bash tools/benchmarks/run.sh [warm-up passes] [measured passes]
# It needs what pack.sh needs, and fetches elkjs from npm.
set -euo pipefail

repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
here=$repo/tools/benchmarks
warmup=${1:-3}
passes=${2:-10}
elkjs_version=0.12.1
packages=$repo/.artifacts/packages
out=$repo/.artifacts/benchmarks

scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
export NUGET_PACKAGES=$scratch/nuget-packages
export PUB_CACHE=$scratch/pub-cache
export npm_config_cache=$scratch/npm-cache
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

step() {
	echo
	echo "== $*"
}

if [ "$(uname)" = Darwin ]; then
	time_flag=-l
else
	time_flag=-v
fi

# measure <name> <command>...: runs the command for the timed passes and once with none, each under /usr/bin/time.
measure() {
	local name=$1
	shift
	echo "$name"
	/usr/bin/time "$time_flag" -o "$out/$name.time" "$@" "$out/graphs.jsonl" "$warmup" "$passes" > "$out/$name.tsv"
	/usr/bin/time "$time_flag" -o "$out/$name.idle.time" "$@" "$out/graphs.jsonl" 0 0 > /dev/null
}

# size <name> <path>: writes the bytes of the file, or of the files under the folder, to sizes.tsv.
size() {
	printf '%s\t%s\n' "$1" "$(node "$here/report.mjs" size "$2")" >> "$out/sizes.tsv"
}

recordings=()
while IFS= read -r file; do
	recordings+=("$file")
done < <(cd "$repo" && find corpus -name '*.elk.txt' | LC_ALL=C sort)

step "Packages"
bash "$repo/tools/packages/pack.sh"
version=$(dotnet msbuild "$repo/src/ReindeerRenderingKernel/ReindeerRenderingKernel.csproj" -getProperty:Version)

rm -rf "$out"
mkdir -p "$out"
printf '%s\n' "${recordings[@]}" > "$out/recordings.txt"
(cd "$repo" && node tools/packages/layouts.mjs graphs "${recordings[@]}") > "$out/graphs.jsonl"
echo "$(wc -l < "$out/graphs.jsonl" | tr -d ' ') graphs of ${#recordings[@]} recordings"

step ".NET"
app=$scratch/dotnet
mkdir "$app"
cat > "$app/Bench.csproj" <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
EOF
cat > "$app/nuget.config" <<EOF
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
cp "$here/Program.cs" "$app/"
(
	cd "$app"
	dotnet add package ReindeerRenderingKernel --version "$version"
	dotnet publish -c Release -o "$app/jit"
	dotnet publish -c Release -p:PublishAot=true -o "$app/aot"
)

step "node"
app=$scratch/node
mkdir "$app"
cat > "$app/package.json" <<'EOF'
{ "name": "bench", "private": true, "type": "module" }
EOF
cp "$here/bench.mjs" "$app/"
(
	cd "$app"
	npm install --no-audit --no-fund "$packages/npm/reindeer-rendering-kernel-$version.tgz" "elkjs@$elkjs_version"
	npm pack --pack-destination "$scratch" "elkjs@$elkjs_version"
)

step "Dart"
app=$scratch/dart
mkdir "$app"
archive=$packages/dart/reindeer_rendering_kernel-$version.tar.gz
dart pub cache preload "$archive"
cat > "$app/pubspec.yaml" <<'EOF'
name: bench
publish_to: none
environment:
  sdk: ^3.0.0
EOF
cp "$here/bench.dart" "$app/"
(
	cd "$app"
	dart pub add "reindeer_rendering_kernel:$version" --offline
	dart compile exe bench.dart -o bench
)

step "Run $warmup warm-up and $passes measured passes"
measure rrk-dotnet-jit "$scratch/dotnet/jit/Bench"
measure rrk-dotnet-aot "$scratch/dotnet/aot/Bench"
measure rrk-node node "$scratch/node/bench.mjs" rrk
measure rrk-dart-aot "$scratch/dart/bench"
measure elkjs-node node "$scratch/node/bench.mjs" elkjs

step "Sizes"
: > "$out/sizes.tsv"
size nuget-packed "$packages/nuget/ReindeerRenderingKernel.$version.nupkg"
size nuget-installed "$NUGET_PACKAGES/reindeerrenderingkernel/$(echo "$version" | tr '[:upper:]' '[:lower:]')"
size nuget-dll "$scratch/dotnet/jit/ReindeerRenderingKernel.dll"
size dotnet-aot-exe "$scratch/dotnet/aot/Bench"
size npm-packed "$packages/npm/reindeer-rendering-kernel-$version.tgz"
size npm-installed "$scratch/node/node_modules/reindeer-rendering-kernel"
size pub-packed "$archive"
size pub-installed "$(find "$PUB_CACHE/hosted" -maxdepth 2 -type d -name "reindeer_rendering_kernel-$version")"
size dart-aot-exe "$scratch/dart/bench"
size elkjs-packed "$scratch/elkjs-$elkjs_version.tgz"
size elkjs-installed "$scratch/node/node_modules/elkjs"
size elkjs-loaded "$scratch/node/node_modules/elkjs/lib/elk-worker.min.js"

step "Machine"
{
	printf 'version\t%s\n' "$version"
	printf 'commit\t%s\n' "$(git -C "$repo" rev-parse --short HEAD)"
	printf 'date\t%s\n' "$(date -u +%Y-%m-%d)"
	printf 'warmup\t%s\n' "$warmup"
	printf 'passes\t%s\n' "$passes"
	printf 'elkjs\t%s\n' "$elkjs_version"
	if [ "$(uname)" = Darwin ]; then
		printf 'os\tmacOS %s (%s)\n' "$(sw_vers -productVersion)" "$(uname -m)"
		printf 'cpu\t%s, %s cores\n' "$(sysctl -n machdep.cpu.brand_string)" "$(sysctl -n hw.ncpu)"
		printf 'memory\t%s\n' "$(sysctl -n hw.memsize)"
	else
		printf 'os\t%s (%s)\n' "$(. /etc/os-release && echo "$PRETTY_NAME")" "$(uname -m)"
		printf 'cpu\t%s, %s cores\n' "$(grep -m1 'model name' /proc/cpuinfo | cut -d: -f2- | sed 's/^ *//')" "$(nproc)"
		printf 'memory\t%s\n' "$(($(grep MemTotal /proc/meminfo | tr -s ' ' | cut -d' ' -f2) * 1024))"
	fi
	printf 'dotnet\t%s\n' "$(dotnet --version)"
	printf 'node\t%s\n' "$(node --version)"
	printf 'dart\t%s\n' "$(dart --version 2>&1 | sed -E 's/^Dart SDK version: ([^ ]+).*/\1/')"
} > "$out/machine.tsv"
cat "$out/machine.tsv"

node "$here/report.mjs" report "$out" > "$repo/docs/benchmarks.md"
echo
echo "Wrote docs/benchmarks.md"
