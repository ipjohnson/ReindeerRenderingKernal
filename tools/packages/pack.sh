#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
#
# Builds RRK's three packages into .artifacts/packages and checks each from its packed form alone:
#
#   nuget/ReindeerRenderingKernel.<version>.nupkg       dotnet pack of src/ReindeerRenderingKernel
#   npm/reindeer-rendering-kernel-<version>.tgz         the TypeScript of swim build, built by tsc into ES modules and .d.ts files
#   dart/reindeer_rendering_kernel-<version>.tar.gz     the Dart of swim build, as pub would publish it
#
# swim build writes the TypeScript and Dart packages of src/ReindeerRenderingKernel/swim.json under .artifacts/swim.
# packages/npm and packages/dart hold what swim.json has no key for: each package's entry module, its README and the
# metadata of its manifest. The pubspec.yaml of packages/dart replaces the one swim writes, and the keys of
# packages/npm/package.json are written over the package.json swim writes. Each package takes its version from the
# Version of src/ReindeerRenderingKernel. The script fails when a package misses a file, states another licence than
# EPL-2.0 OR GPL-3.0-or-later, or, installed into a scratch project from its file alone, gives a layout of a recording
# other than the NuGet package's. The NuGet package is also installed as SplashTheMusical's ELK engine, through
# AddReindeerRenderingKernel, and must give the same layout. Its dependencies, SplashTheMusical.Layout among them, come
# from nuget.org. The npm and pub packages must name no SplashTheMusical type.
#
# Usage: bash tools/packages/pack.sh [recording.elk.txt ...]
# It needs the .NET SDK of global.json, node 18 or later with npm, and the Dart SDK. npm fetches typescript and
# @types/node.
set -euo pipefail

repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
here=$repo/tools/packages
license='EPL-2.0 OR GPL-3.0-or-later'
if [ $# -gt 0 ]; then
	recordings=("$@")
else
	# A flowchart of nested subgraphs and edge labels, and a state diagram of forks in composite states. The scratch
	# projects lay out the first with the sync entry and the second with the async one.
	recordings=(
		"$repo/corpus/flowchart/e2e-flowchart-nightly-check-redux-color-subgraphs-01-should-render-subgraphs-subgraph-containers.elk.txt"
		"$repo/corpus/state/e2e-state-diagram-v2-nightly-check-v2-should-render-forks-in-composite-states.elk.txt"
	)
fi

out=$repo/.artifacts/packages
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
# The caches of the scratch projects, so that each installs the package built here and not one of the same version
# installed before.
export NUGET_PACKAGES=$scratch/nuget-packages
export PUB_CACHE=$scratch/pub-cache
export npm_config_cache=$scratch/npm-cache
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

fail() {
	echo "pack.sh: $*" >&2
	exit 1
}

step() {
	echo
	echo "== $*"
}

# has <what> <listing file> <entry>...: fails unless each entry is a line of the listing.
has() {
	local what=$1 listing=$2
	shift 2
	for entry in "$@"; do
		grep -qxF "$entry" "$listing" || fail "$what has no $entry."
	done
}

# same <what> <file> <repository file>: fails unless the package's file is the repository's.
same() {
	cmp -s "$2" "$repo/$3" || fail "$1 is not $3."
}

version=$(dotnet msbuild "$repo/src/ReindeerRenderingKernel/ReindeerRenderingKernel.csproj" -getProperty:Version)
[ -n "$version" ] || fail "src/ReindeerRenderingKernel has no Version."
echo "Version $version"
rm -rf "$out"
mkdir -p "$out/nuget" "$out/npm" "$out/dart"

node "$here/layouts.mjs" graphs "${recordings[@]}" > "$scratch/graphs.jsonl"
echo "$(wc -l < "$scratch/graphs.jsonl" | tr -d ' ') graphs of ${#recordings[@]} recordings"

step "NuGet"
dotnet pack "$repo/src/ReindeerRenderingKernel/ReindeerRenderingKernel.csproj" -c Release -o "$out/nuget"
nupkg=$out/nuget/ReindeerRenderingKernel.$version.nupkg
[ -f "$nupkg" ] || fail "dotnet pack wrote no $nupkg."
unzip -Z1 "$nupkg" > "$scratch/nuget.txt"
has "$nupkg" "$scratch/nuget.txt" ReindeerRenderingKernel.nuspec README.md logo.png LICENSE.md NOTICE.md LICENSE-MIT.md \
	lib/net10.0/ReindeerRenderingKernel.dll
mkdir "$scratch/nuget"
unzip -q "$nupkg" ReindeerRenderingKernel.nuspec logo.png LICENSE.md NOTICE.md LICENSE-MIT.md -d "$scratch/nuget"
grep -qF "<icon>logo.png</icon>" "$scratch/nuget/ReindeerRenderingKernel.nuspec" || fail "The nuspec of $nupkg does not name logo.png."
same "logo.png of $nupkg" "$scratch/nuget/logo.png" docs/branding/logo.png
grep -qF "<license type=\"expression\">$license</license>" "$scratch/nuget/ReindeerRenderingKernel.nuspec" \
	|| fail "The nuspec of $nupkg does not state $license."
grep -qF "<version>$version</version>" "$scratch/nuget/ReindeerRenderingKernel.nuspec" || fail "$nupkg is not version $version."
for dependency in SplashTheMusical.Layout Microsoft.Extensions.DependencyInjection.Abstractions; do
	grep -qF "<dependency id=\"$dependency\"" "$scratch/nuget/ReindeerRenderingKernel.nuspec" || fail "The nuspec of $nupkg does not depend on $dependency."
done
same "LICENSE.md of $nupkg" "$scratch/nuget/LICENSE.md" LICENSE.md
same "NOTICE.md of $nupkg" "$scratch/nuget/NOTICE.md" NOTICE.md
same "LICENSE-MIT.md of $nupkg" "$scratch/nuget/LICENSE-MIT.md" LICENSE-MIT.md

step "swim build"
swim=$repo/.artifacts/swim
# swim build does not delete what an earlier build wrote.
rm -rf "$swim"
dotnet build "$repo/src/ReindeerRenderingKernel/ReindeerRenderingKernel.csproj" -c Release -t:SwimBuild -v:q -nologo
[ -f "$swim/ts/package.json" ] && [ -f "$swim/dart/pubspec.yaml" ] || fail "swim build wrote no package under $swim."
# src/ReindeerRenderingKernel/Stm, the SplashTheMusical engine, is C# alone.
if grep -rl "SplashTheMusical" "$swim"; then
	fail "The transpiled TypeScript or Dart above names SplashTheMusical."
fi

step "npm"
build=$scratch/npm-build
cp -R "$swim/ts" "$build"
cp -R "$repo/packages/npm/src/." "$build/src/"
cp "$repo/packages/npm/README.md" "$repo/LICENSE.md" "$repo/NOTICE.md" "$repo/LICENSE-MIT.md" "$build/"
node -e '
	const fs = require("node:fs");
	const [file, template] = process.argv.slice(1);
	const written = JSON.parse(fs.readFileSync(file, "utf8"));
	fs.writeFileSync(file, JSON.stringify({ ...written, ...JSON.parse(fs.readFileSync(template, "utf8")) }, null, 2) + "\n");
' "$build/package.json" "$repo/packages/npm/package.json"
(
	cd "$build"
	npm pkg set "version=$version"
	npm install --no-audit --no-fund
	npx tsc -p .
	npm pack --pack-destination "$out/npm"
)
tgz=$out/npm/reindeer-rendering-kernel-$version.tgz
[ -f "$tgz" ] || fail "npm pack wrote no $tgz."
tar -tzf "$tgz" > "$scratch/npm.txt"
has "$tgz" "$scratch/npm.txt" package/package.json package/README.md package/LICENSE.md package/NOTICE.md package/LICENSE-MIT.md \
	package/dist/index.js package/dist/index.d.ts package/dist/rrk.js package/dist/rrk.d.ts package/dist/rrk/ElkLayout.js \
	package/dist/rrk/ElkLayout.d.ts package/dist/runtime/array_copy.js
# Each module has its declarations.
for js in $(grep '^package/dist/.*\.js$' "$scratch/npm.txt"); do
	has "$tgz" "$scratch/npm.txt" "${js%.js}.d.ts"
done
mkdir "$scratch/npm"
tar -xzf "$tgz" -C "$scratch/npm"
node -e '
	const [file, license, version] = process.argv.slice(1);
	const p = JSON.parse(require("node:fs").readFileSync(file, "utf8"));
	const wrong = [["license", license], ["version", version], ["type", "module"], ["name", "reindeer-rendering-kernel"]]
		.filter(([key, value]) => p[key] !== value).map(([key, value]) => `${key} is ${JSON.stringify(p[key])}, not ${JSON.stringify(value)}`);
	if (wrong.length > 0) { console.error(`pack.sh: the package.json of the npm package: ${wrong.join(", ")}.`); process.exit(1); }
' "$scratch/npm/package/package.json" "$license" "$version"
same "LICENSE.md of $tgz" "$scratch/npm/package/LICENSE.md" LICENSE.md
same "NOTICE.md of $tgz" "$scratch/npm/package/NOTICE.md" NOTICE.md
same "LICENSE-MIT.md of $tgz" "$scratch/npm/package/LICENSE-MIT.md" LICENSE-MIT.md

step "pub"
package=$scratch/dart-package
cp -R "$swim/dart" "$package"
cp -R "$repo/packages/dart/." "$package/"
cp "$repo/LICENSE.md" "$package/LICENSE"
cp "$repo/NOTICE.md" "$package/NOTICE"
cp "$repo/LICENSE-MIT.md" "$package/LICENSE-MIT"
sed "s/^version: .*/version: $version/" "$repo/packages/dart/pubspec.yaml" > "$package/pubspec.yaml"
sed "s/^## 0\.0\.0$/## $version/" "$repo/packages/dart/CHANGELOG.md" > "$package/CHANGELOG.md"
archive=$out/dart/reindeer_rendering_kernel-$version.tar.gz
# The archive is made before the dry run, which writes pubspec.lock and .dart_tool into the folder.
(cd "$package" && tar -czf "$archive" pubspec.yaml README.md CHANGELOG.md LICENSE NOTICE LICENSE-MIT lib)
# A warning fails the dry run as it fails dart pub publish.
dart pub publish --dry-run --directory "$package"
tar -tzf "$archive" > "$scratch/dart.txt"
has "$archive" "$scratch/dart.txt" pubspec.yaml README.md CHANGELOG.md LICENSE NOTICE LICENSE-MIT \
	lib/reindeer_rendering_kernel.dart lib/rrk.dart lib/src/rrk/elk_layout.dart
mkdir "$scratch/dart"
tar -xzf "$archive" -C "$scratch/dart"
grep -qxF "version: $version" "$scratch/dart/pubspec.yaml" || fail "The pubspec of $archive is not version $version."
grep -qxF "name: reindeer_rendering_kernel" "$scratch/dart/pubspec.yaml" || fail "The pubspec of $archive is not named reindeer_rendering_kernel."
grep -qxF "## $version" "$scratch/dart/CHANGELOG.md" || fail "The CHANGELOG of $archive does not name version $version."
same "LICENSE of $archive" "$scratch/dart/LICENSE" LICENSE.md
same "NOTICE of $archive" "$scratch/dart/NOTICE" NOTICE.md
same "LICENSE-MIT of $archive" "$scratch/dart/LICENSE-MIT" LICENSE-MIT.md

step "Install the NuGet package and lay out the recording"
app=$scratch/dotnet-app
mkdir "$app"
cat > "$app/Scratch.csproj" <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
EOF
# ReindeerRenderingKernel from the package built here alone, and its dependencies from nuget.org.
cat > "$scratch/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="packed" value="$out/nuget" />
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
cp "$scratch/nuget.config" "$app/"
cp "$here/scratch/Program.cs" "$scratch/graphs.jsonl" "$app/"
(
	cd "$app"
	dotnet add package ReindeerRenderingKernel --version "$version"
	dotnet run -c Release > "$scratch/dotnet.jsonl"
)
[ "$(wc -l < "$scratch/dotnet.jsonl")" -eq "$(wc -l < "$scratch/graphs.jsonl")" ] || fail "The NuGet package laid out $(wc -l < "$scratch/dotnet.jsonl") of the graphs."

step "Install the NuGet package as SplashTheMusical's ELK engine and lay out the recording"
app=$scratch/dotnet-stm-app
mkdir "$app"
cp "$scratch/dotnet-app/Scratch.csproj" "$scratch/nuget.config" "$scratch/graphs.jsonl" "$app/"
cp "$here/scratch/stm/Program.cs" "$app/"
(
	cd "$app"
	dotnet add package ReindeerRenderingKernel --version "$version"
	dotnet add package Microsoft.Extensions.DependencyInjection --version 10.0.0
	dotnet run -c Release > "$scratch/stm.jsonl"
)
node "$here/layouts.mjs" compare "$scratch/dotnet.jsonl" "$scratch/stm.jsonl" "The NuGet package through SplashTheMusical's IElkLayoutEngine" --no-shapes

step "Install the npm package and lay out the recording"
app=$scratch/npm-app
mkdir "$app"
typescript=$(node -p 'require(process.argv[1]).devDependencies.typescript' "$build/package.json")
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
cp "$here/scratch/main.ts" "$scratch/graphs.jsonl" "$app/"
(
	cd "$app"
	npm install --no-audit --no-fund "$tgz"
	npm install --no-audit --no-fund --save-dev "typescript@$typescript" "@types/node@22"
	npx tsc -p .
	node out/main.js > "$scratch/npm.jsonl"
)
node "$here/layouts.mjs" compare "$scratch/dotnet.jsonl" "$scratch/npm.jsonl" "The npm package"

step "Install the pub package and lay out the recording"
app=$scratch/dart-app
mkdir "$app"
dart pub cache preload "$archive"
cat > "$app/pubspec.yaml" <<'EOF'
name: scratch
publish_to: none
environment:
  sdk: ^3.0.0
EOF
cp "$here/scratch/main.dart" "$scratch/graphs.jsonl" "$app/"
(
	cd "$app"
	dart pub add "reindeer_rendering_kernel:$version" --offline
	dart run main.dart > "$scratch/dart.jsonl"
)
node "$here/layouts.mjs" compare "$scratch/dotnet.jsonl" "$scratch/dart.jsonl" "The pub package"

step "Packages"
ls -l "$nupkg" "$tgz" "$archive"
