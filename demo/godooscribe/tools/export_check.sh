#!/usr/bin/env bash
# Exports a small C# project that uses godooscribe and checks which text files are in the result
# (brief godooscribe AC-9, AC-10): "all resources", "selected scenes" with an include_filter, and missing files.
#
# Usage: GODOT=/path/to/godot demo/godooscribe/tools/export_check.sh
# For another Godot version than 4.8, also set GODOT_SDK_VERSION, for example 4.7.0.
# With the version's export templates installed, it also builds the game for Linux and runs it.
set -euo pipefail

if [[ -z "${GODOT:-}" ]]; then
    echo "Usage: GODOT=/path/to/godot $0" >&2
    exit 2
fi

addon=$(realpath "$(dirname "$0")/../../../addons/godooscribe")
sdk_version=${GODOT_SDK_VERSION:-4.8.0}
framework=net10.0
if [[ "${sdk_version%.*}" == 4.7 ]]; then
    framework=net8.0
fi

work=$(mktemp -d)
trap 'rm -rf "${work:?}"' EXIT
project=$work/project
mkdir -p "$project/addons" "$project/docs" "$work/reader"
cp -r "$addon" "$project/addons/"   # with its README and CHANGELOG, which must not ship either

for name in label credits binary compressed scene extra other internal mentioned filtered; do
    echo "# Text of $name" >"$project/docs/$name.md"
done
echo "# Not for players" >"$project/CLAUDE.md"

cat >"$project/project.godot" <<EOF
config_version=5

[application]

config/name="ScribeExport"
run/main_scene="res://main.tscn"
config/features=PackedStringArray("${sdk_version%.*}", "C#")

[dotnet]

project/assembly_name="ScribeExport"

[editor_plugins]

enabled=PackedStringArray("res://addons/godooscribe/plugin.cfg")

[godooscribe]

export/extra_files=PackedStringArray("res://docs/extra.md")
EOF

cat >"$project/ScribeExport.csproj" <<EOF
<Project Sdk="Godot.NET.Sdk/$sdk_version">
  <PropertyGroup>
    <TargetFramework>$framework</TargetFramework>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>
</Project>
EOF
# An export needs the solution that the editor normally makes, with Godot's three configurations.
guid="{11111111-2222-3333-4444-555555555555}"
{
    echo "Microsoft Visual Studio Solution File, Format Version 12.00"
    echo "Project(\"{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}\") = \"ScribeExport\", \"ScribeExport.csproj\", \"$guid\""
    echo "EndProject"
    echo "Global"
    echo "	GlobalSection(SolutionConfigurationPlatforms) = preSolution"
    for c in Debug ExportDebug ExportRelease; do echo "		$c|Any CPU = $c|Any CPU"; done
    echo "	EndGlobalSection"
    echo "	GlobalSection(ProjectConfigurationPlatforms) = postSolution"
    for c in Debug ExportDebug ExportRelease; do
        echo "		$guid.$c|Any CPU.ActiveCfg = $c|Any CPU"
        echo "		$guid.$c|Any CPU.Build.0 = $c|Any CPU"
    done
    echo "	EndGlobalSection"
    echo "EndGlobal"
} >"$project/ScribeExport.sln"

# A game's own resource without [Tool].
cat >"$project/PageText.cs" <<'EOF'
using Godot;

[GlobalClass]
public partial class PageText : Resource
{
    [Export(PropertyHint.File, "*.md")] public string TextFile = "";
}
EOF
cat >"$project/Main.cs" <<'EOF'
using Godot;
using Godoodads.Scribe;

public partial class Main : Node
{
    [Export] public Resource[] Pages = System.Array.Empty<Resource>();

    public override void _Ready()
    {
        GD.Print("LABEL ", GetNode<ScribeLabel>("Label").GetParsedText().Trim());
        foreach (var page in Pages)
            GD.Print("PAGE ", FileAccess.GetFileAsString(((PageText)page).TextFile).Trim());
        GD.Print("SCENE ", GetNode<ScribeLabel>("Binary").GetParsedText().Trim());
        GetTree().Quit();
    }
}
EOF

