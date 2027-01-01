#!/bin/bash
# sculpt.sh view|build [-draft] <monster>...|all : builds the sculpting program when it changed and runs it. Needs only the .NET SDK (8 or later, Windows).
# Pictures go to $MONSTER_OUT (default ../../../_ProjectDocs/plans/monsters/renders), the mod's files to DynamicIslands/monsters.
cd "$(dirname "$0")"; export MonsterOut="${MonsterOut:-${TEMP//\\//}/sculpt/}"; export MONSTER_OUT="${MONSTER_OUT:-../../../_ProjectDocs/plans/monsters/renders}" MONSTER_MOD="${MONSTER_MOD:-../../DynamicIslands/monsters}"; mkdir -p "$MONSTER_OUT" "$MONSTER_MOD" "$MonsterOut"
E="$MonsterOut/bin/Sculpt.exe"; if [ ! -e "$E" ] || [ -n "$(find . ../../DynamicIslands -maxdepth 2 \( -name '*.cs' -path './*' -o -name 'MonsterRig.cs' -o -name 'PetHulls.cs' -o -name 'MonsterMoves*.cs' -o -name 'TrophySpecs.cs' -o -name 'DeepSpecs.cs' -o -name 'AquaSpecs.cs' -o -name 'UpgradeSculptSpecs.cs' -o -name '*.csproj' -path './*' \) -newer "$E" -print -quit)" ]; then dotnet build Sculpt.csproj -c Release -v q -nologo 2>&1 | grep -E ' error ' | sort -u | cut -c1-240 | head -25; fi
[ $# -gt 0 ] && "$E" "$@"
