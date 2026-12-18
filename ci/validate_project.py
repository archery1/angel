import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def read(relative_path: str) -> str:
    path = ROOT / relative_path
    assert path.is_file(), f"Required file is missing: {relative_path}"
    content = path.read_text(encoding="utf-8")
    assert content.strip(), f"Required file is empty: {relative_path}"
    return content

manifest = json.loads(read("Packages/manifest.json"))
dependencies = manifest.get("dependencies", {})
assert dependencies.get("com.unity.netcode.gameobjects") == "3.3.0", "Unexpected Netcode for GameObjects version"
assert dependencies.get("com.unity.ugui") == "2.7.0", "uGUI 2.7.0 is required for the Unity 6000.7 editor baseline"

version = read("ProjectSettings/ProjectVersion.txt")
assert "6000.7.1f1" in version, "Unexpected Unity Editor version"

rules = read("Assets/ARStrike/Scripts/Core/GameRules.cs")
assert "MinPlayersPerMatch = 2" in rules and "MaxPlayersPerMatch = 8" in rules
assert "RegulationRounds = 9" in rules and "RoundsToWin = 5" in rules
assert "LoadoutPhaseSeconds = 12f" in rules and "RoundResultSeconds = 4f" in rules

catalog = read("Assets/ARStrike/Scripts/Weapons/WeaponCatalog.cs")
assert catalog.count("new WeaponDefinition(") == 5, "Exactly five weapon balance profiles are required"
for weapon_id in ("FreeRifleA", "FreeRifleB", "PremiumRifleA", "PremiumRifleB", "PremiumRifleC"):
    assert f"WeaponId.{weapon_id}" in catalog, f"Missing weapon profile: {weapon_id}"
assert re.search(
    r"WeaponId\.FreeRifleA,\s*\"Free Rifle A\",\s*WeaponAvailability\.Free,\s*"
    r"WeaponFireMode\.Automatic,\s*60,\s*3",
    catalog,
), "Free Rifle A must have three 60-round magazines"

ammo = read("Assets/ARStrike/Scripts/Weapons/WeaponAmmoState.cs")
assert "TryConsumeRound()" in ammo and "TryReload()" in ammo
assert "reserveRounds -= roundsToLoad" in ammo, "Reload must consume reserve ammunition"

weapon_controller = read("Assets/ARStrike/Scripts/Weapons/WeaponController.cs")
assert "ammo.TryConsumeRound()" in weapon_controller
assert "Physics.Raycast(" in weapon_controller and "definition.EffectiveRange" in weapon_controller
assert "RequestReload()" in weapon_controller and "WaitForSeconds(definition.ReloadSeconds)" in weapon_controller
assert weapon_controller.index("ammo.TryConsumeRound()") < weapon_controller.index("FireHitscan();"), "A shot must consume ammunition before applying its hit"

movement = read("Assets/ARStrike/Scripts/Player/FirstPersonPlayerController.cs")
for required in ("CharacterController", "characterController.Move(", "AddTouchLookInput", "SetCrouch", "RequestJump"):
    assert required in movement, f"Missing player movement feature: {required}"

hud = read("Assets/ARStrike/Scripts/UI/ARStrikeMobileHud.cs")
for required in ("VirtualJoystick", "VirtualLookPad", "MobileAction.Fire", "MobileAction.Reload", "MobileAction.Crouch", "MobileAction.Jump"):
    assert required in hud, f"Missing mobile HUD control: {required}"

builder = read("Assets/ARStrike/Editor/StarterProjectBuilder.cs")
assert "root.AddComponent<ARStrikeGameBootstrap>()" in builder
assert "Core_Site_A" in builder and "Core_Site_B" in builder

team_balancer = read("Assets/ARStrike/Scripts/Match/MatchTeamBalancer.cs")
round_rules = read("Assets/ARStrike/Scripts/Match/MatchRoundRules.cs")
objective_rules = read("Assets/ARStrike/Scripts/Match/CoreObjectiveState.cs")
match_state = read("Assets/ARStrike/Scripts/Match/CoreBreachMatchState.cs")
assert "TryGetTeamForSlot" in team_balancer and "TryGetTeamSizes" in team_balancer
assert "ShouldSwitchSides" in round_rules and "GetAttackingSide" in round_rules and "TryGetWinner" in round_rules
for required in ("TryBeginPlant", "AdvancePlant", "TryBeginDisarm", "AdvanceActiveTime", "Detonated", "Disarmed"):
    assert required in objective_rules, f"Missing Core objective rule: {required}"
for required in ("StartMatch", "TryBeginPlant", "TryBeginDisarm", "TryResolveElimination", "CompleteRound"):
    assert required in match_state, f"Missing match state rule: {required}"

read("Assets/ARStrike/Scripts/Gameplay/ARStrikeGameBootstrap.cs")
read("Assets/ARStrike/Scripts/Combat/TrainingDummy.cs")
read("Assets/ARStrike/Docs/CORE_BREACH_RULESET.md")
read("Assets/ARStrike/Docs/NETWORKING_PLAN.md")
read("ci/DomainRulesTests/ARStrike.DomainRulesTests.csproj")
read("ci/DomainRulesTests/Program.cs")
read("ci/DomainRulesTests/UnityEngineStubs.cs")

source_files = list((ROOT / "Assets/ARStrike").rglob("*.cs"))
assert source_files, "No C# source files found"
assert all(path.stat().st_size > 0 for path in source_files), "An empty C# source file was found"

print(f"Validated {len(source_files)} C# files, Unity package baseline, five weapon profiles, ammo/reload, mobile controls, team rules, Core objective and match state machines.")
print("This is repository/source validation only; Unity compilation, Android device testing, multiplayer and Cloudflare deployment remain separate release gates.")