page() {
    cat >"$project/$1.tres" <<EOF
[gd_resource type="Resource" script_class="PageText" load_steps=2 format=3]

[ext_resource type="Script" path="res://PageText.cs" id="1"]

[resource]
script = ExtResource("1")
TextFile = "res://docs/$1.md"
EOF
}
label_scene() {
    cat >"$project/$1.tscn" <<EOF
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://addons/godooscribe/Runtime/ScribeLabel.cs" id="1"]

[node name="Label" type="RichTextLabel"]
script = ExtResource("1")
TextFile = "res://docs/$1.md"
EOF
}
page credits
page binary
page compressed
label_scene scene
label_scene other

# Binary copies, made by Godot itself; the text versions go away.
cat >"$project/make_binary.gd" <<'EOF'
extends SceneTree

func _init() -> void:
	var failed := 0
	failed += ResourceSaver.save(load("res://binary.tres"), "res://binary.res")
	failed += ResourceSaver.save(load("res://compressed.tres"), "res://compressed.res", ResourceSaver.FLAG_COMPRESS)
	failed += ResourceSaver.save(load("res://scene.tscn"), "res://scene.scn")
	quit(failed)
EOF

echo "== build and prepare the project"
dotnet build "$project/ScribeExport.csproj" -nologo -v quiet
timeout 300 "$GODOT" --headless --path "$project" --import >"$work/import.log" 2>&1 \
    || { cat "$work/import.log" >&2; exit 1; }
timeout 300 "$GODOT" --headless --path "$project" --script res://make_binary.gd >"$work/binary.log" 2>&1 \
    || { cat "$work/binary.log" >&2; exit 1; }
rm "${project:?}"/{binary.tres,compressed.tres,scene.tscn,make_binary.gd}*
if [[ $(head -c 4 "$project/binary.res") != RSRC || $(head -c 4 "$project/compressed.res") != RSCC ]]; then
    echo "error: the binary test resources are not as expected" >&2
    exit 1
fi

cat >"$project/main.tscn" <<'EOF'
[gd_scene load_steps=7 format=3]

[ext_resource type="Script" path="res://Main.cs" id="1"]
[ext_resource type="Script" path="res://addons/godooscribe/Runtime/ScribeLabel.cs" id="2"]
[ext_resource type="Resource" path="res://credits.tres" id="3"]
[ext_resource type="Resource" path="res://binary.res" id="4"]
[ext_resource type="Resource" path="res://compressed.res" id="5"]
[ext_resource type="PackedScene" path="res://scene.scn" id="6"]

[node name="Main" type="Node"]
script = ExtResource("1")
Pages = [ExtResource("3"), ExtResource("4"), ExtResource("5")]

[node name="Label" type="RichTextLabel" parent="."]
script = ExtResource("2")
TextFile = "res://docs/label.md"

[node name="Typed" type="RichTextLabel" parent="."]
script = ExtResource("2")
SourceText = "The notes are in res://docs/mentioned.md, see there."

[node name="Binary" parent="." instance=ExtResource("6")]
EOF

preset() { # number, name, extra lines
    cat <<EOF
[preset.$1]

name="$2"
platform="Linux"
runnable=false
export_path=""
exclude_filter=""
$3

[preset.$1.options]

binary_format/embed_pck=false
binary_format/architecture="x86_64"

EOF
}
{
    preset 0 all $'export_filter="all_resources"\ninclude_filter=""'
    preset 1 scenes $'export_filter="scenes"\nexport_files=PackedStringArray("res://main.tscn")\ninclude_filter="docs/label.md, docs/filtered.md"'
} >"$project/export_presets.cfg"

# Lists the text files in a pack, from a project that has none of its own.
printf 'config_version=5\n' >"$work/reader/project.godot"
cat >"$work/reader/list.gd" <<'EOF'
extends SceneTree

func _init() -> void:
	if not ProjectSettings.load_resource_pack(OS.get_cmdline_user_args()[0]):
		quit(1)
		return
	walk("res://")
	quit()

func walk(folder: String) -> void:
	for file in DirAccess.get_files_at(folder):
		if file.get_extension() == "md":
			print("FILE ", folder.path_join(file), " ", FileAccess.get_file_as_string(folder.path_join(file)).strip_edges())
	for sub in DirAccess.get_directories_at(folder):
		walk(folder.path_join(sub))
EOF

failures=0
expect() { # what, expected, actual
    if [[ "$2" == "$3" ]]; then
        echo "ok: $1"
    else
        printf 'FAILED: %s\n--- expected\n%s\n--- actual\n%s\n' "$1" "$2" "$3" >&2
        failures=$((failures + 1))
    fi
}
export_pack() { # preset, log
    timeout 600 "$GODOT" --headless --path "$project" --export-pack "$1" "$work/$1.pck" >"$2" 2>&1 \
        || { cat "$2" >&2; echo "error: the export failed" >&2; exit 1; }
}
files_in() {
    timeout 60 "$GODOT" --headless --path "$work/reader" --script res://list.gd -- "$1" 2>&1 | grep -a '^FILE' | sort || true
}
files() { for name in "$@"; do echo "FILE res://docs/$name.md # Text of $name"; done | sort; }
errors_in() { grep -a 'ERROR' "$1" || true; }

for run in first second; do
    echo "== export: all resources, $run time"
    export_pack all "$work/all.log"
    expect "all resources ships the used files and no others" \
        "$(files label credits binary compressed scene extra other)" "$(files_in "$work/all.pck")"
    expect "no errors in the export" "" "$(errors_in "$work/all.log")"
done

echo "== export: selected scenes, with an include_filter"
export_pack scenes "$work/scenes.log"
expect "selected scenes ships the files of that scene, and the include_filter still works" \
    "$(files label credits binary compressed scene extra filtered)" "$(files_in "$work/scenes.pck")"
expect "no errors in the export" "" "$(errors_in "$work/scenes.log")"

version=$("$GODOT" --version | tail -1)
templates=${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates/${version%%.mono*}.mono
if [[ -d "$templates" ]]; then
    echo "== Linux build, run"
    mkdir "$work/game"
    timeout 600 "$GODOT" --headless --path "$project" --export-release all "$work/game/game.x86_64" >"$work/game.log" 2>&1 \
        || { cat "$work/game.log" >&2; exit 1; }
    expect "the game shows the texts" \
        $'LABEL Text of label\nPAGE # Text of credits\nPAGE # Text of binary\nPAGE # Text of compressed\nSCENE Text of scene' \
        "$(cd "$work/game" && timeout 60 ./game.x86_64 --headless 2>&1 | grep -aE '^(LABEL|PAGE|SCENE|ERROR)' || true)"
else
    echo "skipped: no export templates in $templates, so no Linux build was run"
fi

echo "== export: used files are missing"
rm "${project:?}/docs/credits.md" "${project:?}/docs/extra.md"
export_pack all "$work/missing.log"
expect "a missing file is reported with the resource that uses it" 1 \
    "$(grep -ac "ERROR:.*'res://docs/credits.md', used by 'res://credits.tres'" "$work/missing.log" || true)"
expect "a missing file in the project setting is reported" 1 \
    "$(grep -ac "ERROR:.*'res://docs/extra.md', used by the project setting" "$work/missing.log" || true)"
expect "the other files still ship" \
    "$(files label binary compressed scene other)" "$(files_in "$work/all.pck")"

if ((failures > 0)); then
    echo "== $failures check(s) failed" >&2
    exit 1
fi
echo "== all export checks passed"
